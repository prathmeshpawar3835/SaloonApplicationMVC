using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Integrations;

namespace SalonMitra.Infrastructure.Services;

/// <summary>Subscription invoices and online payments. Money is applied exactly once, under a database lock.</summary>
public class CommerceService(AppDbContext db, SubscriptionService subscriptions, Razorpay razorpay, SalonClock clock)
{
    public async Task<SubscriptionInvoice> CreateInvoiceAsync(int tenantId, int planId, string? coupon)
    {
        var quote = await subscriptions.QuoteAsync(tenantId, planId, coupon);
        // An unpaid request for the same salon is replaced, so only one is ever waiting.
        await db.SubscriptionInvoices.Where(i => i.TenantId == tenantId && i.Status == InvoicePaymentStatus.Pending)
            .ExecuteUpdateAsync(u => u.SetProperty(i => i.Status, InvoicePaymentStatus.Cancelled));
        var invoice = new SubscriptionInvoice
        {
            TenantId = tenantId, PlanId = planId, Kind = quote.Kind, Price = quote.Price, Credit = quote.Credit,
            Discount = quote.Discount, Tax = quote.Tax, Total = quote.Total, CouponCode = quote.CouponCode
        };
        db.SubscriptionInvoices.Add(invoice);
        await db.SaveChangesAsync();
        if (invoice.Total == 0) await MarkPaidAsync(invoice.Id, "No charge", null);
        return invoice;
    }

    /// <summary>Activates the plan the invoice is for. Calling it again does nothing.</summary>
    public async Task MarkPaidAsync(int invoiceId, string paidBy, string? reference)
    {
        var owned = db.Database.CurrentTransaction is null;
        await using var tx = owned ? await db.Database.BeginTransactionAsync() : null;
        await db.LockAsync($"subscription-invoice:{invoiceId}");
        var invoice = await db.SubscriptionInvoices.SingleOrDefaultAsync(i => i.Id == invoiceId) ?? throw new BusinessException("Invoice not found.");
        if (invoice.Status == InvoicePaymentStatus.Paid) return;
        var subscription = await subscriptions.AssignAsync(invoice.TenantId, invoice.PlanId, trial: false, invoice.Total - invoice.Tax, invoice.Tax);
        (invoice.Status, invoice.PaidBy, invoice.PaidUtc, invoice.Reference, invoice.SubscriptionId) = (InvoicePaymentStatus.Paid, paidBy, clock.UtcNow, reference, subscription.Id);
        if (invoice.CouponCode is not null)
            await db.SubscriptionCoupons.Where(c => c.Code == invoice.CouponCode).ExecuteUpdateAsync(u => u.SetProperty(c => c.Used, c => c.Used + 1));
        db.ToOwners("Payment", $"Subscription payment received: {invoice.Total:0.00}", "/Owner/Subscription", invoice.TenantId);
        db.Audit("Subscription payment", $"Invoice {invoiceId}: {invoice.Total:0.00} by {paidBy}", invoice.TenantId);
        await db.SaveChangesAsync();
        if (owned) await tx!.CommitAsync();
    }

    /// <summary>
    /// For salons that switched on auto-renewal: raises the renewal invoice three days before the term ends and tells the owner.
    /// The owner pays it from the subscription page. Charging a saved card without the owner is not done.
    /// </summary>
    public async Task<int> RaiseAutoRenewalsAsync()
    {
        var today = clock.Today;
        var raised = 0;
        foreach (var tenantId in await db.Tenants.Where(t => t.AutoRenew && t.Status == TenantStatus.Active).Select(t => t.Id).ToListAsync())
        {
            var current = await db.Subscriptions.Where(s => s.TenantId == tenantId).OrderByDescending(s => s.EndsOn == null).ThenByDescending(s => s.EndsOn).FirstOrDefaultAsync();
            if (current is not { EndsOn: DateOnly ends, IsTrial: false, CancelledOn: null } || ends > today.AddDays(3)) continue;
            if (await db.Subscriptions.AnyAsync(s => s.TenantId == tenantId && s.StartsOn > ends)) continue;
            if (await db.SubscriptionInvoices.AnyAsync(i => i.TenantId == tenantId && i.Status == InvoicePaymentStatus.Pending && i.Kind == SubscriptionChange.Renewal)) continue;
            try
            {
                var invoice = await CreateInvoiceAsync(tenantId, current.PlanId, null);
                db.ToOwners("Payment", $"Your renewal invoice of {invoice.Total:0.00} is ready. Pay it to keep your plan running.", "/Owner/Subscription", tenantId);
                await db.SaveChangesAsync();
                raised++;
            }
            catch (BusinessException) { db.ChangeTracker.Clear(); }
        }
        return raised;
    }

    public async Task<PaymentOrder> StartAsync(int tenantId, PaymentPurpose purpose, int referenceId, decimal amount, int? customerId = null)
    {
        if (!razorpay.IsConfigured) throw new BusinessException("Online payment is not set up.");
        if (amount <= 0) throw new BusinessException("There is nothing to pay.");
        var orderId = await razorpay.CreateOrderAsync(amount, $"{purpose}-{referenceId}")
            ?? throw new BusinessException("The payment gateway could not be reached. Please try again.");
        var order = new PaymentOrder { TenantId = tenantId, Purpose = purpose, ReferenceId = referenceId, Amount = amount, ProviderOrderId = orderId, CustomerId = customerId };
        db.PaymentOrders.Add(order);
        await db.SaveChangesAsync();
        return order;
    }

