using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.Data.SqlClient;
using Microsoft.Playwright;

namespace SalonMitra.UITests;

/// <summary>
/// Starts the real web app on a free port against a throwaway database and drives it with the Edge browser
/// already installed on the machine (set SALONMITRA_UI_CHANNEL to "chrome" to use Chrome instead).
/// </summary>
public sealed class UiFixture : IAsyncLifetime
{
    public const string AdminEmail = "admin@test.local";
    public string Password { get; } = $"Aa1!{Guid.NewGuid():N}";
    public string BaseUrl { get; private set; } = "";
    public IBrowser Browser { get; private set; } = null!;
    public static readonly string Root = FindRoot();

    private readonly string _server = Environment.GetEnvironmentVariable("SALONMITRA_TEST_SERVER") ?? @".\SQLEXPRESS";
    private readonly string _database = $"SalonMitraUi_{Guid.NewGuid():N}";
    private IPlaywright _playwright = null!;
    private Process _app = null!;

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SalonMitra.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Solution folder not found.");
    }

    public async Task InitializeAsync()
    {
        using (var listener = new TcpListener(IPAddress.Loopback, 0))
        {
            listener.Start();
            BaseUrl = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}";
            listener.Stop();
        }
        var configuration = AppContext.BaseDirectory.Contains($"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}") ? "Release" : "Debug";
        var start = new ProcessStartInfo("dotnet", $"run --no-build --no-launch-profile -c {configuration}")
        {
            WorkingDirectory = Path.Combine(Root, "src", "SalonMitra.Web"), UseShellExecute = false,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        start.Environment["ASPNETCORE_URLS"] = BaseUrl;
        start.Environment["ConnectionStrings__Default"] = $"Server={_server};Database={_database};Trusted_Connection=True;TrustServerCertificate=True";
        start.Environment["Bootstrap__SuperAdminEmail"] = AdminEmail;
        start.Environment["Bootstrap__SuperAdminPassword"] = Password;
        start.Environment["Demo__Password"] = Password;
        start.Environment["RateLimiting__LoginPerMinute"] = "1000";
        start.Environment["Jobs__Enabled"] = "false";
        start.Environment["Storage__Path"] = Path.Combine(Path.GetTempPath(), _database);
        _app = Process.Start(start)!;
        var log = new System.Text.StringBuilder();
        _app.OutputDataReceived += (_, e) => { lock (log) log.AppendLine(e.Data); };
        _app.ErrorDataReceived += (_, e) => { lock (log) log.AppendLine(e.Data); };
        _app.BeginOutputReadLine();
        _app.BeginErrorReadLine();

        using var http = new HttpClient();
        var ready = false;
        for (var i = 0; i < 120 && !ready && !_app.HasExited; i++)
        {
            try { ready = (await http.GetAsync(BaseUrl + "/health")).IsSuccessStatusCode; }
            catch (HttpRequestException) { }
            if (!ready) await Task.Delay(1000);
        }
        if (!ready) throw new InvalidOperationException("The app did not start:\n" + log);

        _playwright = await Playwright.CreateAsync();
        Browser = await _playwright.Chromium.LaunchAsync(new() { Channel = Environment.GetEnvironmentVariable("SALONMITRA_UI_CHANNEL") ?? "msedge" });
    }

    public async Task DisposeAsync()
    {
        if (Browser is not null) await Browser.CloseAsync();
        _playwright?.Dispose();
        // Only the process started here, and its children.
        if (_app is { HasExited: false }) { _app.Kill(entireProcessTree: true); await _app.WaitForExitAsync(); }
        SqlConnection.ClearAllPools();
        await using var sql = new SqlConnection($"Server={_server};Database=master;Trusted_Connection=True;TrustServerCertificate=True");
        await sql.OpenAsync();
        await using var drop = new SqlCommand($"IF DB_ID('{_database}') IS NOT NULL BEGIN ALTER DATABASE [{_database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_database}]; END", sql);
        await drop.ExecuteNonQueryAsync();
    }

    public async Task<IBrowserContext> ContextAsync(bool phone) => await Browser.NewContextAsync(new()
    {
        BaseURL = BaseUrl, ViewportSize = phone ? new() { Width = 375, Height = 812 } : new() { Width = 1366, Height = 800 },
        HasTouch = phone, IsMobile = phone
    });

    public async Task<IPage> SignInAsync(IBrowserContext context, string email, string portal)
    {
        var page = await context.NewPageAsync();
        await page.GotoAsync($"/Account/Login?portal={portal}");
        await page.FillAsync("input[name=Email]", email);
        await page.FillAsync("input[name=Password]", Password);
        await page.ClickAsync("main form button:not([type=button])");
        await page.WaitForURLAsync(u => !u.Contains("/Account/Login"));
        return page;
    }
}

[CollectionDefinition("ui")]
public class UiCollection : ICollectionFixture<UiFixture>;
