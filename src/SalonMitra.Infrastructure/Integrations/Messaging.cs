using System.Net.Http.Json;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MimeKit;
using SalonMitra.Domain.Enums;

namespace SalonMitra.Infrastructure.Integrations;

/// <param name="NotConfigured">No provider account is set up; nothing was sent.</param>
public record SendResult(bool Sent, bool NotConfigured, string? Error);

public interface IMessageSender
{
    bool IsConfigured(MessageChannel channel);
    Task<SendResult> SendAsync(MessageChannel channel, string to, string? subject, string body, CancellationToken ct = default);
}

/// <summary>
/// Email by SMTP, WhatsApp by the Meta Cloud API (approved template with one text variable) and SMS by a
/// JSON HTTP gateway. Accounts come from the Messaging configuration section.
/// </summary>
public class MessageSender(IConfiguration config, IHttpClientFactory http, Microsoft.Extensions.Logging.ILogger<MessageSender> log) : IMessageSender
{
    /// <summary>Test deliveries log the channel only. Message bodies can contain codes and reset links.</summary>
    private bool Dummy => TestModes.Allowed && string.Equals(config["Messaging:Mode"], "Dummy", StringComparison.OrdinalIgnoreCase);

    private string? Get(string key) => config[$"Messaging:{key}"];

    public bool IsConfigured(MessageChannel channel) => Dummy || channel switch
    {
        MessageChannel.Email => !string.IsNullOrEmpty(Get("Email:Host")) && !string.IsNullOrEmpty(Get("Email:From")),
        MessageChannel.WhatsApp => !string.IsNullOrEmpty(Get("WhatsApp:PhoneNumberId")) && !string.IsNullOrEmpty(Get("WhatsApp:AccessToken")) && !string.IsNullOrEmpty(Get("WhatsApp:Template")),
        _ => !string.IsNullOrEmpty(Get("Sms:Url")) && !string.IsNullOrEmpty(Get("Sms:ApiKey"))
    };

    public async Task<SendResult> SendAsync(MessageChannel channel, string to, string? subject, string body, CancellationToken ct = default)
    {
        if (Dummy)
        {
            log.LogInformation("Test delivery suppressed for {Channel}", channel);
            return new(true, false, "Test mode: delivery suppressed.");
        }
        if (!IsConfigured(channel)) return new(false, true, $"{channel} is not set up.");
        try
        {
            if (channel == MessageChannel.Email)
            {
                var mail = new MimeMessage { Subject = subject ?? "SalonMitra", Body = new TextPart("plain") { Text = body } };
                var host = Get("Email:Host");
                var from = Get("Email:From");
                if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(from))
                    return new(false, true, "Email is not set up.");
                mail.From.Add(MailboxAddress.Parse(from));
                mail.To.Add(MailboxAddress.Parse(to));
                using var smtp = new SmtpClient();
                await smtp.ConnectAsync(host, int.TryParse(Get("Email:Port"), out var port) ? port : 587, MailKit.Security.SecureSocketOptions.StartTlsWhenAvailable, ct);
                if (Get("Email:User") is { Length: > 0 } user) await smtp.AuthenticateAsync(user, Get("Email:Password") ?? "", ct);
                await smtp.SendAsync(new MailKit.SendRequest(mail), ct);
                await smtp.DisconnectAsync(true, ct);
                return new(true, false, null);
            }

            var digits = new string(to.Where(char.IsDigit).ToArray());
            if (digits.Length == 10) digits = "91" + digits;
            using var request = channel == MessageChannel.WhatsApp
                ? new HttpRequestMessage(HttpMethod.Post, $"https://graph.facebook.com/{Get("WhatsApp:ApiVersion") ?? "v23.0"}/{Get("WhatsApp:PhoneNumberId")}/messages")
                {
                    Content = JsonContent.Create(new
                    {
                        messaging_product = "whatsapp", to = digits, type = "template",
                        template = new
                        {
                            name = Get("WhatsApp:Template"), language = new { code = Get("WhatsApp:Language") ?? "en" },
                            // Template variables may not contain new lines.
                            components = new[] { new { type = "body", parameters = new[] { new { type = "text", text = body.ReplaceLineEndings(" ") } } } }
                        }
                    })
                }
                : new HttpRequestMessage(HttpMethod.Post, Get("Sms:Url")) { Content = JsonContent.Create(new { to = digits, message = body }) };
            request.Headers.Authorization = new("Bearer", channel == MessageChannel.WhatsApp ? Get("WhatsApp:AccessToken") : Get("Sms:ApiKey"));
            using var response = await http.CreateClient("messaging").SendAsync(request, ct);
            return response.IsSuccessStatusCode ? new(true, false, null) : new(false, false, $"Provider returned {(int)response.StatusCode}.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            return new(false, false, ex.GetType().Name);
        }
    }
}
