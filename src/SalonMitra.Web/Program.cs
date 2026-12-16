using FluentValidation;
using System.Globalization;
using Hangfire;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Interfaces;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Integrations;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;
using Serilog;

if (args is ["--probe"])
{
    using var probe = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(4) };
    try
    {
        using var response = await probe.GetAsync("http://127.0.0.1:8080/health/ready");
        Environment.ExitCode = response.IsSuccessStatusCode ? 0 : 1;
    }
    catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
    {
        Environment.ExitCode = 1;
    }
    return;
}

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog((context, log) => log.ReadFrom.Configuration(context.Configuration).WriteTo.Console().Enrich.FromLogContext());

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<SalonClock>();
builder.Services.AddScoped<ITenantContext, HttpTenantContext>();
static string Database(IServiceProvider sp) => sp.GetRequiredService<IConfiguration>().GetConnectionString("Default")
    ?? throw new InvalidOperationException("Set the ConnectionStrings:Default setting.");
builder.Services.AddSignalR();
builder.Services.AddSingleton<LivePush>();
builder.Services.AddDbContext<AppDbContext>((sp, o) => o.UseSqlServer(Database(sp)).AddInterceptors(sp.GetRequiredService<LivePush>()));

builder.Services.AddIdentity<AppUser, IdentityRole>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 10;
        // Development only: lets a short demo password such as 1234 be used. Ignored in every other environment.
        if (builder.Environment.IsDevelopment() && builder.Configuration.GetValue("Development:WeakPasswords", false))
        {
            o.Password.RequiredLength = 4;
            (o.Password.RequireDigit, o.Password.RequireUppercase, o.Password.RequireLowercase, o.Password.RequireNonAlphanumeric) = (false, false, false, false);
        }
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();
builder.Services.AddScoped<IUserClaimsPrincipalFactory<AppUser>, AppClaimsFactory>();
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));
builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Account/Login";
    o.AccessDeniedPath = "/Account/Denied";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Cookie.SecurePolicy = builder.Environment.IsProduction() ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
    o.SlidingExpiration = true;
});
builder.Services.AddAuthorization(Policies.Add);
builder.Services.AddAuthentication().AddCookie(SalonMitra.Web.Controllers.BookController.Scheme, o =>
{
    o.Cookie.Name = "salonmitra.customer";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Cookie.SecurePolicy = builder.Environment.IsProduction() ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
    o.ExpireTimeSpan = TimeSpan.FromDays(7);
});

builder.Services.AddScoped<SubscriptionService>();
builder.Services.AddScoped<OnboardingService>();
builder.Services.AddScoped<WaitlistService>();
builder.Services.AddScoped<NoShowService>();
builder.Services.AddScoped<ConsentService>();
builder.Services.AddScoped<ReviewService>();
builder.Services.AddScoped<ImageService>();
builder.Services.AddScoped<ShopService>();
builder.Services.AddOptions<ShopOptions>().BindConfiguration("Shop")
    .Validate(o => o.ReservationMinutes is >= 1 and <= 10080, "Shop reservation duration must be between one minute and seven days.")
    .ValidateOnStart();
builder.Services.AddScoped<RebookService>();
builder.Services.AddScoped<AccountingExportService>();
builder.Services.AddScoped<InsightService>();
builder.Services.AddScoped<StoredValueService>();
builder.Services.AddScoped<AppointmentService>();
builder.Services.AddScoped<BillingService>();
builder.Services.AddScoped<PurchaseService>();
builder.Services.AddScoped<HrService>();
builder.Services.AddScoped<CashService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<PortalService>();
builder.Services.AddScoped<CommerceService>();
builder.Services.AddScoped<AttendanceService>();
builder.Services.AddScoped<PerformanceService>();
builder.Services.AddScoped<CustomerService>();
builder.Services.AddSingleton<Razorpay>();
builder.Services.AddHttpClient("razorpay", c => c.Timeout = TimeSpan.FromSeconds(20));
var dbSettings = new DbSettingsSource();
((IConfigurationBuilder)builder.Configuration).Add(dbSettings);
builder.Services.AddSingleton(dbSettings);
// Keys must survive restarts and be shared by every instance, or sign-ins and stored secrets are lost.
var keys = builder.Services.AddDataProtection().SetApplicationName("SalonMitra");
if (builder.Configuration["DataProtection:Path"] is { Length: > 0 } keyPath) keys.PersistKeysToFileSystem(new DirectoryInfo(keyPath));
builder.Services.AddScoped<LedgerService>();
builder.Services.AddScoped<KhataService>();
builder.Services.AddScoped<IKhataReader, TesseractKhataReader>();
builder.Services.AddScoped<FileService>();
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient("messaging", c => c.Timeout = TimeSpan.FromSeconds(20));
builder.Services.AddSingleton<IMessageSender, MessageSender>();
builder.Services.AddScoped<MessageQueue>();
builder.Services.AddScoped<BackupService>();
builder.Services.AddScoped<ScheduledJobs>();
builder.Services.AddHangfire((sp, config) => config.UseRecommendedSerializerSettings().UseSimpleAssemblyNameTypeSerializer().UseSqlServerStorage(Database(sp)));
var jobOptions = builder.Configuration.GetSection("Jobs").Get<JobOptions>() ?? new();
if (jobOptions.WorkerCount is < 1 or > 64)
    throw new InvalidOperationException("Jobs:WorkerCount must be between 1 and 64.");
if (jobOptions.WorkerEnabled ?? jobOptions.Enabled)
    builder.Services.AddHangfireServer(options => options.WorkerCount = jobOptions.WorkerCount);
QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
// Keep Marathi and Hindi text readable in the page source instead of numeric entities.
builder.Services.AddWebEncoders(o => o.TextEncoderSettings = new System.Text.Encodings.Web.TextEncoderSettings(System.Text.Unicode.UnicodeRanges.All));
builder.Services.AddScoped<ThemeService>();

builder.Services.AddControllersWithViews(o =>
{
    o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    o.Filters.AddService<TenantGateFilter>();
    o.Filters.AddService<BusinessExceptionFilter>();
    o.Filters.AddService<SalonMitra.Web.Validators.FluentValidationFilter>();
});
builder.Services.AddScoped<TenantGateFilter>();
builder.Services.AddScoped<BusinessExceptionFilter>();
builder.Services.AddScoped<SalonMitra.Web.Validators.FluentValidationFilter>();
builder.Services.AddValidatorsFromAssemblyContaining<SalonMitra.Web.Validators.BranchInputValidator>();
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("login", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = builder.Configuration.GetValue("RateLimiting:LoginPerMinute", 10), Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();
Localizer.Load(Path.Combine(AppContext.BaseDirectory, "Resources", "lang"));
Localizer.LogMissing = app.Configuration.GetValue("Localization:LogMissing", false);
Serilog.Log.Information("Startup: environment {Env}, relaxed password rules {Weak}, admin password set {Admin}, demo password set {Demo}", app.Environment.EnvironmentName, app.Configuration.GetValue("Development:WeakPasswords", false), !string.IsNullOrEmpty(app.Configuration["Bootstrap:SuperAdminPassword"]), !string.IsNullOrEmpty(app.Configuration["Demo:Password"]));
SalonMitra.Infrastructure.Integrations.TestModes.Allowed = !app.Environment.IsProduction();

// Only pages a person opens get the friendly page; posts, webhooks and file downloads keep their plain status.
app.UseWhen(c => HttpMethods.IsGet(c.Request.Method) && !c.Request.Path.StartsWithSegments("/hubs") && !c.Request.Path.StartsWithSegments("/files"), b => b.UseStatusCodePagesWithReExecute("/Account/Status", "?code={0}"));
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Account/Error");
    app.UseHsts();
}

app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers.XContentTypeOptions = "nosniff";
    headers.XFrameOptions = "DENY";
    headers["Referrer-Policy"] = "same-origin";
    headers.ContentSecurityPolicy = "default-src 'self'; style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; " +
        "font-src 'self' https://fonts.gstatic.com; img-src 'self' data:; script-src 'self'; frame-ancestors 'none'";
    await next();
});

app.UseMiddleware<CorrelationMiddleware>();
// Container and orchestrator probes must also work before TLS termination.
app.UseHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions { Predicate = _ => false });
app.UseHealthChecks("/health/ready");
app.UseHttpsRedirection();
var culture = new CultureInfo("en-IN");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(culture), SupportedCultures = [culture], SupportedUICultures = [culture],
    RequestCultureProviders = []
});
app.UseRouting();
// Route values may contain receipt links and recovery tokens. Record the template only.
app.Use(async (context, next) =>
{
    var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "(unmatched)";
    var start = System.Diagnostics.Stopwatch.GetTimestamp();
    var failed = true;
    try
    {
        await next();
        failed = false;
    }
    finally
    {
        var status = failed ? 500 : context.Response.StatusCode;
        app.Logger.Log(status >= 500 ? LogLevel.Error : LogLevel.Information,
            "HTTP {Method} {Route} returned {Status} in {ElapsedMs:0.0} ms",
            context.Request.Method, route, status, System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }
});
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<PreferencesMiddleware>();
app.UseMiddleware<TranslationMiddleware>();
app.UseAuthorization();

app.MapStaticAssets();
app.MapHealthChecks("/health");
// Remembers a person's language on this browser; works before sign-in too.
app.MapGet("/lang/{code}", (string code, string? returnUrl, HttpContext http) =>
{
    if (Localizer.Codes.Contains(code))
        http.Response.Cookies.Append(Localizer.Cookie, code, new CookieOptions { MaxAge = TimeSpan.FromDays(365), HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = http.Request.IsHttps, IsEssential = true });
    return Results.LocalRedirect(!string.IsNullOrEmpty(returnUrl) && returnUrl.StartsWith('/') && !returnUrl.StartsWith("//") && !returnUrl.StartsWith("/\\") ? returnUrl : "/");
}).AllowAnonymous();
if (app.Environment.IsDevelopment() && Localizer.LogMissing)
    app.MapGet("/dev/missing-translations", () => Results.Json(Localizer.Missing.OrderByDescending(x => x.Value).Select(x => x.Key))).AllowAnonymous();
app.MapHub<LiveHub>("/hubs/live");
app.MapControllerRoute("areas", "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}").WithStaticAssets();
app.MapControllerRoute("home", "", new { controller = "Account", action = "Start" });
app.MapControllerRoute("default", "{controller}/{action=Index}/{id?}").WithStaticAssets();

// Development applies migrations itself; production runs them as a deployment step.
using (var scope = app.Services.CreateScope())
{
    if (app.Environment.IsDevelopment())
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    await DbSeeder.SeedAsync(scope.ServiceProvider, app.Configuration, app.Environment.IsDevelopment());
    await dbSettings.LoadAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>());
}

// Mapped only now: Hangfire creates its tables as soon as it is first used, and the database must exist by then.
app.MapHangfireDashboard("/jobs", new DashboardOptions { Authorization = [new SuperAdminDashboard()], DashboardTitle = "SalonMitra jobs" });
// Jobs:Enabled=false leaves the schedule off, for tests and for instances that should not run jobs.
if (app.Configuration.GetValue("Jobs:Enabled", true)) ScheduledJobs.Register(app.Services.GetRequiredService<IRecurringJobManager>());

app.Run();

public partial class Program;
