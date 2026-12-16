namespace SalonMitra.Web.Infrastructure;

public record ChartData(string Type, string Label, IReadOnlyList<string> Labels, IReadOnlyList<decimal> Values)
{
    public bool HasData => Values.Any(v => v != 0);
}
