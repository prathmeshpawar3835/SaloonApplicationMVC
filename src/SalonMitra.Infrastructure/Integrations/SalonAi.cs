using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace SalonMitra.Infrastructure.Integrations;

public sealed class SalonAiOptions
{
    public bool Enabled { get; init; }
    public bool BusinessAssistant { get; init; }
    public bool CustomerRecommendations { get; init; }
    public bool ImagePreviews { get; init; }
    public bool WhatsAppBooking { get; init; }
    public string? ApiKey { get; init; }
    public string? TextModel { get; init; }
    public string? ImageModel { get; init; }
    public AiDailyLimits TextLimits { get; init; } = new();
    public AiDailyLimits ImageLimits { get; init; } = new();
}

public sealed class AiDailyLimits
{
    public int Platform { get; init; }
    public int Salon { get; init; }
    public int Customer { get; init; }
}

public interface ISalonAi
{
    bool TextAvailable { get; }
    bool ImageAvailable { get; }
    Task<string> TextAsync(string instructions, string input, CancellationToken ct);
    Task<byte[]> EditImageAsync(string prompt, byte[] photo, CancellationToken ct);
}

public sealed class SalonAiUnavailableException : Exception;

public sealed class OpenAiSalonAi(IHttpClientFactory clients, IOptions<SalonAiOptions> options, ILogger<OpenAiSalonAi> logger) : ISalonAi
{
    private SalonAiOptions Settings => options.Value;
    private string? ApiKey => Settings.ApiKey ?? Environment.GetEnvironmentVariable("OPENAI_API_KEY");
    public bool TextAvailable => !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(Settings.TextModel);
    public bool ImageAvailable => !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(Settings.ImageModel);

    public async Task<string> TextAsync(string instructions, string input, CancellationToken ct)
    {
        if (!TextAvailable) throw new SalonAiUnavailableException();
        using var content = JsonContent.Create(new
        {
            model = Settings.TextModel, instructions, input, max_output_tokens = 600, store = false
        });
        using var json = await SendAsync("responses", content, ct);
        if (json.RootElement.ValueKind != JsonValueKind.Object
            || !json.RootElement.TryGetProperty("status", out var status) || status.ValueKind != JsonValueKind.String || status.GetString() != "completed"
            || !json.RootElement.TryGetProperty("output", out var output) || output.ValueKind != JsonValueKind.Array)
            throw new SalonAiUnavailableException();
        var answer = string.Join("\n", output.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.Object && item.TryGetProperty("role", out var role) && role.ValueKind == JsonValueKind.String
                && role.GetString() == "assistant" && item.TryGetProperty("content", out var blocks) && blocks.ValueKind == JsonValueKind.Array)
            .SelectMany(item => item.GetProperty("content").EnumerateArray())
            .Where(item => item.ValueKind == JsonValueKind.Object && item.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String
                && type.GetString() == "output_text" && item.TryGetProperty("text", out var message) && message.ValueKind == JsonValueKind.String)
            .Select(item => item.GetProperty("text").GetString()));
        if (string.IsNullOrWhiteSpace(answer)) throw new SalonAiUnavailableException();
        return answer;
    }

    public async Task<byte[]> EditImageAsync(string prompt, byte[] photo, CancellationToken ct)
    {
        if (!ImageAvailable) throw new SalonAiUnavailableException();
        using var content = new MultipartFormDataContent();
        var input = new ByteArrayContent(photo);
        input.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        content.Add(input, "image[]", "preview.jpg");
        content.Add(new StringContent(Settings.ImageModel!), "model");
        content.Add(new StringContent(prompt), "prompt");
        content.Add(new StringContent("1024x1024"), "size");
        content.Add(new StringContent("low"), "quality");
        content.Add(new StringContent("jpeg"), "output_format");
        using var json = await SendAsync("images/edits", content, ct);
        if (json.RootElement.ValueKind != JsonValueKind.Object
            || !json.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array || data.GetArrayLength() != 1
            || data[0].ValueKind != JsonValueKind.Object || !data[0].TryGetProperty("b64_json", out var base64)
            || base64.ValueKind != JsonValueKind.String || !base64.TryGetBytesFromBase64(out var image))
            throw new SalonAiUnavailableException();
        return image;
    }

    private async Task<JsonDocument> SendAsync(string endpoint, HttpContent content, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ApiKey);
        try
        {
            using var response = await clients.CreateClient("salon-ai").SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Salon AI provider returned HTTP {StatusCode} for {Operation}", (int)response.StatusCode, endpoint);
                throw new SalonAiUnavailableException();
            }
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            return await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        }
        catch (Exception error) when (error is HttpRequestException or JsonException || error is OperationCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning("Salon AI provider request failed for {Operation}: {FailureType}", endpoint, error.GetType().Name);
            throw new SalonAiUnavailableException();
        }
    }
}
