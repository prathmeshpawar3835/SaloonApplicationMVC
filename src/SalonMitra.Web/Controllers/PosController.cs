using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Controllers;

/// <summary>What happens to a bill besides saving it: holding, returns, cancelling, PDF and sharing.</summary>
public partial class BillingController
{
    [HttpPost]
    public async Task<IActionResult> Hold(BillForm form, [FromForm] string? label)
    {
        if (form.Items.Count == 0) throw new BusinessException("Add at least one item before holding the bill.");
        if (!await db.Branches.AnyAsync(b => b.Id == form.BranchId && (tenant.BranchId == null || b.Id == tenant.BranchId))) return NotFound();
        var held = form.HeldId is int id ? await db.HeldBills.SingleOrDefaultAsync(h => h.Id == id) : null;
        if (held is null) db.HeldBills.Add(held = new HeldBill { BranchId = form.BranchId });
        var customer = form.CustomerId is int cid ? await db.Customers.Where(c => c.Id == cid).Select(c => c.FullName).SingleOrDefaultAsync() : null;
        held.Label = string.IsNullOrWhiteSpace(label) ? customer ?? "Walk-in" : label.Trim()[..Math.Min(label.Trim().Length, 60)];
        // Payments are not kept: money is only recorded when the bill is finalised.
        form.Payments = [];
        form.HeldId = null;
        held.Payload = JsonSerializer.Serialize(form);
        await db.SaveChangesAsync();
        TempData["Success"] = "Bill held.";
        return RedirectToAction(nameof(Index), new { branchId = form.BranchId });
    }

    [HttpPost]
    public async Task<IActionResult> Discard(int id)
    {
        var held = await db.HeldBills.SingleOrDefaultAsync(h => h.Id == id);
        if (held is null) return NotFound();
        db.HeldBills.Remove(held);
        await db.SaveChangesAsync();
        TempData["Success"] = "Held bill removed.";
        return RedirectToAction(nameof(Index), new { branchId = held.BranchId });
    }

    [HttpPost, Authorize(Roles = Roles.Owner)]
    public async Task<IActionResult> Cancel(int id)
    {
        await billing.CancelAsync(id);
        TempData["Success"] = "Invoice cancelled.";
        return RedirectToAction(nameof(Invoice), new { id });
    }

    [HttpPost, Authorize(Roles = Roles.Owner)]
    public async Task<IActionResult> Credit(int id, List<CreditItem> items, string? reason, PaymentMode mode, bool restock)
    {
        var note = await billing.CreditAsync(id, items, reason, mode, restock);
        TempData["Success"] = $"{note.Number} issued.";
        return RedirectToAction(nameof(Invoice), new { id });
    }

    private async Task<Invoice?> LoadAsync(int id) =>
        await db.Invoices.AsNoTracking().Include(i => i.Lines).Include(i => i.Payments).Include(i => i.Customer).Include(i => i.Branch)
            .SingleOrDefaultAsync(i => i.Id == id);

    public async Task<IActionResult> Pdf(int id, string? layout)
    {
        var invoice = await LoadAsync(id);
        if (invoice is null) return NotFound();
        var salon = await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == invoice.TenantId);
        var clock = HttpContext.RequestServices.GetRequiredService<SalonClock>();
        var bytes = InvoicePdf.Build(salon, invoice, clock.ToLocal(invoice.CreatedDate).ToString(Prefs.DateTime), (layout ?? salon.InvoiceTemplate) == "thermal");
        return File(bytes, "application/pdf", invoice.Number.Replace('/', '-') + ".pdf");
    }

    /// <summary>The address a customer can open to get this bill, without signing in.</summary>
    private string ReceiptLink(Invoice invoice)
    {
        var configured = HttpContext.RequestServices.GetRequiredService<IConfiguration>()["App:PublicUrl"];
        var root = string.IsNullOrWhiteSpace(configured) ? $"{Request.Scheme}://{Request.Host}" : configured.TrimEnd('/');
        return $"{root}/receipt/{invoice.ShareToken:N}";
    }

    [HttpPost]
    public async Task<IActionResult> Email(int id)
    {
        var services = HttpContext.RequestServices;
        var invoice = await LoadAsync(id);
        if (invoice is null) return NotFound();
        if (string.IsNullOrWhiteSpace(invoice.Customer?.Email)) throw new BusinessException("This customer has no email address.");
        // The link must come from configuration: the request's host name can be forged.
        if (string.IsNullOrWhiteSpace(services.GetRequiredService<IConfiguration>()["App:PublicUrl"]))
            throw new BusinessException("Set the public web address (App:PublicUrl) before emailing bills.");
        if (!services.GetRequiredService<SalonMitra.Infrastructure.Integrations.IMessageSender>().IsConfigured(MessageChannel.Email))
            throw new BusinessException("Email is not set up yet, so nothing was sent.");
        var salon = await db.Tenants.AsNoTracking().Where(t => t.Id == invoice.TenantId).Select(t => t.Name).SingleAsync();
        db.Messages.Add(new OutboxMessage
        {
            Channel = MessageChannel.Email, Recipient = invoice.Customer.Email, Subject = $"Your bill {invoice.Number} from {salon}",
            Body = $"Thank you for visiting {salon}. Your bill {invoice.Number} for {invoice.Total:0.00} is here: {ReceiptLink(invoice)}",
            NextAttemptUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        TempData["Success"] = "Email queued for sending.";
        return RedirectToAction(nameof(Invoice), new { id });
    }

    /// <summary>Creates a gateway order for the balance; the page it opens can be shown or sent to the customer.</summary>
    [HttpPost]
    public async Task<IActionResult> PayOnline(int id)
    {
        var invoice = await LoadAsync(id);
        if (invoice is null || invoice.Status != InvoiceStatus.Finalized) return NotFound();
        var order = await HttpContext.RequestServices.GetRequiredService<CommerceService>()
            .StartAsync(invoice.TenantId, PaymentPurpose.Invoice, invoice.Id, invoice.Balance, invoice.CustomerId);
        return Redirect($"/pay/{order.ProviderOrderId}?back=%2FBilling%2FInvoice%2F{id}");
    }
}

[Route("receipt")]
public class ReceiptController(AppDbContext db, SalonClock clock) : Controller
{
    [HttpGet("{token:guid}"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(Guid token)
    {
        if (token == Guid.Empty) return NotFound();
        var tenantId = await db.Invoices.IgnoreQueryFilters().Where(i => i.ShareToken == token).Select(i => (int?)i.TenantId).SingleOrDefaultAsync();
        if (tenantId is null) return NotFound();
        HttpContext.Items[HttpTenantContext.PortalTenant] = tenantId.Value;
        var invoice = await db.Invoices.AsNoTracking().Include(i => i.Lines).Include(i => i.Payments).Include(i => i.Customer).Include(i => i.Branch)
            .SingleAsync(i => i.ShareToken == token);
        var salon = await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == tenantId);
        return File(InvoicePdf.Build(salon, invoice, clock.ToLocal(invoice.CreatedDate).ToString("dd MMM yyyy, hh:mm tt"), false),
            "application/pdf", invoice.Number.Replace('/', '-') + ".pdf");
    }
}
