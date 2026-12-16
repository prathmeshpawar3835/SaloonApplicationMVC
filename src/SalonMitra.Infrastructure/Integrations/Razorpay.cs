using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace SalonMitra.Infrastructure.Integrations;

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
        var body = await SendAsync("orders", new { amount = (long)Math.Round(amount * 100m), currency = "INR", receipt }, ct);
        return body?.GetProperty("id").GetString();
    }

    public async Task<bool> RefundAsync(string paymentId, decimal amount, CancellationToken ct = default) =>
        IsDummy || await SendAsync($"payments/{Uri.EscapeDataString(paymentId)}/refund", new { amount = (long)Math.Round(amount * 100m) }, ct) is not null;

    public async Task<bool> ConfirmCaptureAsync(string orderId, string paymentId, decimal expectedAmount, CancellationToken ct)
    {
        if (IsDummy || !ValidPaymentId(paymentId)) return false;
        var payment = await SendAsync($"payments/{paymentId}", null, ct);
        return payment is JsonElement entity && IsCaptured(entity, orderId, paymentId, expectedAmount);
    }

    private static bool ValidPaymentId(string id) => id is { Length: > 4 and <= 100 }
        && id.StartsWith("pay_", StringComparison.Ordinal) && id.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    public static string? Text(JsonElement obj, string field) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;

    public static bool IsCaptured(JsonElement entity, string orderId, string paymentId, decimal expectedAmount) =>
        expectedAmount > 0 && ValidPaymentId(paymentId) && Text(entity, "id") == paymentId && Text(entity, "order_id") == orderId &&
        Text(entity, "status") == "captured" && Text(entity, "currency") == "INR" &&
        entity.TryGetProperty("captured", out var captured) && captured.ValueKind == JsonValueKind.True &&
        entity.TryGetProperty("amount", out var amount) && amount.ValueKind == JsonValueKind.Number &&
        amount.TryGetInt64(out var paise) && paise == expectedAmount * 100m;

    private async Task<JsonElement?> SendAsync(string path, object? payload, CancellationToken ct)
    {
        if (!IsConfigured) return null;
        using var request = new HttpRequestMessage(payload is null ? HttpMethod.Get : HttpMethod.Post, "https://api.razorpay.com/v1/" + path);
        if (payload is not null) request.Content = JsonContent.Create(payload);
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.ASCII.GetBytes($"{KeyId}:{Secret}")));
        try
        {
            using var response = await http.CreateClient("razorpay").SendAsync(request, ct);
            return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<JsonElement>(ct) : null;
        }
        catch (HttpRequestException) { return null; }
        catch (JsonException) { return null; }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested) { return null; }
    }

    /// <summary>Authenticates identifiers. Capture and amount must also be verified.</summary>
    public bool VerifyPayment(string orderId, string paymentId, string signature) => Matches(Secret, $"{orderId}|{paymentId}", signature);

    public bool VerifyWebhook(string rawBody, string signature) => Matches(WebhookSecret, rawBody, signature);
    public bool VerifyWebhook(ReadOnlySpan<byte> rawBody, string signature) => Matches(WebhookSecret, rawBody, signature);

    private static bool Matches(string? secret, string message, string? signature)
        => Matches(secret, Encoding.UTF8.GetBytes(message), signature);

    private static bool Matches(string? secret, ReadOnlySpan<byte> message, string? signature)
    {
        if (string.IsNullOrEmpty(secret) || signature?.Length != 64) return false;
        var expected = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), message)).ToLowerInvariant();
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(signature));
    }
}
