using Microsoft.EntityFrameworkCore;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class ReportTests(AppFixture app)
{
    [Fact]
    public async Task Every_report_runs_against_sql_server()
    {
        await using var platform = app.Db(new FakeTenant(null));
        var tenantId = (await platform.Tenants.SingleAsync(t => t.Slug == "glow-studio")).Id;
        await using var db = app.Db(new FakeTenant(tenantId));
        var reports = new ReportService(db, app.Clock);
        foreach (var (key, _, _) in ReportService.All)
        {
            var report = await reports.RunAsync(key, app.Clock.Today.AddDays(-40), app.Clock.Today, null);
            Assert.All(report.Rows, row => Assert.Equal(report.Columns.Length, row.Length));
        }
    }

    [Fact]
    public async Task Excel_and_pdf_downloads_work()
    {
        var owner = await app.SignInAsync("owner@glow.test", "Owner");
        foreach (var (format, type) in new[] { ("xlsx", "spreadsheetml"), ("pdf", "application/pdf") })
        {
            var response = await owner.GetAsync($"/Owner/Reports?key=sales-day&format={format}");
            Assert.True(response.IsSuccessStatusCode, $"{format}: {(int)response.StatusCode}");
            Assert.Contains(type, response.Content.Headers.ContentType!.MediaType);
            Assert.True((await response.Content.ReadAsByteArrayAsync()).Length > 500);
        }
    }
}
