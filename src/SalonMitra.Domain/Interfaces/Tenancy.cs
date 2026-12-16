namespace SalonMitra.Domain.Interfaces;

/// <summary>Who is making the request. Always derived from the signed-in user, never from client input.</summary>
public interface ITenantContext
{
    int? TenantId { get; }
    /// <summary>Set for users restricted to one branch; null means every branch of the tenant.</summary>
    int? BranchId { get; }
    string? UserName { get; }
}

public interface ITenantOwned { int TenantId { get; set; } }
public interface IBranchOwned : ITenantOwned { int BranchId { get; set; } }

/// <summary>A master record that is hidden, not removed, so old bills and history keep their meaning.</summary>
public interface ISoftDelete
{
    bool IsDeleted { get; set; }
}
