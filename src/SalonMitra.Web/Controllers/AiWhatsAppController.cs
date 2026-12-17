using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Controllers;

[AllowAnonymous, IgnoreAntiforgeryToken, Route("webhooks/whatsapp/booking")]
public class AiWhatsAppController(AiWhatsAppAssistant assistant) : ControllerBase
{
    [HttpGet]
    public IActionResult Verify([FromQuery(Name = "hub.mode")] string? mode, [FromQuery(Name = "hub.verify_token")] string? token,
        [FromQuery(Name = "hub.challenge")] string? challenge) => assistant.Configured && mode == "subscribe" && assistant.VerifyToken(token)
        && challenge is { Length: > 0 and <= 100 } ? Content(challenge, "text/plain") : NotFound();

    [HttpPost, RequestSizeLimit(256 * 1024)]
    public async Task<IActionResult> Receive(CancellationToken ct)
    {
        if (!assistant.Configured) return NotFound();
        using var body = new MemoryStream();
        await Request.Body.CopyToAsync(body, ct);
        var bytes = body.ToArray();
        if (!assistant.VerifySignature(bytes, Request.Headers["X-Hub-Signature-256"].ToString())) return Unauthorized();
        Notification? notification;
        try { notification = JsonSerializer.Deserialize<Notification>(bytes, JsonSerializerOptions.Web); }
        catch (JsonException) { return BadRequest(); }
        if (notification?.Object != "whatsapp_business_account") return Ok();
        foreach (var entry in notification.Entry ?? [])
        foreach (var change in entry.Changes ?? [])
        {
            if (change.Field != "messages" || change.Value?.Metadata?.PhoneNumberId is not string phoneId) continue;
            foreach (var message in change.Value.Messages ?? [])
            {
                if (message is { Type: "text", Id: string id, From: string sender, Text.Body: string text }
                    && long.TryParse(message.Timestamp, out var sent))
                    await assistant.QueueAsync(id, new(phoneId, sender, text), sent, ct);
            }
        }
        return Ok();
    }

    private record Notification(string? Object, Entry[]? Entry);
    private record Entry(Change[]? Changes);
    private record Change(string? Field, Value? Value);
    private record Value(Metadata? Metadata, Message[]? Messages);
    private record Metadata([property: JsonPropertyName("phone_number_id")] string? PhoneNumberId);
    private record Message(string? Id, string? From, string? Type, Text? Text, string? Timestamp);
    private record Text(string? Body);
}
