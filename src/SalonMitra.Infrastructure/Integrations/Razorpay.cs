using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace SalonMitra.Infrastructure.Integrations;

public record RazorpayPayment(string Id, string? OrderId, long Amount, string Currency, string Status)
{
    public bool MatchesCapture(string paymentId, string orderId, decimal amount) =>
        Id == paymentId && OrderId == orderId && Amount == (long)Math.Round(amount * 100m)
        && Currency == "INR" && Status == "captured";

    public static RazorpayPayment? FromJson(JsonElement entity)
    {
        if (entity.ValueKind != JsonValueKind.Object || !entity.TryGetProperty("amount", out var amount)
            || amount.ValueKind != JsonValueKind.Number || !amount.TryGetInt64(out var minorUnits)) return null;
        string? Field(string name) => entity.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;
        return Field("id") is { Length: > 0 } id && Field("currency") is { } currency && Field("status") is { } status
            ? new RazorpayPayment(id, Field("order_id"), minorUnits, currency, status) : null;
    }
}

/// <summary>
/// Razorpay over its REST API. Keys come from configuration (the Razorpay section, which the platform settings screen
/// can fill). Card details never reach this server: the customer types them into Razorpay's own window.
/// </summary>
public class Razorpay(IConfiguration config, IHttpClientFactory http)
{
    public const string DummySecret = "dummy-gateway-secret";

    /// <summary>A pretend gateway: orders and payments are made up locally, no money or network is involved.</summary>
    public bool IsDummy => TestModes.Allowed && string.Equals(config["Razorpay:Mode"], "Dummy", StringComparison.OrdinalIgnoreCase);
    public string? KeyId => IsDummy ? "rzp_test_dummy" : config["Razorpay:KeyId"];
    private string? Secret => IsDummy ? DummySecret : config["Razorpay:KeySecret"];
    private string? WebhookSecret => config["Razorpay:WebhookSecret"];

    public bool IsConfigured => IsDummy || !string.IsNullOrEmpty(KeyId) && !string.IsNullOrEmpty(Secret);
    public bool IsTestMode => KeyId?.StartsWith("rzp_test_", StringComparison.Ordinal) == true;

    public async Task<string?> CreateOrderAsync(decimal amount, string receipt, CancellationToken ct = default)
    {
        if (IsDummy) return "order_dummy_" + Guid.NewGuid().ToString("N");
        var body = await SendAsync(HttpMethod.Post, "orders", new { amount = (long)Math.Round(amount * 100m), currency = "INR", receipt }, ct);
        return body?.GetProperty("id").GetString();
    }

    public async Task<bool> RefundAsync(string paymentId, decimal amount, CancellationToken ct = default) =>
        IsDummy || await SendAsync(HttpMethod.Post, $"payments/{Uri.EscapeDataString(paymentId)}/refund", new { amount = (long)Math.Round(amount * 100m) }, ct) is not null;

    public async Task<RazorpayPayment?> FetchPaymentAsync(string paymentId, CancellationToken ct = default)
    {
        if (IsDummy) return null;
        var body = await SendAsync(HttpMethod.Get, $"payments/{Uri.EscapeDataString(paymentId)}", null, ct);
        return body is JsonElement entity ? RazorpayPayment.FromJson(entity) : null;
    }

    private async Task<JsonElement?> SendAsync(HttpMethod method, string path, object? payload, CancellationToken ct)
    {
        if (!IsConfigured) return null;
        using var request = new HttpRequestMessage(method, "https://api.razorpay.com/v1/" + path);
        if (payload is not null) request.Content = JsonContent.Create(payload);
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.ASCII.GetBytes($"{KeyId}:{Secret}")));
        try
        {
            using var response = await http.CreateClient("razorpay").SendAsync(request, ct);
            return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<JsonElement>(ct) : null;
        }
        catch (HttpRequestException) { return null; }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested) { return null; }
        catch (JsonException) { return null; }
    }

    /// <summary>Verifies the browser callback before checking the provider's payment record.</summary>
    public bool VerifyPayment(string orderId, string paymentId, string signature) => Matches(Secret, $"{orderId}|{paymentId}", signature);

    public bool VerifyWebhook(string rawBody, string signature) => Matches(WebhookSecret, rawBody, signature);

    private static bool Matches(string? secret, string message, string? signature)
    {
        if (string.IsNullOrEmpty(secret) || string.IsNullOrEmpty(signature)) return false;
        var expected = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(message))).ToLowerInvariant();
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(signature));
    }
}
