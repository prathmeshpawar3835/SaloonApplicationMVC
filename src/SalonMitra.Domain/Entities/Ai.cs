using SalonMitra.Domain.Interfaces;
namespace SalonMitra.Domain.Entities;

/// <summary>A chat of one signed-in person with the assistant. Only that person (UserId) can read or delete it.</summary>
public class AiConversation : BaseEntity
{
    public int? TenantId { get; set; }
    public string UserId { get; set; } = "";
    public string Role { get; set; } = "";
    public string Title { get; set; } = "";
    public List<AiMessage> Messages { get; set; } = [];
}

public class AiMessage : BaseEntity
{
    public int ConversationId { get; set; }
    public AiConversation? Conversation { get; set; }
    /// <summary>user or assistant.</summary>
    public string Author { get; set; } = "user";
    public string Content { get; set; } = "";
    /// <summary>For assistant messages: "ai" when a language model wrote it, "auto" for a rule-based answer from the app's own data.</summary>
    public string Source { get; set; } = "auto";
    public int? Feedback { get; set; }
}

/// <summary>A branch a staff member may work in. The person works in one at a time (their current branch) and can switch among these.</summary>
public class StaffBranch : BaseEntity, ITenantOwned
{
    public int TenantId { get; set; }
    public string UserId { get; set; } = "";
    public int BranchId { get; set; }
}
