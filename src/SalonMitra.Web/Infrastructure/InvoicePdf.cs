using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;

namespace SalonMitra.Web.Infrastructure;

/// <summary>The tax invoice as a PDF, on an A4 page or an 80 mm thermal roll. "Rs." is used so every printer font can show it.</summary>
public static class InvoicePdf
{
    public static byte[] Build(Tenant salon, Invoice invoice, string when, bool thermal) => Document.Create(doc => doc.Page(page =>
    {
        if (thermal)
        {
            page.ContinuousSize(80, Unit.Millimetre);
            page.Margin(4, Unit.Millimetre);
            page.DefaultTextStyle(s => s.FontSize(8));
        }
        else
        {
            page.Size(PageSizes.A4);
            page.Margin(36);
            page.DefaultTextStyle(s => s.FontSize(10));
        }

        page.Content().Column(column =>
        {
            column.Spacing(4);
            column.Item().AlignCenter().Text(salon.Name).Bold().FontSize(thermal ? 12 : 18);
            var address = string.Join(" · ", new[] { invoice.Branch?.Name, invoice.Branch?.Address ?? salon.Address, salon.Phone }.Where(x => !string.IsNullOrWhiteSpace(x)));
            column.Item().AlignCenter().Text(address);
            if (salon.GstNumber is not null) column.Item().AlignCenter().Text($"GSTIN {salon.GstNumber}");
            column.Item().PaddingVertical(4).LineHorizontal(.5f);
            column.Item().Text($"{(invoice.Status == InvoiceStatus.Finalized ? "Tax invoice" : invoice.Status.ToString().ToUpperInvariant())} {invoice.Number}").Bold();
            column.Item().Text($"{when} · {invoice.Customer?.FullName ?? "Walk-in customer"}");

            column.Item().PaddingTop(4).Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.RelativeColumn(thermal ? 4 : 5);
                    c.RelativeColumn(1);
                    c.RelativeColumn(2);
                    if (!thermal) { c.RelativeColumn(2); c.RelativeColumn(1); }
                    c.RelativeColumn(2);
                });
                table.Header(h =>
                {
                    h.Cell().Text("Item").Bold();
                    h.Cell().AlignRight().Text("Qty").Bold();
                    h.Cell().AlignRight().Text("Rate").Bold();
                    if (!thermal) { h.Cell().AlignRight().Text("Discount").Bold(); h.Cell().AlignRight().Text("GST").Bold(); }
                    h.Cell().AlignRight().Text("Amount").Bold();
                });
                foreach (var l in invoice.Lines)
                {
                    table.Cell().Text(l.Description);
                    table.Cell().AlignRight().Text(l.Quantity.ToString("0.##"));
                    table.Cell().AlignRight().Text(l.UnitPrice.ToString("N2"));
                    if (!thermal) { table.Cell().AlignRight().Text(l.Discount.ToString("N2")); table.Cell().AlignRight().Text($"{l.GstPercent:0.##}%"); }
                    table.Cell().AlignRight().Text(l.Total.ToString("N2"));
                }
            });
            column.Item().PaddingVertical(4).LineHorizontal(.5f);

            void Total(string label, decimal value, bool bold = false) => column.Item().Row(row =>
            {
                var left = row.RelativeItem().AlignRight().Text(label);
                var right = row.ConstantItem(thermal ? 70 : 100).AlignRight().Text("Rs. " + value.ToString("N2"));
                if (bold) { left.Bold(); right.Bold(); }
            });
            if (invoice.Discount > 0) Total("Discount", invoice.Discount);
            Total("Taxable", invoice.Taxable);
            if (invoice.Igst > 0) Total("IGST", invoice.Igst);
            else { Total("CGST", invoice.Cgst); Total("SGST", invoice.Sgst); }
            Total("Total", invoice.Total, true);
            if (invoice.Credited > 0) Total("Credit notes", -invoice.Credited);
            foreach (var p in invoice.Payments) Total($"{(p.Amount < 0 ? "Returned" : "Paid")} ({p.Mode})", Math.Abs(p.Amount));
            if (invoice.Status == InvoiceStatus.Finalized && invoice.Balance > 0) Total("Balance due", invoice.Balance, true);
            if (salon.InvoiceFooter is not null) column.Item().PaddingTop(8).AlignCenter().Text(salon.InvoiceFooter);
        });
    })).GeneratePdf();
}
