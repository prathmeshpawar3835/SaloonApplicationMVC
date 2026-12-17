using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Integrations;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;
using SkiaSharp;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class SalonAiTests(AppFixture app)
{
    [Fact]
    public void Generated_previews_are_scoped_to_customer_and_can_be_deleted()
    {
        using var previews = new AiPreviewStore();
        var key = Assert.IsType<Guid>(previews.Save(1, 2, [10, 20, 30]));
        Assert.Equal(new byte[] { 10, 20, 30 }, previews.Read(1, 2, key));
        Assert.Null(previews.Read(1, 3, key));
        Assert.Null(previews.Read(2, 2, key));
        previews.Delete(1, 3, key);
        Assert.NotNull(previews.Read(1, 2, key));
        previews.Delete(1, 2, key);
        Assert.Null(previews.Read(1, 2, key));
    }

    [Fact]
    public async Task OpenAi_adapter_posts_to_the_real_api_contract_and_surfaces_provider_failure()
    {
        var handler = new TestAiHttpHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.openai.com/v1/") };
        var provider = new OpenAiSalonAi(new TestAiHttpClientFactory(http), Options.Create(new SalonAiOptions
        {
            ApiKey = "test-only", TextModel = "configured-text-model", ImageModel = "configured-image-model"
        }), NullLogger<OpenAiSalonAi>.Instance);
        Assert.Equal("provider test result", await provider.TextAsync("Read only", "Some aggregate totals", CancellationToken.None));
        Assert.Equal(new byte[] { 1, 2, 3 }, await provider.EditImageAsync("Preview hair color", [4, 5, 6], CancellationToken.None));
        handler.Fail = true;
        await Assert.ThrowsAsync<SalonAiUnavailableException>(() => provider.TextAsync("Read only", "Totals", CancellationToken.None));
    }

    [Fact]
    public async Task Disabled_customer_ai_explains_unavailability_and_other_ai_endpoints_stay_closed()
    {
        using var customer = app.Browser();
        using var owner = await app.SignInAsync("owner@glow.test", "Owner");
        using var studio = await customer.GetAsync("/book/glow-studio/ai");
        using var webhook = await customer.GetAsync("/webhooks/whatsapp/booking");
        using var assistant = await owner.GetAsync("/Owner/BusinessAssistant");
        Assert.Equal(HttpStatusCode.OK, studio.StatusCode);
        var studioPage = await studio.Content.ReadAsStringAsync();
        Assert.Contains("AI previews and recommendations are unavailable at this salon", studioPage);
        Assert.Contains("View services and book", studioPage);
        Assert.DoesNotContain("Generate preview", studioPage);
        Assert.Equal(HttpStatusCode.NotFound, webhook.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, assistant.StatusCode);
        Assert.Contains("NotInPlan", assistant.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Concurrent_ai_requests_cannot_exceed_the_platform_limit()
    {
        await using var platform = app.Db(new FakeTenant(null));
        var tenant = await platform.Tenants.SingleAsync(row => row.Slug == "glow-studio");
        var subscription = await platform.Subscriptions.Where(row => row.TenantId == tenant.Id && row.StartsOn <= app.Clock.Today)
            .OrderByDescending(row => row.StartsOn).ThenByDescending(row => row.Id).FirstAsync();
        var originalFeatures = subscription.Features;
        subscription.Features += $",{Features.Ai}";
        await platform.SaveChangesAsync();
        var previousUsage = await platform.AiUsages.IgnoreQueryFilters().CountAsync(row => !row.IsImage && row.DayUtc == DateOnly.FromDateTime(app.Clock.UtcNow));
        var previousSalonUsage = await platform.AiUsages.IgnoreQueryFilters().CountAsync(row => !row.IsImage && row.TenantId == tenant.Id && row.DayUtc == DateOnly.FromDateTime(app.Clock.UtcNow));
        var provider = new CountingProvider();
        var enabled = Options.Create(new SalonAiOptions
        {
            Enabled = true, BusinessAssistant = true, TextLimits = new AiDailyLimits { Platform = previousUsage + 1, Salon = previousSalonUsage + 1 }
        });
        try
        {
            async Task<bool> Ask()
            {
                await using var db = app.Db(new FakeTenant(tenant.Id));
                var service = new SalonAiService(db, app.Clock, new SubscriptionService(db, app.Clock), enabled, provider);
                try
                {
                    await service.TextAsync(SalonAiFeature.BusinessAssistant, null, "Test instructions", "Test input", CancellationToken.None);
                    return true;
                }
                catch (BusinessException) { return false; }
            }

            Assert.Single(await Task.WhenAll(Ask(), Ask(), Ask()), succeeded => succeeded);
            Assert.Equal(1, provider.Calls);
            await using var data = app.Db(new FakeTenant(tenant.Id));
            Assert.Equal(previousSalonUsage + 1, await data.AiUsages.CountAsync(row => !row.IsImage && row.DayUtc == DateOnly.FromDateTime(app.Clock.UtcNow)));
            var snapshot = await new AiBusinessMetrics(data, app.Clock, new SubscriptionService(data, app.Clock)).BuildAsync(null, CancellationToken.None);
            Assert.Equal(30, snapshot.PeriodEnds.DayNumber - snapshot.RecentStarts.DayNumber);
        }
        finally
        {
            subscription.Features = originalFeatures;
            await platform.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task Enabled_owner_and_customer_workflows_require_consent_and_render_private_previews()
    {
        await using var platform = app.Db(new FakeTenant(null));
        var tenant = await platform.Tenants.SingleAsync(row => row.Slug == "glow-studio");
        var subscription = await platform.Subscriptions.Where(row => row.TenantId == tenant.Id && row.StartsOn <= app.Clock.Today)
            .OrderByDescending(row => row.StartsOn).ThenByDescending(row => row.Id).FirstAsync();
        var originalFeatures = subscription.Features;
        subscription.Features += $",{Features.Ai}";
        await platform.SaveChangesAsync();
        using var bitmap = new SKBitmap(32, 32);
        bitmap.Erase(SKColors.Brown);
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Jpeg, 85);
        var provider = new WorkflowProvider(encoded.ToArray());
        var meta = new TestMetaHttpHandler();
        using var metaHttp = new HttpClient(meta);
        await using var configured = app.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Ai:Enabled"] = "true", ["Ai:BusinessAssistant"] = "true", ["Ai:ImagePreviews"] = "true", ["Ai:CustomerRecommendations"] = "true",
                ["Ai:WhatsAppBooking"] = "true", ["App:PublicUrl"] = "https://salon.example",
                ["AiWhatsApp:AppSecret"] = "workflow-test-secret", ["AiWhatsApp:VerifyToken"] = "workflow-test-token",
                ["AiWhatsApp:SalonByPhoneNumberId:12345678"] = "glow-studio", ["WhatsApp:AccessToken"] = "test-only",
                ["Ai:TextLimits:Platform"] = "100", ["Ai:TextLimits:Salon"] = "100", ["Ai:TextLimits:Customer"] = "10",
                ["Ai:ImageLimits:Platform"] = "100", ["Ai:ImageLimits:Salon"] = "100", ["Ai:ImageLimits:Customer"] = "10"
            }));
            builder.ConfigureTestServices(services => services.AddSingleton<ISalonAi>(provider));
            builder.ConfigureTestServices(services => services.AddSingleton<IHttpClientFactory>(new TestAiHttpClientFactory(metaHttp)));
        });
        var clientOptions = new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false };
        using var owner = configured.CreateClient(clientOptions);
        using var customer = configured.CreateClient(clientOptions);
        using var other = configured.CreateClient(clientOptions);
        const string root = "/book/glow-studio";
        try
        {
            var ownerToken = await AppFixture.TokenAsync(owner, "/Account/Login?portal=Owner");
            using var signedIn = await owner.PostAsync("/Account/Login", AppFixture.Form(("__RequestVerificationToken", ownerToken),
                ("Email", "owner@glow.test"), ("Password", app.Password), ("Portal", "Owner")));
            Assert.Equal(HttpStatusCode.Redirect, signedIn.StatusCode);
            var assistantToken = await AppFixture.TokenAsync(owner, "/Owner/BusinessAssistant");
            using var answered = await owner.PostAsync("/Owner/BusinessAssistant/Ask", AppFixture.Form(("__RequestVerificationToken", assistantToken), ("question", "Describe sales")));
            Assert.Contains("Test aggregate response", await answered.Content.ReadAsStringAsync());
            var registerToken = await AppFixture.TokenAsync(customer, root + "/login");
            using var registered = await customer.PostAsync(root + "/register", AppFixture.Form(("__RequestVerificationToken", registerToken),
                ("Name", "Preview customer"), ("Mobile", "9000044297"), ("Password", app.Password)));
            Assert.Equal(HttpStatusCode.Redirect, registered.StatusCode);
            var token = await AppFixture.TokenAsync(customer, root + "/ai");

            async Task<HttpResponseMessage> Generate(bool consent)
            {
                using var upload = new MultipartFormDataContent();
                upload.Add(new StringContent(token), "__RequestVerificationToken");
                upload.Add(new StringContent(consent.ToString()), "consent");
                upload.Add(new StringContent("Copper"), "color");
                upload.Add(new ByteArrayContent(encoded.ToArray()), "photo", "portrait.jpg");
                return await customer.PostAsync(root + "/ai/preview", upload);
            }

            using var refused = await Generate(false);
            Assert.Contains("confirm consent", await refused.Content.ReadAsStringAsync());
            Assert.Equal(0, provider.ImageCalls);
            using var generated = await Generate(true);
            var page = await generated.Content.ReadAsStringAsync();
            var match = System.Text.RegularExpressions.Regex.Match(page, $"{root}/ai/preview/([a-f0-9-]{{36}})");
            Assert.True(match.Success, "The preview URL was not rendered.");
            using var visible = await customer.GetAsync(match.Value);
            Assert.Equal(HttpStatusCode.OK, visible.StatusCode);
            Assert.True(visible.Headers.CacheControl?.NoStore);
            using var invisible = await other.GetAsync(match.Value);
            Assert.Equal(HttpStatusCode.NotFound, invisible.StatusCode);
            using var removed = await customer.PostAsync(match.Value + "/delete", AppFixture.Form(("__RequestVerificationToken", token)));
            Assert.Equal(HttpStatusCode.Redirect, removed.StatusCode);
            using var deleted = await customer.GetAsync(match.Value);
            Assert.Equal(HttpStatusCode.NotFound, deleted.StatusCode);
            Assert.Equal(1, provider.ImageCalls);

            var branch = await platform.Branches.IgnoreQueryFilters().Where(row => row.TenantId == tenant.Id && row.IsActive)
                .OrderBy(row => row.Id).Select(row => row.Id).FirstAsync();
            using var recommended = await customer.PostAsync(root + "/ai/recommend", AppFixture.Form(("__RequestVerificationToken", token),
                ("branchId", branch.ToString()), ("preferences", "A haircut"), ("consent", "true")));
            var recommendations = await recommended.Content.ReadAsStringAsync();
            Assert.Contains("Your recommendations", recommendations);
            Assert.Contains("serviceIds=", recommendations);
            Assert.DoesNotContain("serviceIds=2147483647", recommendations);

            var contact = new Customer { TenantId = tenant.Id, FullName = "AI WhatsApp workflow test", Mobile = "9000044298", PortalVerified = true, AiWhatsAppOptIn = true };
            platform.Customers.Add(contact);
            await platform.SaveChangesAsync();
            var notification = JsonSerializer.Serialize(new
            {
                @object = "whatsapp_business_account",
                entry = new[] { new { changes = new[] { new { field = "messages", value = new
                {
                    metadata = new { phone_number_id = "12345678" },
                    messages = new[] { new { id = "ai-whatsapp-confirmation-test", from = "919000044298", type = "text",
                        timestamp = new DateTimeOffset(app.Clock.UtcNow).ToUnixTimeSeconds().ToString(), text = new { body = "Cancel my appointment" } } }
                } } } } }
            });
            using var incoming = new HttpRequestMessage(HttpMethod.Post, "/webhooks/whatsapp/booking") { Content = new StringContent(notification, Encoding.UTF8, "application/json") };
            var signature = HMACSHA256.HashData(Encoding.UTF8.GetBytes("workflow-test-secret"), Encoding.UTF8.GetBytes(notification));
            incoming.Headers.Add("X-Hub-Signature-256", "sha256=" + Convert.ToHexString(signature));
            using var accepted = await other.SendAsync(incoming);
            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
            await using var jobScope = configured.Services.CreateAsyncScope();
            var assistant = jobScope.ServiceProvider.GetRequiredService<AiWhatsAppAssistant>();
            await assistant.ProcessAsync(CancellationToken.None);
            await assistant.ProcessAsync(CancellationToken.None);
            Assert.Equal(1, meta.Deliveries);
            Assert.Contains("https://salon.example/book/glow-studio/mine", meta.Body);
            Assert.False(await platform.Appointments.IgnoreQueryFilters().AnyAsync(visit => visit.CustomerId == contact.Id));
        }
        finally
        {
            subscription.Features = originalFeatures;
            await platform.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task WhatsApp_inbox_requires_verified_opt_in_and_deduplicates_retries()
    {
        await using var platform = app.Db(new FakeTenant(null));
        var tenant = await platform.Tenants.SingleAsync(row => row.Slug == "glow-studio");
        const string phone = "919000044283";
        const string phoneId = "12345678";
        const string secret = "webhook-app-secret-for-test";
        var customer = new Customer { TenantId = tenant.Id, FullName = "WhatsApp test customer", Mobile = "9000044283", PortalVerified = true };
        platform.Customers.Add(customer);
        await platform.SaveChangesAsync();

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["App:PublicUrl"] = "https://salon.example",
            ["WhatsApp:AccessToken"] = "test-only"
        }).Build();
        var assistant = new AiWhatsAppAssistant(platform, app.Clock,
            Options.Create(new SalonAiOptions { Enabled = true, WhatsAppBooking = true }), Options.Create(new AiWhatsAppOptions
            {
                AppSecret = secret, VerifyToken = "verify-test", SalonByPhoneNumberId = new() { [phoneId] = tenant.Slug }
            }), config, app.Services.GetRequiredService<IDataProtectionProvider>(), app.Services.GetRequiredService<IServiceScopeFactory>(),
            app.Services.GetRequiredService<IHttpClientFactory>(), NullLogger<AiWhatsAppAssistant>.Instance);
        var raw = Encoding.UTF8.GetBytes("signed notification");
        var signature = "sha256=" + Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), raw));
        Assert.True(assistant.VerifySignature(raw, signature));
        Assert.False(assistant.VerifySignature(Encoding.UTF8.GetBytes("changed"), signature));
        var message = new WhatsAppBookingMessage(phoneId, phone, "I'd like a haircut");
        var sent = new DateTimeOffset(app.Clock.UtcNow).ToUnixTimeSeconds();
        var inbox = platform.AiWhatsAppMessages.IgnoreQueryFilters().Where(row => row.CustomerId == customer.Id);
        await assistant.QueueAsync("inbound-test", message, sent, CancellationToken.None);
        Assert.False(await inbox.AnyAsync());
        customer.AiWhatsAppOptIn = true;
        await platform.SaveChangesAsync();
        await assistant.QueueAsync("too-old", message, sent - 86400, CancellationToken.None);
        await assistant.QueueAsync("inbound-test", message, sent, CancellationToken.None);
        await assistant.QueueAsync("inbound-test", message, sent, CancellationToken.None);
        var record = await inbox.SingleAsync();
        Assert.Equal(tenant.Id, record.TenantId);
        Assert.DoesNotContain(message.Text, record.ProtectedPayload!);
        await inbox.ExecuteUpdateAsync(update => update.SetProperty(row => row.ProtectedPayload, (string?)null));
    }

    private sealed class CountingProvider : ISalonAi
    {
        public int Calls;
        public bool TextAvailable => true;
        public bool ImageAvailable => false;
        public Task<string> TextAsync(string instructions, string input, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            return Task.FromResult("test response");
        }

        public Task<byte[]> EditImageAsync(string prompt, byte[] photo, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class WorkflowProvider(byte[] image) : ISalonAi
    {
        public bool TextAvailable => true;
        public bool ImageAvailable => true;
        public int ImageCalls;
        public Task<string> TextAsync(string instructions, string input, CancellationToken ct)
        {
            if (instructions.StartsWith("Classify", StringComparison.Ordinal)) return Task.FromResult("""{"action":"manage"}""");
            if (!instructions.StartsWith("Pick up", StringComparison.Ordinal)) return Task.FromResult("Test aggregate response");
            using var catalog = JsonDocument.Parse(input);
            var service = catalog.RootElement.GetProperty("Services")[0].GetProperty("Id").GetInt32();
            return Task.FromResult(JsonSerializer.Serialize(new { styleIds = Array.Empty<int>(), serviceIds = new[] { service, int.MaxValue } }));
        }
        public Task<byte[]> EditImageAsync(string prompt, byte[] photo, CancellationToken ct)
        {
            Interlocked.Increment(ref ImageCalls);
            return Task.FromResult(image);
        }
    }

    private sealed class TestAiHttpClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }

    private sealed class TestMetaHttpHandler : HttpMessageHandler
    {
        public int Deliveries { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal("graph.facebook.com", request.RequestUri!.Host);
            Assert.EndsWith("/12345678/messages", request.RequestUri.AbsolutePath);
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            Assert.Equal("919000044298", json.RootElement.GetProperty("to").GetString());
            Body = json.RootElement.GetProperty("text").GetProperty("body").GetString();
            Deliveries++;
            return new(HttpStatusCode.OK);
        }
    }

    private sealed class TestAiHttpHandler : HttpMessageHandler
    {
        public bool Fail { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal("api.openai.com", request.RequestUri!.Host);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal("test-only", request.Headers.Authorization?.Parameter);
            if (Fail) return new(HttpStatusCode.ServiceUnavailable);
            var payload = await request.Content!.ReadAsStringAsync(ct);
            if (request.RequestUri.AbsolutePath == "/v1/responses")
            {
                using var requestBody = JsonDocument.Parse(payload);
                Assert.False(requestBody.RootElement.GetProperty("store").GetBoolean());
                Assert.Equal("configured-text-model", requestBody.RootElement.GetProperty("model").GetString());
                return Reply("""{"status":"completed","output":[{"role":"assistant","content":[{"type":"output_text","text":"provider test result"}]}]}""");
            }
            Assert.Equal("/v1/images/edits", request.RequestUri.AbsolutePath);
            Assert.Contains("name=\"image[]\"", payload);
            Assert.Contains("configured-image-model", payload);
            return Reply("""{"data":[{"b64_json":"AQID"}]}""");
        }

        private static HttpResponseMessage Reply(string json) => new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
    }
}
