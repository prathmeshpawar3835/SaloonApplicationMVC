using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using SalonMitra.Infrastructure.Integrations;

namespace SalonMitra.IntegrationTests;

public class PaymentCaptureTests
{
    [Fact]
    public async Task Fetch_checks_both_identifiers_minor_units_and_capture_state_and_fails_closed()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Razorpay:KeyId"] = "rzp_test_" + Guid.NewGuid().ToString("N"),
            ["Razorpay:KeySecret"] = Guid.NewGuid().ToString("N")
        }).Build();
        using var handler = new ProviderResponse();
        var gateway = new Razorpay(config, handler);
        Task<bool> Confirm() => gateway.ConfirmCaptureAsync("order_a", "pay_a", 123.45m, CancellationToken.None);
        var captured = new { id = "pay_a", order_id = "order_a", amount = 12345, currency = "INR", captured = true, status = "captured" };
        handler.Body = captured;
        Assert.True(await Confirm());
        foreach (var wrong in new[] { captured with { order_id = "order_b" }, captured with { id = "pay_other" },
            captured with { amount = 12344 }, captured with { currency = "USD" }, captured with { captured = false } })
        {
            handler.Body = wrong;
            Assert.False(await Confirm());
        }
        handler.Body = null;
        Assert.False(await Confirm());
    }

    private sealed class ProviderResponse : HttpMessageHandler, IHttpClientFactory
    {
        public object? Body { get; set; }
        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("https://api.razorpay.com/v1/payments/pay_a", request.RequestUri?.AbsoluteUri);
            Assert.Equal("Basic", request.Headers.Authorization?.Scheme);
            return Task.FromResult(Body is null ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(Body) });
        }
    }
}
