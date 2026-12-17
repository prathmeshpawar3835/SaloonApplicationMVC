using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace SalonMitra.Infrastructure.Services.Ai;

public record AiChatMessage(string Role, string Content);

/// <summary>Settings from configuration (appsettings, environment variables or user secrets). Nothing here is stored in source.</summary>
public class AiOptions
{
    public bool Enabled { get; set; } = true;
    /// <summary>none, ollama or openai-compatible (Groq, Gemini's compatible endpoint, OpenRouter, a hosted gateway...).</summary>
    public string Provider { get; set; } = "none";
    public string Endpoint { get; set; } = "";
    public string Model { get; set; } = "";
    public string? ApiKey { get; set; }
    public int TimeoutSeconds { get; set; } = 25;
    public int MaxTokens { get; set; } = 450;
    public int HistoryMessages { get; set; } = 8;
    public int DailyLimitPerUser { get; set; } = 40;
    public int DailyLimitPerTenant { get; set; } = 300;
    public int MaxConcurrent { get; set; } = 4;

    public static AiOptions From(IConfiguration c) => c.GetSection("Ai").Get<AiOptions>() ?? new AiOptions();
}

/// <summary>A language model the assistant can ask for wording. It never gets database access; it only sees facts the backend chose.</summary>
public interface IAiProvider
{
    string Name { get; }
    bool IsConfigured { get; }
    Task<string> CompleteAsync(IReadOnlyList<AiChatMessage> messages, CancellationToken ct);
}

/// <summary>Talks to any server that speaks the OpenAI chat format: Ollama (/v1), Groq, Gemini's compatible endpoint and others.</summary>
public class OpenAiCompatibleProvider(IHttpClientFactory http, AiOptions options) : IAiProvider
{
    private static readonly SemaphoreSlim Gate = new(4);
    public string Name => options.Provider;
    public bool IsConfigured => options.Enabled && options.Provider is "ollama" or "openai-compatible" && options.Endpoint.StartsWith("http") && options.Model.Length > 0;

    public async Task<string> CompleteAsync(IReadOnlyList<AiChatMessage> messages, CancellationToken ct)
    {
        if (!IsConfigured) throw new InvalidOperationException("No AI provider is configured.");
        if (!await Gate.WaitAsync(TimeSpan.FromSeconds(3), ct)) throw new TimeoutException("The assistant is busy.");
        try
        {
            Exception? last = null;
            for (var attempt = 0; attempt < 2; attempt++)
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
                try
                {
                    var client = http.CreateClient("ai");
                    using var request = new HttpRequestMessage(HttpMethod.Post, options.Endpoint.TrimEnd('/') + "/chat/completions")
                    {
                        Content = JsonContent.Create(new { model = options.Model, messages = messages.Select(m => new { role = m.Role, content = m.Content }), max_tokens = options.MaxTokens, temperature = 0.3, stream = false })
                    };
                    if (!string.IsNullOrEmpty(options.ApiKey)) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
                    using var response = await client.SendAsync(request, timeout.Token);
                    if ((int)response.StatusCode is 429 or >= 500) { last = new HttpRequestException($"Provider returned {(int)response.StatusCode}"); await Task.Delay(400, ct); continue; }
                    response.EnsureSuccessStatusCode();
                    using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
                    var text = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
                    return string.IsNullOrWhiteSpace(text) ? throw new InvalidOperationException("Empty answer.") : text.Trim();
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested) { last = new TimeoutException("The AI provider took too long."); }
            }
            throw last ?? new InvalidOperationException("The AI provider failed.");
        }
        finally { Gate.Release(); }
    }
}
