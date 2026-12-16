using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.Web.Infrastructure;

public static class ReportExport
{
    public static string Text(object? value) => value switch
    {
        null => "",
        decimal d => d.ToString("0.##"),
        DateOnly date => date.ToString(Prefs.Date),
        _ => value.ToString() ?? ""
    };

    public static byte[] Excel(Report report)
    {
        using var book = new XLWorkbook();
        var sheet = book.Worksheets.Add("Report");
        for (var c = 0; c < report.Columns.Length; c++) sheet.Cell(1, c + 1).Value = report.Columns[c];
        sheet.Row(1).Style.Font.Bold = true;
        for (var r = 0; r < report.Rows.Count; r++)
            for (var c = 0; c < report.Columns.Length; c++)
            {
                var cell = sheet.Cell(r + 2, c + 1);
                // Text is assigned as a value, never as a formula, so a name starting with "=" stays text.
                switch (report.Rows[r][c])
                {
                    case null: break;
                    case decimal d: cell.Value = d; break;
                    case int i: cell.Value = i; break;
                    case DateOnly date: cell.Value = date.ToDateTime(TimeOnly.MinValue); break;
                    case var other: cell.Value = other.ToString(); break;
                }
            }
        sheet.Columns().AdjustToContents(1, Math.Min(report.Rows.Count + 1, 200));
        using var stream = new MemoryStream();
        book.SaveAs(stream);
        return stream.ToArray();
    }

    public static byte[] Pdf(Report report, string salon, string period) => Document.Create(document => document.Page(page =>
    {
        page.Size(report.Columns.Length > 5 ? PageSizes.A4.Landscape() : PageSizes.A4);
        page.Margin(28);
        page.DefaultTextStyle(t => t.FontSize(9));
        page.Header().PaddingBottom(8).Column(column =>
        {
            column.Item().Text(salon).FontSize(14).Bold();
            column.Item().Text($"{report.Title} · {period}");
        });
        page.Content().Table(table =>
        {
            table.ColumnsDefinition(c => { foreach (var _ in report.Columns) c.RelativeColumn(); });
            table.Header(h => { foreach (var name in report.Columns) h.Cell().BorderBottom(1).Padding(3).Text(name).Bold(); });
            foreach (var row in report.Rows)
                foreach (var value in row)
                    table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(3).Text(Text(value));
        });
        page.Footer().AlignRight().Text(t => { t.Span("Page "); t.CurrentPageNumber(); t.Span(" of "); t.TotalPages(); });
    })).GeneratePdf();
}
