namespace SalonMitra.Domain.Entities;

/// <summary>An uploaded file. TenantId null belongs to the platform. Public files are shown to anyone (logos, gallery).</summary>
public class StoredFile : BaseEntity
{
    public int? TenantId { get; set; }
    public string Kind { get; set; } = "";
    public int? OwnerId { get; set; }
    public string Name { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long Size { get; set; }
    public string StorageName { get; set; } = "";
    public bool IsPublic { get; set; }
}

/// <summary>One database backup attempt.</summary>
public class BackupRun
{
    public long Id { get; set; }
    public DateTime StartedUtc { get; set; }
    public string Trigger { get; set; } = "";
    public string Path { get; set; } = "";
    public long? SizeBytes { get; set; }
    public bool Succeeded { get; set; }
    public string? Error { get; set; }
}

public class LoginEvent
{
    public long Id { get; set; }
    public string? UserId { get; set; }
    public int? TenantId { get; set; }
    public string Email { get; set; } = "";
    public string Outcome { get; set; } = "";
    public string? IpAddress { get; set; }
    public string? Device { get; set; }
    public DateTime CreatedDate { get; set; }
}
