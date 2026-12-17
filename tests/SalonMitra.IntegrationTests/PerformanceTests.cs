using System.Diagnostics;
using System.Text.Json;
using Xunit.Abstractions;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class PerformanceTests(AppFixture app, ITestOutputHelper output)
{
    [Fact]
    public async Task Public_requests_under_small_concurrent_load()
    {
        using var client = app.Browser();
        string[] paths = ["/discover", "/book/glow-studio", "/health/ready"];
        foreach (var path in paths)
        {
            using var response = await client.GetAsync(path);
            response.EnsureSuccessStatusCode();
        }

        const int workers = 8;
        const int requestsPerWorker = 12;
        var measurements = await Task.WhenAll(Enumerable.Range(0, workers).Select(async worker =>
        {
            var results = new List<(string Path, double Milliseconds)>();
            for (var request = 0; request < requestsPerWorker; request++)
            {
                var path = paths[(request + worker) % paths.Length];
                var start = Stopwatch.GetTimestamp();
                using var response = await client.GetAsync(path);
                response.EnsureSuccessStatusCode();
                results.Add((path, Stopwatch.GetElapsedTime(start).TotalMilliseconds));
            }
            return results;
        }));
        var summary = measurements.SelectMany(series => series).GroupBy(result => result.Path).Select(group =>
        {
            var values = group.Select(result => result.Milliseconds).Order().ToArray();
            var p95 = values[(int)Math.Ceiling(values.Length * .95) - 1];
            return new { Route = group.Key, Samples = values.Length, P95Milliseconds = Math.Round(p95, 2) };
        });
        output.WriteLine(JsonSerializer.Serialize(summary));
    }
}
