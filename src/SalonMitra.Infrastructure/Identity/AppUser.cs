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
    /// <summary>Action permissions: give a manual discount on a bill, and refund an invoice.</summary>
    public const string Discount = "discount";
    public const string Refund = "refund";
    public const string Export = "export";
    public const string Salary = "salary";
    public static readonly string[] All = [Appointments, Billing, Customers, Services, Inventory, Attendance, Reports, Accounts, Discount, Refund, Export, Salary];

    /// <summary>Starting points for new staff; a salon can also save its own roles.</summary>
    public static readonly (string Name, string[] Permissions)[] Roles =
    [
        ("Branch Manager", All), ("Receptionist", [Appointments, Customers, Billing, Discount]), ("Cashier", [Billing, Customers, Discount]),
        ("Hair Stylist", [Appointments]), ("Beautician", [Appointments]), ("Accountant", [Reports, Accounts]), ("Inventory Manager", [Inventory])
    ];
}

public static class ClaimNames
{
    public const string TenantId = "tenant_id";
    public const string BranchId = "branch_id";
}

/// <summary>What each permission means, which ones belong under another, and which menus it unlocks. Drives the permission screen.</summary>
public record PermissionInfo(string Code, string Label, string Description, string? Parent, string[] Menus);

public static class PermissionCatalog
{
    public static readonly PermissionInfo[] Items =
    [
        new(Permissions.Appointments, "Appointments", "Book, move and cancel appointments; run the waiting list.", null, ["Appointments", "Waiting list", "Walk-in queue", "Deposits and fees"]),
        new(Permissions.Billing, "Billing", "Make bills, take payments, hold bills, gift cards and shop orders.", null, ["Billing", "Invoices", "Gift cards", "Shop orders"]),
        new(Permissions.Discount, "Give discounts", "Type a manual discount on a bill. Coupons and points need no permission.", Permissions.Billing, []),
        new(Permissions.Export, "Download report files", "Download reports as Excel or PDF. Without it the person can still read reports on screen.", Permissions.Reports, []),
        new(Permissions.Refund, "Refund invoices", "Reverse a whole invoice and return the money.", Permissions.Billing, []),
        new(Permissions.Customers, "Customers", "See and edit customers, consent forms and the rebooking list.", null, ["Customers", "Consent forms", "Due to come back"]),
        new(Permissions.Services, "Services", "Edit services, prices and packages.", null, ["Services"]),
        new(Permissions.Inventory, "Inventory", "Products, stock, suppliers and purchases.", null, ["Inventory"]),
        new(Permissions.Attendance, "Attendance", "Mark attendance and manage shifts.", null, ["Attendance"]),
        new(Permissions.Reports, "Reports", "Open reports, smart suggestions and the accounting export.", null, ["Reports", "Smart suggestions", "Accounting export"]),
        new(Permissions.Salary, "See staff salaries", "Open the payroll page to read payslips. Creating, approving and paying salaries stays with the owner.", null, ["Payroll"]),
        new(Permissions.Accounts, "Expenses and accounts", "Record expenses and view the cash book.", null, ["Expenses"]),
    ];

    /// <summary>Keeps only known codes and adds the parent of every action that was ticked.</summary>
    public static List<string> Normalise(IEnumerable<string> picked)
    {
        var set = picked.Intersect(Permissions.All).ToHashSet();
        foreach (var item in Items.Where(i => i.Parent is not null && set.Contains(i.Code))) set.Add(item.Parent!);
        return Items.Select(i => i.Code).Where(set.Contains).ToList();
    }
}
