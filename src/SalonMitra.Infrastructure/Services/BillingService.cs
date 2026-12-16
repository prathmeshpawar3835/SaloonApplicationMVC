using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

public record BillItem(ItemKind Kind, int ItemId, decimal Quantity, int? EmployeeId, decimal Discount);
public record BillPayment(PaymentMode Mode, decimal Amount, string? Reference);
public record BillRequest(Guid RequestId, int BranchId, int? CustomerId, int? AppointmentId,
    IReadOnlyList<BillItem> Items, decimal InvoiceDiscount, IReadOnlyList<BillPayment> Payments,
    string? CouponCode = null, int RedeemPoints = 0, bool UseMembership = true, decimal DiscountPercent = 0, bool InterState = false);

public record CreditItem(int LineId, decimal Quantity);

internal record Priced(List<InvoiceLine> Lines, BillResult Result, Coupon? Coupon);

public class BillingService(AppDbContext db, SalonClock clock)
{
    public async Task<Invoice> CreateAsync(BillRequest request)
    {
        var tenantId = db.CurrentTenantId ?? throw new UnauthorizedAccessException();
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"billing:{tenantId}");
        var invoice = await CreateLockedAsync(request);
        await tx.CommitAsync();
        return invoice;
    }

    // Called only by CreateAsync and the pickup transaction after taking the same billing lock.
    internal async Task<Invoice> CreateLockedAsync(BillRequest request)
    {
        if (db.Database.CurrentTransaction is null) throw new InvalidOperationException("Billing requires a transaction.");
        var tenantId = db.CurrentTenantId ?? throw new UnauthorizedAccessException();
        if (request.RequestId == Guid.Empty) throw new BusinessException("Reload the billing screen and try again.");
        if (request.Items.Count == 0) throw new BusinessException("Add at least one item.");
        var existing = await db.Invoices.SingleOrDefaultAsync(i => i.RequestId == request.RequestId);
        if (existing is not null) return existing;

        var salon = await db.Tenants.SingleAsync(t => t.Id == tenantId);
        if (!await db.Branches.AnyAsync(b => b.Id == request.BranchId && b.IsActive)) throw new BusinessException("Branch not found.");
        var customerId = request.CustomerId;
        if (customerId is not null && !await db.Customers.AnyAsync(c => c.Id == customerId)) throw new BusinessException("Customer not found.");

        Appointment? appointment = null;
        if (request.AppointmentId is int appointmentId)
        {
            appointment = await db.Appointments.SingleOrDefaultAsync(a => a.Id == appointmentId && a.BranchId == request.BranchId)
                ?? throw new BusinessException("Appointment not found.");
            if (appointment.Status is AppointmentStatus.Cancelled or AppointmentStatus.NoShow)
                throw new BusinessException("A cancelled appointment cannot be billed.");
            if (await db.Invoices.AnyAsync(i => i.AppointmentId == appointmentId && i.Status == InvoiceStatus.Finalized))
                throw new BusinessException("This appointment is already billed.");
            customerId = appointment.CustomerId;
        }

        var (lines, result, coupon) = await PriceAsync(salon, request with { CustomerId = customerId });

        var payments = request.Payments.Where(p => p.Amount != 0).ToList();
        if (payments.Any(p => p.Amount < 0 || p.Amount != BillingCalculator.Round(p.Amount)))
            throw new BusinessException("Enter payment amounts as positive rupees and paise.");
        // Money already taken when the booking was made counts towards this bill.
        var advance = appointment is null ? 0 : Math.Min(appointment.AdvancePaid, result.Total);
        var paid = payments.Sum(p => p.Amount) + advance;
        if (paid > result.Total) throw new BusinessException($"Payments of {paid:0.00} are more than the bill of {result.Total:0.00}.");
        if (paid < result.Total && customerId is null) throw new BusinessException("Choose a customer to leave a balance unpaid.");
        if (paid < result.Total && customerId is int owing) await LedgerService.EnsureWithinLimitAsync(db, owing, result.Total - paid);

        var enabled = salon.PaymentMethods.Split(',', StringSplitOptions.RemoveEmptyEntries);
        if (request.Payments.Any(p => p.Amount != 0 && p.Mode.IsMoney() && !enabled.Contains(p.Mode.ToString())))
            throw new BusinessException("That payment method is switched off in Settings.");
        var sequence = (await db.Invoices.IgnoreQueryFilters().Where(i => i.TenantId == tenantId).MaxAsync(i => (int?)i.Sequence) ?? 0) + 1;
        var invoice = new Invoice
        {
            BranchId = request.BranchId, CustomerId = customerId, AppointmentId = appointment?.Id, RequestId = request.RequestId,
            Sequence = sequence, Number = InvoiceNumber(salon, sequence, clock.Today), Status = InvoiceStatus.Finalized,
            SubTotal = result.SubTotal, Discount = result.Discount, Taxable = result.Taxable, ShareToken = Guid.NewGuid(),
            Cgst = request.InterState ? 0 : result.Cgst, Sgst = request.InterState ? 0 : result.Sgst, Igst = request.InterState ? result.Cgst + result.Sgst : 0, Total = result.Total, Paid = paid,
            PointsEarned = customerId is null ? 0 : await PointsForAsync(salon, result.Total, lines),
            PointsRedeemed = request.RedeemPoints, CouponCode = coupon?.Code,
            Lines = lines,
            Payments = payments.Select(p => new Payment { Mode = p.Mode, Amount = p.Amount, Reference = p.Mode == PaymentMode.GiftCard ? StoredValueService.NormaliseCode(p.Reference) : p.Reference?.Trim() }).ToList()
        };
        if (advance > 0) invoice.Payments.Add(new Payment { Mode = PaymentMode.Online, Amount = advance, Reference = "Booking advance" });
        db.Invoices.Add(invoice);

        foreach (var sold in lines.Where(l => l.Kind == ItemKind.Product).GroupBy(l => l.ItemId))
        {
            var quantity = sold.Sum(l => l.Quantity);
            // Conditional update: it cannot take stock below zero even against a concurrent sale.
            var required = quantity + await db.HeldAsync(request.BranchId, sold.Key, clock.UtcNow);
            var updated = await db.Stocks.Where(s => s.BranchId == request.BranchId && s.ProductId == sold.Key && s.Quantity >= required)
                .ExecuteUpdateAsync(u => u.SetProperty(s => s.Quantity, s => s.Quantity - quantity));
            if (updated == 0) throw new BusinessException($"Not enough stock of {sold.First().Description}.");
            db.StockMovements.Add(new StockMovement { BranchId = request.BranchId, ProductId = sold.Key, Type = StockMovementType.Sale, Quantity = -quantity, Reference = invoice.Number });
            if (await db.Stocks.AnyAsync(s => s.BranchId == request.BranchId && s.ProductId == sold.Key && s.Quantity <= s.Product!.MinimumStock))
                if (salon.NotifyLowStock) db.Notifications.Add(new Notification { Kind = "Stock", Title = $"Low stock: {sold.First().Description}", Url = "/Owner/Products" });
        }

        if (coupon is not null)
            await db.Coupons.Where(x => x.Id == coupon.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.Used, x => x.Used + 1));
        foreach (var used in lines.Where(l => l.SessionsUsed > 0).GroupBy(l => l.MembershipId!.Value))
        {
            var sessions = used.Sum(l => l.SessionsUsed);
            await db.Memberships.Where(x => x.Id == used.Key && x.SessionsLeft != null)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.SessionsLeft, x => x.SessionsLeft - sessions));
        }

        await ConsumeMaterialsAsync(request.BranchId, lines, invoice.Number);

        if (appointment is not null) appointment.Status = AppointmentStatus.Completed;

        foreach (var line in lines.Where(l => l.Kind == ItemKind.Membership))
        {
            await db.SaveChangesAsync();
            var plan = await db.MembershipPlans.SingleAsync(p => p.Id == line.ItemId);
            for (var n = 0; n < (int)line.Quantity; n++)
            {
                // Buying the same plan again renews it: the new term starts when the running one ends.
                var running = await db.Memberships.Where(m => m.CustomerId == customerId && m.PlanId == plan.Id && m.Status == MembershipStatus.Active && m.EndsOn >= clock.Today)
                    .MaxAsync(m => (DateOnly?)m.EndsOn);
                var starts = running?.AddDays(1) ?? clock.Today;
                db.Memberships.Add(new CustomerMembership { CustomerId = customerId!.Value, PlanId = plan.Id, InvoiceId = invoice.Id, StartsOn = starts,
                    EndsOn = starts.AddDays(plan.ValidityDays - 1), SessionsLeft = plan.ServiceId is null ? null : plan.Sessions });
            }
        }

        if (customerId is int buyer)
        {
            await db.SaveChangesAsync();
            await db.PointsAsync(buyer, -request.RedeemPoints, $"Redeemed on {invoice.Number}", invoice.Id);
            await db.PointsAsync(buyer, invoice.PointsEarned, $"Earned on {invoice.Number}", invoice.Id);
            await RewardReferralAsync(salon, buyer, invoice);
        }

        if (payments.Any(p => !p.Mode.IsMoney()))
        {
            await db.SaveChangesAsync();
            foreach (var p in payments.Where(p => !p.Mode.IsMoney()))
                await StoredValueService.SpendAsync(db, clock.Today, p.Mode, customerId, p.Amount, p.Reference, invoice.Id, invoice.Number);
        }

        db.Audit("Invoice created", $"{invoice.Number} {invoice.Total:0.00}");
        await db.SaveChangesAsync();
        return invoice;
    }

    /// <summary>
    /// Deducts what each billed service normally uses. A shortage never blocks the bill (the service has
    /// been given): available stock stops at zero and the movement records the shortfall. Refunds do not put used
    /// material back.
    /// </summary>
    private async Task ConsumeMaterialsAsync(int branchId, IReadOnlyList<InvoiceLine> lines, string reference)
    {
        var performed = lines.Where(l => l.Kind == ItemKind.Service).GroupBy(l => (l.ItemId, l.EmployeeId))
            .Select(g => (ServiceId: g.Key.ItemId, g.Key.EmployeeId, Quantity: g.Sum(l => l.Quantity))).ToList();
        if (performed.Count == 0) return;
        var ids = performed.Select(p => p.ServiceId).Distinct().ToList();
        var combos = await db.Services.AsNoTracking().Where(s => ids.Contains(s.Id) && s.ComboServiceIds != "").ToDictionaryAsync(s => s.Id, s => s.ComboServiceIds);
        var parts = combos.ToDictionary(c => c.Key, c => c.Value.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList());
        var wanted = ids.Concat(parts.Values.SelectMany(p => p)).Distinct().ToList();
        var materials = await db.ServiceMaterials.AsNoTracking().Include(m => m.Product).Where(m => wanted.Contains(m.ServiceId)).ToListAsync();
        var left = new Dictionary<int, (int? Id, decimal Quantity)>();
        foreach (var work in performed)
        {
            // A combo with its own list uses that; otherwise the lists of the services inside it.
            var own = materials.Where(m => m.ServiceId == work.ServiceId).ToList();
            if (own.Count == 0 && parts.TryGetValue(work.ServiceId, out var inside)) own = materials.Where(m => inside.Contains(m.ServiceId)).ToList();
            foreach (var group in own.GroupBy(m => m.ProductId))
            {
                var needed = Math.Round(group.Sum(m => m.Amount * work.Quantity / m.Product!.ContentPerUnit), 4);
                if (!left.TryGetValue(group.Key, out var stock))
                {
                    var row = await db.Stocks.AsNoTracking().SingleOrDefaultAsync(s => s.BranchId == branchId && s.ProductId == group.Key);
                    var held = await db.HeldAsync(branchId, group.Key, clock.UtcNow);
                    stock = (row?.Id, Math.Max(0, (row?.Quantity ?? 0) - held));
                }
                var used = Math.Min(needed, stock.Quantity);
                // Safe under the billing lock: every stock writer takes it.
                if (used > 0) await db.Stocks.Where(s => s.Id == stock.Id).ExecuteUpdateAsync(u => u.SetProperty(s => s.Quantity, s => s.Quantity - used));
                left[group.Key] = (stock.Id, stock.Quantity - used);
                db.StockMovements.Add(new StockMovement { BranchId = branchId, ProductId = group.Key, Type = StockMovementType.Consumption, Quantity = -used,
                    ServiceId = work.ServiceId, EmployeeId = work.EmployeeId, Reference = used < needed ? $"{reference} (short {needed - used:0.####})" : reference });
            }
        }
    }

    private async Task<int> PointsForAsync(Tenant salon, decimal total, IReadOnlyList<InvoiceLine> lines)
    {
        var ids = lines.Where(l => l.Kind == ItemKind.Service).Select(l => l.ItemId).ToList();
        var bonus = await db.Services.Where(s => ids.Contains(s.Id) && s.BonusPoints > 0).ToDictionaryAsync(s => s.Id, s => s.BonusPoints);
        return (total <= 0 ? 0 : (int)(total / 100m * salon.PointsPer100))
            + lines.Where(l => l.Kind == ItemKind.Service).Sum(l => bonus.GetValueOrDefault(l.ItemId) * (int)l.Quantity);
    }

    /// <summary>A referred customer's first bill rewards both people, once.</summary>
    private async Task RewardReferralAsync(Tenant salon, int customerId, Invoice invoice)
    {
        var referrer = await db.Customers.Where(c => c.Id == customerId).Select(c => c.ReferredById).SingleAsync();
        if (referrer is null || await db.Invoices.IgnoreQueryFilters().AnyAsync(i => i.TenantId == salon.Id && i.CustomerId == customerId && i.Id != invoice.Id && i.Status == InvoiceStatus.Finalized)) return;
        await db.PointsAsync(referrer.Value, salon.ReferralPoints, $"Referral reward, {invoice.Number}", invoice.Id);
        await db.PointsAsync(customerId, salon.ReferredPoints, $"Welcome for joining through a friend, {invoice.Number}", invoice.Id);
    }

    /// <summary>Totals for the billing screen; nothing is saved.</summary>
    public async Task<BillResult> PreviewAsync(BillRequest request)
    {
        var salon = await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == db.CurrentTenantId);
        return (await PriceAsync(salon, request)).Result;
    }

    /// <summary>Collects some or all of an unpaid balance.</summary>
    public async Task CollectAsync(int invoiceId, PaymentMode mode, decimal amount, string? reference)
    {
        var tenantId = db.CurrentTenantId ?? throw new UnauthorizedAccessException();
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"billing:{tenantId}");
        db.ChangeTracker.Clear();
        var invoice = await db.Invoices.SingleOrDefaultAsync(i => i.Id == invoiceId) ?? throw new BusinessException("Invoice not found.");
        if (invoice.Status != InvoiceStatus.Finalized || amount <= 0 || amount != BillingCalculator.Round(amount) || amount > invoice.Balance)
            throw new BusinessException($"Enter an amount up to the balance of {invoice.Balance:0.00}.");
        if (!mode.IsMoney()) await StoredValueService.SpendAsync(db, clock.Today, mode, invoice.CustomerId, amount, reference, invoice.Id, invoice.Number);
        invoice.Paid += amount;
        db.Payments.Add(new Payment { InvoiceId = invoice.Id, Mode = mode, Amount = amount, Reference = mode == PaymentMode.GiftCard ? StoredValueService.NormaliseCode(reference) : reference?.Trim() });
        db.Audit("Payment", $"{invoice.Number} {amount:0.00}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private async Task<Priced> PriceAsync(Tenant salon, BillRequest request)
    {
        var (branchId, items, invoiceDiscount) = (request.BranchId, request.Items, request.InvoiceDiscount);
        if (request.DiscountPercent is < 0 or > 100) throw new BusinessException("Discount percent must be between 0 and 100.");
        var today = clock.Today;
        var customer = request.CustomerId is int cid ? await db.Customers.AsNoTracking().SingleOrDefaultAsync(c => c.Id == cid) : null;
        var held = customer is null || !request.UseMembership ? [] : await db.Memberships.AsNoTracking().Include(m => m.Plan)
            .Where(m => m.CustomerId == customer.Id && m.Status == MembershipStatus.Active && m.StartsOn <= today && m.EndsOn >= today).ToListAsync();
        var sessionsLeft = held.ToDictionary(m => m.Id, m => m.SessionsLeft ?? int.MaxValue);
        // Prices and tax rates always come from the catalogue, never from the browser.
        var lines = new List<InvoiceLine>();
        var percents = new Dictionary<int, decimal>();
        var offers = new Dictionary<int, decimal>();
        foreach (var item in items)
        {
            var line = new InvoiceLine { Kind = item.Kind, ItemId = item.ItemId, Quantity = item.Quantity, Discount = item.Discount };
            if (item.Kind == ItemKind.Service)
            {
                var service = await db.Services.SingleOrDefaultAsync(s => s.Id == item.ItemId && s.IsActive)
                    ?? throw new BusinessException("A service on the bill is not available.");
                var local = await db.ServiceBranches.AsNoTracking().SingleOrDefaultAsync(x => x.ServiceId == service.Id && x.BranchId == branchId);
                if (local is { Available: false }) throw new BusinessException($"{service.Name} is not offered at this branch.");
                (line.Description, line.UnitPrice, line.GstPercent) = (service.Name, local?.Price ?? service.Price, service.GstPercent);
                offers[service.Id] = service.DiscountPercent;
            }
            else if (item.Kind == ItemKind.Membership)
            {
                var plan = await db.MembershipPlans.SingleOrDefaultAsync(p => p.Id == item.ItemId && p.IsActive)
                    ?? throw new BusinessException("A membership on the bill is not available.");
                if (customer is null) throw new BusinessException("Choose the customer buying the membership.");
                if (item.Quantity != 1) throw new BusinessException("Sell one membership per line.");
                (line.Description, line.UnitPrice, line.GstPercent) = (plan.Name, plan.Price, plan.GstPercent);
            }
            else
            {
                var product = await db.Products.SingleOrDefaultAsync(p => p.Id == item.ItemId && p.IsActive)
                    ?? throw new BusinessException("A product on the bill is not available.");
                (line.Description, line.UnitPrice, line.GstPercent) = (product.Name, product.SellingPrice, product.GstPercent);
            }
            if (item.EmployeeId is int employeeId)
            {
                var employee = await db.Employees.SingleOrDefaultAsync(e => e.Id == employeeId && e.BranchId == branchId && e.IsActive)
                    ?? throw new BusinessException("Staff member not found at this branch.");
                line.EmployeeId = employee.Id;
                percents[employee.Id] = employee.CommissionPercent;
                if (item.Kind == ItemKind.Service && !employee.CanPerform([item.ItemId])) throw new BusinessException($"{employee.FullName} does not perform {line.Description}.");
            }
            lines.Add(line);
        }

        foreach (var line in lines.Where(l => l.Kind == ItemKind.Service && l.Quantity > 0))
        {
            var gross = BillingCalculator.Round(line.Quantity * line.UnitPrice);
            var package = line.Quantity == Math.Floor(line.Quantity)
                ? held.Where(m => m.Plan!.ServiceId == line.ItemId && sessionsLeft[m.Id] >= line.Quantity).OrderBy(m => m.EndsOn).FirstOrDefault() : null;
            if (package is not null)
            {
                sessionsLeft[package.Id] -= (int)line.Quantity;
                (line.MembershipId, line.SessionsUsed, line.Discount) = (package.Id, (int)line.Quantity, gross);
                continue;
            }
            if (offers[line.ItemId] > 0) line.Discount = Math.Min(gross, line.Discount + BillingCalculator.Round(gross * offers[line.ItemId] / 100m));
            var member = held.Where(m => m.Plan!.ServiceId == null && m.Plan.DiscountPercent > 0).OrderByDescending(m => m.Plan!.DiscountPercent).FirstOrDefault();
            if (member is not null)
                (line.MembershipId, line.Discount) = (member.Id, Math.Min(gross, line.Discount + BillingCalculator.Round(gross * member.Plan!.DiscountPercent / 100m)));
        }

        BillResult Calculate(decimal discount)
        {
            try
            {
                return BillingCalculator.Calculate(lines.Select(l => new BillLineInput(l.Quantity, l.UnitPrice, l.Discount, l.GstPercent)).ToList(),
                    discount, salon.PricesIncludeTax);
            }
            catch (ArgumentException ex) { throw new BusinessException(ex.Message); }
        }

        if (request.DiscountPercent > 0)
        {
            var before = lines.Sum(l => BillingCalculator.Round(l.Quantity * l.UnitPrice) - BillingCalculator.Round(l.Discount));
            invoiceDiscount += BillingCalculator.Round(before * request.DiscountPercent / 100m);
        }

        // Coupon and points come off after line and manual discounts.
        var result = Calculate(invoiceDiscount);
        var net = lines.Sum(l => BillingCalculator.Round(l.Quantity * l.UnitPrice) - BillingCalculator.Round(l.Discount)) - BillingCalculator.Round(invoiceDiscount);
        var extra = 0m;
        Coupon? coupon = null;
        if (!string.IsNullOrWhiteSpace(request.CouponCode))
        {
            var code = request.CouponCode.Trim().ToUpperInvariant();
            coupon = await db.Coupons.AsNoTracking().SingleOrDefaultAsync(c => c.Code == code && c.IsActive);
            if (coupon is null || today < coupon.ValidFrom || today > coupon.ValidTo || (coupon.MaxUses is int max && coupon.Used >= max))
                throw new BusinessException("That coupon is not valid.");
            if (net < coupon.MinimumBill) throw new BusinessException($"The coupon needs a bill of at least {coupon.MinimumBill:0.00}.");
            extra = Math.Min(net, coupon.Percent > 0 ? BillingCalculator.Round(net * coupon.Percent / 100m) : coupon.Amount);
        }
        if (request.RedeemPoints != 0)
        {
            if (customer is null || salon.PointValue <= 0) throw new BusinessException("Points cannot be redeemed on this bill.");
            if (request.RedeemPoints < salon.MinimumRedeemPoints || request.RedeemPoints > customer.LoyaltyPoints)
                throw new BusinessException($"Redeem between {salon.MinimumRedeemPoints} and {customer.LoyaltyPoints} points.");
            var value = BillingCalculator.Round(request.RedeemPoints * salon.PointValue);
            if (value > net - extra) throw new BusinessException("Those points are worth more than the bill.");
            extra += value;
        }
        if (extra > 0) result = Calculate(invoiceDiscount + extra);

        var rules = percents.Count == 0 ? [] : await db.CommissionRules.AsNoTracking().ToListAsync();
        for (var i = 0; i < lines.Count; i++)
        {
            var r = result.Lines[i];
            (lines[i].Discount, lines[i].Taxable, lines[i].Tax, lines[i].Total) = (r.Discount, r.Taxable, r.Tax, r.Total);
            if (lines[i].Kind != ItemKind.Membership && lines[i].EmployeeId is int e)
                lines[i].Commission = CommissionFor(rules, lines[i], e, percents[e]);
        }

        return new(lines, result, coupon);
    }

    /// <summary>
    /// The closest rule wins: this person and item, then the item for anyone, then this person for every item of the
    /// kind, then everyone. With no rule, services pay the staff member's own percentage and products pay nothing.
    /// </summary>
    private static decimal CommissionFor(IReadOnlyList<CommissionRule> rules, InvoiceLine line, int employeeId, decimal ownPercent)
    {
        var rule = rules.Where(r => r.Kind == line.Kind && (r.EmployeeId == null || r.EmployeeId == employeeId) && (r.ItemId == null || r.ItemId == line.ItemId))
            .OrderByDescending(r => (r.ItemId != null ? 2 : 0) + (r.EmployeeId != null ? 1 : 0)).ThenByDescending(r => r.Id).FirstOrDefault();
        if (rule is null) return line.Kind == ItemKind.Service ? SalonRules.Commission(line.Taxable, ownPercent) : 0;
        return SalonRules.Commission(line.Taxable, rule.Percent) + BillingCalculator.Round(rule.Amount * line.Quantity);
    }

    /// <summary>Full refund: returns money and stock and takes back loyalty points. Refunded bills drop out of commission totals.</summary>
    public Task RefundAsync(int invoiceId, PaymentMode mode) => ReverseAsync(invoiceId, mode);

    /// <summary>Voids a bill made in error on the same day; money goes back the way it came.</summary>
    public Task CancelAsync(int invoiceId) => ReverseAsync(invoiceId, null);

    private async Task ReverseAsync(int invoiceId, PaymentMode? mode)
    {
        var tenantId = db.CurrentTenantId ?? throw new UnauthorizedAccessException();
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"billing:{tenantId}");
        var invoice = await db.Invoices.Include(i => i.Lines).SingleOrDefaultAsync(i => i.Id == invoiceId)
            ?? throw new BusinessException("Invoice not found.");
        if (invoice.Status != InvoiceStatus.Finalized) throw new BusinessException("This invoice is already refunded or cancelled.");
        if (mode == PaymentMode.GiftCard) throw new BusinessException("Money cannot be returned onto a gift card. Return it to the customer's wallet or by cash, UPI, card or bank.");
        if (invoice.Credited > 0) throw new BusinessException("This invoice has a credit note. Return the remaining items with another credit note.");
        if (mode is null && DateOnly.FromDateTime(clock.ToLocal(invoice.CreatedDate)) != clock.Today)
            throw new BusinessException("Only today's bills can be cancelled. Use a refund instead.");

        foreach (var sold in invoice.Lines.Where(l => l.Kind == ItemKind.Product).GroupBy(l => l.ItemId))
        {
            var quantity = sold.Sum(l => l.Quantity);
            await db.Stocks.Where(s => s.BranchId == invoice.BranchId && s.ProductId == sold.Key)
                .ExecuteUpdateAsync(u => u.SetProperty(s => s.Quantity, s => s.Quantity + quantity));
            db.StockMovements.Add(new StockMovement { BranchId = invoice.BranchId, ProductId = sold.Key, Type = StockMovementType.Refund, Quantity = quantity, Reference = invoice.Number });
        }
        // Everything this bill did to anyone's points is undone, including referral rewards.
        foreach (var given in await db.LoyaltyTransactions.Where(t => t.InvoiceId == invoice.Id).GroupBy(t => t.CustomerId).Select(g => new { g.Key, Sum = g.Sum(t => t.Points) }).ToListAsync())
            await db.PointsAsync(given.Key, -given.Sum, $"Reversal of {invoice.Number}", invoice.Id);
        var granted = await db.Memberships.Include(m => m.Plan).Where(m => m.InvoiceId == invoice.Id).ToListAsync();
        foreach (var membership in granted)
        {
            var ids = granted.Select(m => m.Id).ToList();
            if (await db.InvoiceLines.AnyAsync(l => l.MembershipId != null && ids.Contains(l.MembershipId.Value)
                && db.Invoices.Any(i => i.Id == l.InvoiceId && i.Status == InvoiceStatus.Finalized)))
                throw new BusinessException("A membership sold on this bill has been used, so it cannot be refunded here.");
            membership.Status = MembershipStatus.Cancelled;
        }
        foreach (var used in invoice.Lines.Where(l => l.SessionsUsed > 0).GroupBy(l => l.MembershipId!.Value))
        {
            var sessions = used.Sum(l => l.SessionsUsed);
            await db.Memberships.Where(x => x.Id == used.Key && x.SessionsLeft != null)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.SessionsLeft, x => x.SessionsLeft + sessions));
        }
        if (invoice.CouponCode != null)
            await db.Coupons.Where(x => x.Code == invoice.CouponCode && x.Used > 0).ExecuteUpdateAsync(u => u.SetProperty(x => x.Used, x => x.Used - 1));
        if (invoice.Paid > 0)
        {
            if (mode == PaymentMode.Wallet) await StoredValueService.GiveBackAsync(db, PaymentMode.Wallet, invoice.CustomerId, invoice.Paid, null, invoice.Id, $"Refund of {invoice.Number}");
            if (mode is null)
                foreach (var spent in await db.Payments.Where(p => p.InvoiceId == invoice.Id && p.Amount > 0 && (p.Mode == PaymentMode.Wallet || p.Mode == PaymentMode.GiftCard)).ToListAsync())
                    await StoredValueService.GiveBackAsync(db, spent.Mode, invoice.CustomerId, spent.Amount, spent.Reference, invoice.Id, $"Cancelled {invoice.Number}");
            if (mode is PaymentMode back) db.Payments.Add(new Payment { InvoiceId = invoice.Id, Mode = back, Amount = -invoice.Paid, Reference = "Refund" });
            else
                foreach (var taken in await db.Payments.Where(p => p.InvoiceId == invoice.Id).GroupBy(p => p.Mode).Select(g => new { g.Key, Sum = g.Sum(p => p.Amount) }).ToListAsync())
                    db.Payments.Add(new Payment { InvoiceId = invoice.Id, Mode = taken.Key, Amount = -taken.Sum, Reference = "Cancelled" });
        }
        if (invoice.AppointmentId is int billed)
        {
            var appointment = await db.Appointments.SingleOrDefaultAsync(a => a.Id == billed);
            if (appointment is not null) appointment.AdvancePaid = 0;
        }

        invoice.Status = mode is null ? InvoiceStatus.Cancelled : InvoiceStatus.Refunded;
        invoice.RefundedUtc = clock.UtcNow;
        db.Audit(mode is null ? "Invoice cancelled" : "Invoice refunded", $"{invoice.Number} {invoice.Paid:0.00}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    /// <summary>
    /// Returns some items: issues a credit note, puts returned products back into stock, takes back the matching
    /// loyalty points and unpaid commission, and hands back only money that is no longer owed.
    /// </summary>
    public async Task<CreditNote> CreditAsync(int invoiceId, IReadOnlyList<CreditItem> items, string? reason, PaymentMode mode, bool restock)
    {
        var tenantId = db.CurrentTenantId ?? throw new UnauthorizedAccessException();
        if (string.IsNullOrWhiteSpace(reason)) throw new BusinessException("Give a reason for the credit note.");
        var wanted = items.Where(i => i.Quantity > 0).ToList();
        if (wanted.Count == 0 || wanted.Select(i => i.LineId).Distinct().Count() != wanted.Count) throw new BusinessException("Choose what is being returned.");

        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"billing:{tenantId}");
        db.ChangeTracker.Clear();
        var invoice = await db.Invoices.Include(i => i.Lines).SingleOrDefaultAsync(i => i.Id == invoiceId) ?? throw new BusinessException("Invoice not found.");
        if (invoice.Status != InvoiceStatus.Finalized) throw new BusinessException("This invoice is refunded or cancelled.");

        var sequence = (await db.CreditNotes.IgnoreQueryFilters().Where(c => c.TenantId == tenantId).MaxAsync(c => (int?)c.Sequence) ?? 0) + 1;
        var note = new CreditNote { BranchId = invoice.BranchId, InvoiceId = invoice.Id, Sequence = sequence, Number = $"CN-{sequence:000000}", Reason = reason.Trim() };
        foreach (var item in wanted)
        {
            var line = invoice.Lines.SingleOrDefault(l => l.Id == item.LineId) ?? throw new BusinessException("That item is not on this bill.");
            if (line.Kind == ItemKind.Membership || line.SessionsUsed > 0) throw new BusinessException("Membership items can only be reversed with a full refund.");
            var left = line.Quantity - line.CreditedQuantity;
            if (item.Quantity > left) throw new BusinessException($"Only {left:0.##} of {line.Description} can be returned.");

            // The last part takes whatever is left, so paise never drift.
            var last = item.Quantity == left;
            var taxable = last ? line.Taxable - line.CreditedTaxable : BillingCalculator.Round(line.Taxable * item.Quantity / line.Quantity);
            var tax = last ? line.Tax - line.CreditedTax : BillingCalculator.Round(line.Tax * item.Quantity / line.Quantity);
            if (line.PayslipId is null) line.Commission = last ? 0 : BillingCalculator.Round(line.Commission * (left - item.Quantity) / left);
            line.CreditedQuantity += item.Quantity;
            line.CreditedTaxable += taxable;
            line.CreditedTax += tax;
            note.Taxable += taxable;
            note.Tax += tax;
            note.Total += taxable + tax;
            note.Lines.Add(new CreditNoteLine { InvoiceLineId = line.Id, Description = line.Description, Quantity = item.Quantity, Total = taxable + tax });

            if (line.Kind == ItemKind.Product && restock)
            {
                await db.Stocks.Where(s => s.BranchId == invoice.BranchId && s.ProductId == line.ItemId)
                    .ExecuteUpdateAsync(u => u.SetProperty(s => s.Quantity, s => s.Quantity + item.Quantity));
                db.StockMovements.Add(new StockMovement { BranchId = invoice.BranchId, ProductId = line.ItemId, Type = StockMovementType.Refund, Quantity = item.Quantity, Reference = note.Number });
            }
        }

        invoice.Credited += note.Total;
        invoice.CreditedTaxable += note.Taxable;
        note.MoneyReturned = Math.Max(0, invoice.Paid - (invoice.Total - invoice.Credited));
        if (note.MoneyReturned > 0)
        {
            if (mode == PaymentMode.GiftCard) throw new BusinessException("Money cannot be returned onto a gift card. Return it to the customer's wallet or by cash, UPI, card or bank.");
            if (mode == PaymentMode.Wallet) await StoredValueService.GiveBackAsync(db, PaymentMode.Wallet, invoice.CustomerId, note.MoneyReturned, null, invoice.Id, $"Credit note {note.Number}");
            invoice.Paid -= note.MoneyReturned;
            db.Payments.Add(new Payment { InvoiceId = invoice.Id, Mode = mode, Amount = -note.MoneyReturned, Reference = note.Number });
        }
        if (invoice.PointsEarned > 0 && invoice.Total > 0)
        {
            var points = (int)Math.Floor(invoice.PointsEarned * note.Total / invoice.Total);
            if (points > 0) await db.PointsAsync(invoice.CustomerId!.Value, -points, $"Returned on {note.Number}", invoice.Id);
        }
        db.CreditNotes.Add(note);
        db.Audit("Credit note", $"{note.Number} on {invoice.Number}: {note.Total:0.00}, returned {note.MoneyReturned:0.00}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return note;
    }

    /// <summary>Adds or removes stock with a ledger entry.</summary>
    public async Task AdjustStockAsync(int branchId, int productId, decimal change, string? reason)
    {
        if (change == 0) throw new BusinessException("Enter a quantity.");
        var tenantId = db.CurrentTenantId ?? throw new UnauthorizedAccessException();
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"billing:{tenantId}");
        db.ChangeTracker.Clear();
        if (!await db.Branches.AnyAsync(b => b.Id == branchId) || !await db.Products.AnyAsync(p => p.Id == productId))
            throw new BusinessException("Branch or product not found.");
        var stock = await db.Stocks.SingleOrDefaultAsync(s => s.BranchId == branchId && s.ProductId == productId);
        if (stock is null) db.Stocks.Add(stock = new BranchStock { BranchId = branchId, ProductId = productId });
        if (stock.Quantity + change < 0) throw new BusinessException("Stock cannot go below zero.");
        if (change < 0 && stock.Quantity + change < await db.HeldAsync(branchId, productId, clock.UtcNow))
            throw new BusinessException("Some units are reserved for pickup. Review the open orders first.");
        stock.Quantity += change;
        db.StockMovements.Add(new StockMovement { BranchId = branchId, ProductId = productId, Type = StockMovementType.Adjustment, Quantity = change, Reference = reason?.Trim() });
        db.Audit("Stock adjusted", $"Product {productId} branch {branchId}: {change}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public static string InvoiceNumber(Tenant salon, int sequence, DateOnly today)
    {
        if (!salon.InvoiceYearInNumber) return $"{salon.InvoicePrefix}-{sequence:000000}";
        var year = today.Month >= salon.FinancialYearStartMonth ? today.Year : today.Year - 1;
        var label = salon.FinancialYearStartMonth == 1 ? $"{year}" : $"{year % 100:00}-{(year + 1) % 100:00}";
        return $"{salon.InvoicePrefix}/{label}/{sequence:000000}";
    }
}
