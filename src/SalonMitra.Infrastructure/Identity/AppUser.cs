using Microsoft.AspNetCore.Identity;

namespace SalonMitra.Infrastructure.Identity;

public class AppUser : IdentityUser
{
    public int? TenantId { get; set; }
    public int? BranchId { get; set; }
    public string FullName { get; set; } = "";
    public bool IsActive { get; set; } = true;
    /// <summary>Notification kinds this person has switched off, comma separated.</summary>
    public string? MutedKinds { get; set; }
}

public static class Roles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string Owner = "Owner";
    public const string Employee = "Employee";
    public static readonly string[] All = [SuperAdmin, Owner, Employee];
}

/// <summary>Staff permissions, stored as user claims. Owners hold all of them implicitly.</summary>
public static class Permissions
{
    public const string ClaimType = "perm";
    public const string Appointments = "appointments";
    public const string Billing = "billing";
    public const string Customers = "customers";
    public const string Services = "services";
    public const string Inventory = "inventory";
    public const string Attendance = "attendance";
    public const string Reports = "reports";
    public const string Accounts = "accounts";
    public static readonly string[] All = [Appointments, Billing, Customers, Services, Inventory, Attendance, Reports, Accounts];

    /// <summary>Starting points for new staff; a salon can also save its own roles.</summary>
    public static readonly (string Name, string[] Permissions)[] Roles =
    [
        ("Branch Manager", All), ("Receptionist", [Appointments, Customers, Billing]), ("Cashier", [Billing, Customers]),
        ("Hair Stylist", [Appointments]), ("Beautician", [Appointments]), ("Accountant", [Reports, Accounts]), ("Inventory Manager", [Inventory])
    ];
}

public static class ClaimNames
{
    public const string TenantId = "tenant_id";
    public const string BranchId = "branch_id";
}
