using FluentValidation;
using System.Globalization;
using Hangfire;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SalonMitra.Domain.Interfaces;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Integrations;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog((context, log) => log.ReadFrom.Configuration(context.Configuration).WriteTo.Console().Enrich.FromLogContext());

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<SalonClock>();
builder.Services.AddScoped<ITenantContext, HttpTenantContext>();
builder.Services.AddScoped<BackgroundSalonContext>();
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
builder.Services.AddScoped<CustomerCookieEvents>();
builder.Services.AddScoped<CustomerSignIn>();
builder.Services.AddAuthentication().AddCookie(SalonMitra.Web.Controllers.BookController.Scheme, o =>
{
    o.Cookie.Name = "salonmitra.customer";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Cookie.SecurePolicy = builder.Environment.IsProduction() ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
    o.ExpireTimeSpan = CustomerSignIn.SessionLifetime;
    o.SlidingExpiration = false;
    o.EventsType = typeof(CustomerCookieEvents);
});

builder.Services.AddScoped<SubscriptionService>();
builder.Services.AddScoped<OnboardingService>();
builder.Services.AddScoped<WaitlistService>();
builder.Services.AddScoped<NoShowService>();
builder.Services.AddScoped<ConsentService>();
builder.Services.AddScoped<ReviewService>();
builder.Services.AddScoped<ImageService>();
builder.Services.AddScoped<ShopService>();
builder.Services.AddOptions<ShopReservationOptions>().BindConfiguration("Shop:Reservations")
    .Validate(options => options.HoldHours is >= 1 and <= 168, "Shop:Reservations:HoldHours must be between 1 and 168.")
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
builder.Services.AddOptions<SalonAiOptions>().BindConfiguration("Ai");
builder.Services.AddHttpClient("salon-ai", client =>
{
    client.BaseAddress = new Uri("https://api.openai.com/v1/");
    client.Timeout = TimeSpan.FromSeconds(120);
    client.MaxResponseContentBufferSize = 12 * 1024 * 1024;
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddScoped<ISalonAi, OpenAiSalonAi>();
builder.Services.AddScoped<SalonAiService>();
builder.Services.AddSingleton<AiPreviewStore>();
builder.Services.AddScoped<AiBusinessMetrics>();
builder.Services.AddOptions<AiWhatsAppOptions>().BindConfiguration("AiWhatsApp");
builder.Services.AddScoped<AiWhatsAppAssistant>();
builder.Services.AddHangfire((sp, config) => config.UseRecommendedSerializerSettings().UseSimpleAssemblyNameTypeSerializer().UseSqlServerStorage(Database(sp)));
builder.Services.AddHangfireServer(o => o.WorkerCount = 2);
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
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", tags: ["ready"], timeout: TimeSpan.FromSeconds(5));
builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = context =>
        context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier);
builder.Services.AddOptions<LoginRateLimitOptions>().BindConfiguration("RateLimiting")
    .Validate(options => options.LoginPerMinute > 0, "RateLimiting:LoginPerMinute must be positive.")
    .ValidateOnStart();
builder.Services.AddOptions<BackgroundJobOptions>().BindConfiguration("Jobs");

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("login", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = http.RequestServices.GetRequiredService<IOptions<LoginRateLimitOptions>>().Value.LoginPerMinute,
            Window = TimeSpan.FromMinutes(1)
        }));
});

var app = builder.Build();
Localizer.Load(Path.Combine(AppContext.BaseDirectory, "Resources", "lang"));
Localizer.LogMissing = app.Configuration.GetValue("Localization:LogMissing", false);
Serilog.Log.Information("Startup: environment {Env}, relaxed password rules {Weak}, admin password set {Admin}, demo password set {Demo}", app.Environment.EnvironmentName, app.Configuration.GetValue("Development:WeakPasswords", false), !string.IsNullOrEmpty(app.Configuration["Bootstrap:SuperAdminPassword"]), !string.IsNullOrEmpty(app.Configuration["Demo:Password"]));
SalonMitra.Infrastructure.Integrations.TestModes.Allowed = !app.Environment.IsProduction();

// Only pages a person opens get the friendly page; posts, webhooks and file downloads keep their plain status.
static bool BrowserPage(HttpContext context) =>
    HttpMethods.IsGet(context.Request.Method)
    && !context.Request.Path.StartsWithSegments("/hubs")
    && !context.Request.Path.StartsWithSegments("/files")
    && !context.Request.Path.StartsWithSegments("/health")
    && !context.Request.Path.StartsWithSegments("/api")
    && (context.Request.GetTypedHeaders().Accept is not { Count: > 0 } accepted
        || accepted.Any(type => type.Quality.GetValueOrDefault(1) > 0
            && (type.MediaType.Equals("text/html", StringComparison.OrdinalIgnoreCase)
                || type.MediaType.Equals("*/*", StringComparison.Ordinal))));
app.UseMiddleware<CorrelationMiddleware>();
app.UseWhen(BrowserPage, b => b.UseStatusCodePagesWithReExecute("/Account/Status", "?code={0}"));
if (!app.Environment.IsDevelopment())
{
    app.UseWhen(BrowserPage, branch => branch.UseExceptionHandler("/Account/Error"));
    app.UseWhen(context => !BrowserPage(context), branch => branch.UseExceptionHandler(new ExceptionHandlerOptions
    {
        ExceptionHandler = async context =>
        {
            var problemDetails = context.RequestServices.GetRequiredService<IProblemDetailsService>();
            await problemDetails.TryWriteAsync(new ProblemDetailsContext { HttpContext = context });
        }
    }));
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

app.UseHttpsRedirection();
var culture = new CultureInfo("en-IN");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(culture), SupportedCultures = [culture], SupportedUICultures = [culture],
    RequestCultureProviders = []
});
app.UseSerilogRequestLogging(options => options.EnrichDiagnosticContext = (diagnostics, context) =>
    diagnostics.Set("TraceId", context.TraceIdentifier));
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<PreferencesMiddleware>();
app.UseMiddleware<TranslationMiddleware>();
app.UseAuthorization();

app.MapStaticAssets();
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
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
if (app.Services.GetRequiredService<IOptions<BackgroundJobOptions>>().Value.Enabled)
    ScheduledJobs.Register(app.Services.GetRequiredService<IRecurringJobManager>());

app.Run();

public partial class Program;
