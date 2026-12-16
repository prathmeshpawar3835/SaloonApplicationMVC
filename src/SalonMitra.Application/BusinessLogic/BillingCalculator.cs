namespace SalonMitra.Application.BusinessLogic;

public record BillLineInput(decimal Quantity, decimal UnitPrice, decimal Discount, decimal GstPercent);
public record BillLineResult(decimal Gross, decimal Discount, decimal Taxable, decimal Tax, decimal Total);
public record BillResult(IReadOnlyList<BillLineResult> Lines, decimal SubTotal, decimal Discount,
    decimal Taxable, decimal Cgst, decimal Sgst, decimal Total);

/// <summary>
/// Line discounts apply first. The invoice discount is then shared across lines by value, so each
/// line's GST is worked out on what was actually charged.
/// </summary>
public static class BillingCalculator
{
    public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public static BillResult Calculate(IReadOnlyList<BillLineInput> lines, decimal invoiceDiscount, bool pricesIncludeTax)
    {
        if (lines.Count == 0) throw new ArgumentException("A bill needs at least one item.");
        foreach (var l in lines)
        {
            if (l.Quantity <= 0) throw new ArgumentException("Quantity must be more than zero.");
            if (l.UnitPrice < 0 || l.Discount < 0) throw new ArgumentException("Price and discount cannot be negative.");
            if (l.GstPercent is < 0 or > 100) throw new ArgumentException("GST rate must be between 0 and 100.");
            if (l.Discount > Round(l.Quantity * l.UnitPrice)) throw new ArgumentException("Discount is more than the item amount.");
        }

        var gross = lines.Select(l => Round(l.Quantity * l.UnitPrice)).ToArray();
        var net = lines.Select((l, i) => gross[i] - Round(l.Discount)).ToArray();
        var netSum = net.Sum();
        var discount = Round(invoiceDiscount);
        if (discount < 0 || discount > netSum) throw new ArgumentException("Invoice discount must be between 0 and the bill amount.");

        var results = new List<BillLineResult>(lines.Count);
        var remaining = discount;
        var remainingNet = netSum;
        for (var i = 0; i < lines.Count; i++)
        {
            // Sharing what is left over what is left keeps every share within its line and sums exactly.
            var share = remainingNet == 0 ? 0 : Round(remaining * net[i] / remainingNet);
            remaining -= share;
            remainingNet -= net[i];

            var amount = net[i] - share;
            var rate = lines[i].GstPercent / 100m;
            var tax = pricesIncludeTax ? amount - Round(amount / (1 + rate)) : Round(amount * rate);
            var taxable = pricesIncludeTax ? amount - tax : amount;
            results.Add(new BillLineResult(gross[i], Round(lines[i].Discount) + share, taxable, tax, taxable + tax));
        }

        var totalTax = results.Sum(r => r.Tax);
        var cgst = Round(totalTax / 2);
        return new BillResult(results, gross.Sum(), results.Sum(r => r.Discount), results.Sum(r => r.Taxable),
            cgst, totalTax - cgst, results.Sum(r => r.Total));
    }
}