    /// <summary>Applies a verified payment. Safe to call from both the browser return and the webhook.</summary>
    public async Task<PaymentOrder?> CompleteAsync(string providerOrderId, string paymentId, decimal verifiedAmount)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"gateway:{providerOrderId}");
        await db.LockAsync($"provider-payment:{paymentId}");
        var order = await db.PaymentOrders.SingleOrDefaultAsync(o => o.ProviderOrderId == providerOrderId);
        if (order is null || order.ProviderOrderId != providerOrderId || order.Amount <= 0 || order.Amount != verifiedAmount ||
            db.CurrentTenantId != order.TenantId) return null;
        if (order.Status is GatewayStatus.Paid or GatewayStatus.Refunded)
            return order.ProviderPaymentId == paymentId ? order : null;
        if (await db.PaymentOrders.AnyAsync(o => o.ProviderPaymentId == paymentId && o.Id != order.Id)) return null;
        if (order.Purpose == PaymentPurpose.Subscription && !await db.SubscriptionInvoices
            .AnyAsync(i => i.Id == order.ReferenceId && i.TenantId == order.TenantId && i.Total == verifiedAmount)) return null;
        if (order.Purpose == PaymentPurpose.Invoice) await db.LockAsync($"billing:{order.TenantId}");
        (order.Status, order.ProviderPaymentId) = (GatewayStatus.Paid, paymentId);

        switch (order.Purpose)
        {
            case PaymentPurpose.Subscription:
                await MarkPaidAsync(order.ReferenceId, "Razorpay", paymentId);
                break;
            case PaymentPurpose.BookingAdvance:
                var appointment = await db.Appointments.IgnoreQueryFilters().SingleOrDefaultAsync(a => a.Id == order.ReferenceId && a.TenantId == order.TenantId);
                if (appointment is not null) appointment.AdvancePaid += order.Amount;
                break;
            case PaymentPurpose.Invoice:
                var invoice = await db.Invoices.IgnoreQueryFilters().SingleOrDefaultAsync(i => i.Id == order.ReferenceId && i.TenantId == order.TenantId);
                if (invoice is { Status: InvoiceStatus.Finalized })
                {
                    // Anything already settled at the counter is noted for a refund rather than overpaid.
                    var applied = Math.Min(order.Amount, invoice.Balance);
                    if (applied > 0)
                    {
                        invoice.Paid += applied;
                        db.Payments.Add(new Payment { TenantId = order.TenantId, InvoiceId = invoice.Id, Mode = PaymentMode.Online, Amount = applied, Reference = paymentId });
                    }
                    if (applied < order.Amount) order.Note = $"Paid {order.Amount - applied:0.00} more than was due. Refund it.";
                }
                break;
            case PaymentPurpose.Membership:
                var plan = await db.MembershipPlans.IgnoreQueryFilters().SingleOrDefaultAsync(p => p.Id == order.ReferenceId && p.TenantId == order.TenantId);
                if (plan is not null && order.CustomerId is int customerId)
                {
                    db.Memberships.Add(new CustomerMembership
                    {
                        TenantId = order.TenantId, CustomerId = customerId, PlanId = plan.Id, StartsOn = clock.Today,
                        EndsOn = clock.Today.AddDays(plan.ValidityDays - 1), SessionsLeft = plan.ServiceId is null ? null : plan.Sessions
                    });
                }
                break;
        }
        db.ToOwners("Payment", $"Online payment received: {order.Amount:0.00} ({order.Purpose})", "/Billing/History", order.TenantId);
        db.Audit("Online payment", $"{order.Purpose} {order.ReferenceId}: {order.Amount:0.00}", order.TenantId);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return order;
    }

    /// <summary>Records a gateway event once. Returns false for a repeat.</summary>
    public async Task<bool> LogEventAsync(string eventId, string name, string? providerOrderId)
    {
        if (await db.PaymentLogs.AnyAsync(l => l.EventId == eventId)) return false;
        db.PaymentLogs.Add(new PaymentLog { EventId = eventId, Event = name, ProviderOrderId = providerOrderId, CreatedDate = clock.UtcNow });
        try { await db.SaveChangesAsync(); return true; }
        catch (DbUpdateException e) when (e.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            db.ChangeTracker.Clear();
            if (await db.PaymentLogs.AnyAsync(l => l.EventId == eventId)) return false;
            throw;
        }
    }

    public async Task FailAsync(string providerOrderId, string reason)
    {
        await db.PaymentOrders.Where(o => o.ProviderOrderId == providerOrderId && o.Status == GatewayStatus.Created)
            .ExecuteUpdateAsync(u => u.SetProperty(o => o.Status, GatewayStatus.Failed).SetProperty(o => o.Note, reason));
    }

    public async Task RefundAsync(int orderId, int tenantId)
    {
        var order = await db.PaymentOrders.SingleOrDefaultAsync(o => o.Id == orderId && o.TenantId == tenantId && o.Status == GatewayStatus.Paid)
            ?? throw new BusinessException("Payment not found.");
        if (!await razorpay.RefundAsync(order.ProviderPaymentId!, order.Amount)) throw new BusinessException("The gateway did not accept the refund.");
        order.Status = GatewayStatus.Refunded;
        db.Audit("Online refund", $"{order.Purpose} {order.ReferenceId}: {order.Amount:0.00}", tenantId);
        await db.SaveChangesAsync();
    }
}
