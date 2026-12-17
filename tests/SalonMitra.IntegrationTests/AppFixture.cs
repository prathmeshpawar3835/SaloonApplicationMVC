using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SalonMitra.Domain.Interfaces;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.IntegrationTests;

public record FakeTenant(int? TenantId, int? BranchId = null) : ITenantContext
{
    public string? UserName => "test";
}

/// <summary>The real app against a throwaway SQL Server database. Set SALONMITRA_TEST_SERVER to use another server.</summary>
public sealed class AppFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _connection =
        $"Server={Environment.GetEnvironmentVariable("SALONMITRA_TEST_SERVER") ?? @".\SQLEXPRESS"};Database=SalonMitraTest_{Guid.NewGuid():N};Trusted_Connection=True;TrustServerCertificate=True";

    public string Password { get; } = $"Aa1!{Guid.NewGuid():N}";
    public const string AdminEmail = "admin@test.local";
    public const string WebhookSecret = "webhook-signing-value-for-tests";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration(c => c.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = _connection,
            ["Bootstrap:SuperAdminEmail"] = AdminEmail,
            ["Bootstrap:SuperAdminPassword"] = Password,
            ["Demo:Password"] = Password,
            ["RateLimiting:LoginPerMinute"] = "1000",
            ["Jobs:Enabled"] = "false",
            ["Storage:Path"] = Path.Combine(Path.GetTempPath(), $"SalonMitraTests_{Guid.NewGuid():N}"),
            ["Razorpay:WebhookSecret"] = WebhookSecret,
            ["Serilog:MinimumLevel:Default"] = "Warning",
        }));
    }

    public Task InitializeAsync()
    {
        _ = Services; // starts the app, which migrates and seeds
        return Task.CompletedTask;
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        // The app is stopped first: its job server would otherwise hold the database open.
        await base.DisposeAsync();
        await using var db = Db(new FakeTenant(null));
        await db.Database.EnsureDeletedAsync();
    }

    public AppDbContext Db(ITenantContext tenant) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(_connection).Options, tenant);

    public async Task<(int TenantId, string Slug)> CreateGrowthSalonAsync()
    {
        var slug = $"test-{Guid.NewGuid():N}";
        await using var platform = Db(new FakeTenant(null));
        var plan = await platform.Plans.SingleAsync(p => p.Code == "GROWTH");
        using var scope = Services.CreateScope();
        var tenant = await scope.ServiceProvider.GetRequiredService<OnboardingService>().RegisterAsync(
            new NewSalon(slug, slug, "Test owner", $"owner@{slug}.test", Password, "Main", plan.Id, Trial: false));
        return (tenant.Id, tenant.Slug);
    }

    public SalonClock Clock => Services.GetRequiredService<SalonClock>();

    public HttpClient Browser() => CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });

    public static async Task<string> TokenAsync(HttpClient client, string url)
    {
        var html = await client.GetStringAsync(url);
        return Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
    }

    public async Task<HttpClient> SignInAsync(string email, string portal)
    {
        var client = Browser();
        var token = await TokenAsync(client, $"/Account/Login?portal={portal}");
        var response = await client.PostAsync("/Account/Login", Form(("__RequestVerificationToken", token), ("Email", email), ("Password", Password), ("Portal", portal)));
        Assert.Equal(System.Net.HttpStatusCode.Redirect, response.StatusCode);
        return client;
    }

    public static FormUrlEncodedContent Form(params (string Key, string Value)[] fields) =>
        new(fields.Select(f => new KeyValuePair<string, string>(f.Key, f.Value)));
}

[CollectionDefinition("app")]
public class AppCollection : ICollectionFixture<AppFixture>;
