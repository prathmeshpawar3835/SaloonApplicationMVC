using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

public class ConsentService(AppDbContext db, SalonClock clock, FileService files)
{
    public const int ValidDays = 14;

    public static string[] QuestionList(string questions) => questions.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public async Task<ConsentTemplate> SaveTemplateAsync(int id, string title, string body, string? questions, bool active)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 120) throw new BusinessException("Give the form a title of up to 120 characters.");
        if (string.IsNullOrWhiteSpace(body) || body.Length > 4000) throw new BusinessException("Write the text customers must read, up to 4000 characters.");
        var list = QuestionList((questions ?? "").Replace("\r", ""));
        if (list.Length > 15 || list.Any(q => q.Length > 200)) throw new BusinessException("Use up to 15 questions of up to 200 characters, one per line.");
        var template = id == 0 ? new ConsentTemplate() : await db.ConsentTemplates.SingleOrDefaultAsync(t => t.Id == id) ?? throw new BusinessException("Form not found.");
        (template.Title, template.Body, template.Questions, template.IsActive) = (title.Trim(), body.Trim(), string.Join("\n", list), active);
        if (id == 0) db.ConsentTemplates.Add(template);
        db.Audit("Consent form saved", template.Title);
        await db.SaveChangesAsync();
        return template;
    }

    public async Task<ConsentRecord> RequestAsync(int customerId, int templateId)
    {
        if (!await db.Customers.AnyAsync(c => c.Id == customerId)) throw new BusinessException("Customer not found.");
        var template = await db.ConsentTemplates.AsNoTracking().SingleOrDefaultAsync(t => t.Id == templateId && t.IsActive) ?? throw new BusinessException("Choose a form that is switched on.");
        var record = new ConsentRecord
        {
            CustomerId = customerId, TemplateId = template.Id, Title = template.Title, Body = template.Body, Questions = template.Questions,
            Token = Guid.NewGuid(), ExpiresUtc = clock.UtcNow.AddDays(ValidDays), Status = ConsentStatus.Pending
        };
        db.ConsentRecords.Add(record);
        db.Audit("Consent requested", $"{template.Title} for customer {customerId}");
        await db.SaveChangesAsync();
        return record;
    }

    /// <summary>The customer's signature: every question answered, the name typed and the box ticked. Stores when and from where.</summary>
    public async Task SignAsync(Guid token, IReadOnlyList<bool> answers, string? signedName, bool agreed, string? from, bool decline = false)
    {
        var record = await db.ConsentRecords.SingleOrDefaultAsync(r => r.Token == token) ?? throw new BusinessException("This form link is not valid.");
        if (record.Status != ConsentStatus.Pending) throw new BusinessException(record.Status == ConsentStatus.Signed ? "This form is already signed." : "This form can no longer be signed.");
        if (record.ExpiresUtc < clock.UtcNow) throw new BusinessException("This form link has expired. Ask the salon for a new one.");
        if (decline)
        {
            record.Status = ConsentStatus.Declined;
            record.SignedUtc = clock.UtcNow;
            record.SignedFrom = Cut(from, 60);
            await db.SaveChangesAsync();
            return;
        }
        var questions = QuestionList(record.Questions);
        if (answers.Count != questions.Length) throw new BusinessException("Answer every question.");
        if (!agreed) throw new BusinessException("Tick the box to say you have read and agree.");
        if (string.IsNullOrWhiteSpace(signedName) || signedName.Trim().Length < 2) throw new BusinessException("Type your full name to sign.");
        record.Answers = string.Join(",", answers.Select(a => a ? "Y" : "N"));
        record.SignedName = Cut(signedName, 100);
        record.SignedUtc = clock.UtcNow;
        record.SignedFrom = Cut(from, 60);
        record.Status = ConsentStatus.Signed;
        db.Audit("Consent signed", $"{record.Title} by {record.SignedName}");
        await db.SaveChangesAsync();
    }

    public async Task VoidAsync(int id)
    {
        var record = await db.ConsentRecords.SingleOrDefaultAsync(r => r.Id == id) ?? throw new BusinessException("Form not found.");
        if (record.Status != ConsentStatus.Pending) throw new BusinessException("Only a form that is still waiting can be cancelled.");
        record.Status = ConsentStatus.Voided;
        await db.SaveChangesAsync();
    }

    public async Task<ConsentPhoto> AddPhotoAsync(int recordId, string name, Stream content, string? caption, int? storageLimitMb)
    {
        var record = await db.ConsentRecords.Include(r => r.Photos).SingleOrDefaultAsync(r => r.Id == recordId) ?? throw new BusinessException("Form not found.");
        if (record.Photos.Count >= 10) throw new BusinessException("A form can hold up to 10 photos.");
        var tenantId = db.CurrentTenantId ?? throw new UnauthorizedAccessException();
        var file = await files.SaveAsync(tenantId, FileKinds.Consent, recordId, name, content, storageLimitMb);
        var photo = new ConsentPhoto { ConsentRecordId = recordId, FileId = file.Id, Caption = Cut(caption, 120) };
        db.ConsentPhotos.Add(photo);
        db.Audit("Consent photo added", $"Form {recordId}");
        await db.SaveChangesAsync();
        return photo;
    }

    private static string? Cut(string? text, int length) => string.IsNullOrWhiteSpace(text) ? null : text.Trim().Length <= length ? text.Trim() : text.Trim()[..length];
}
