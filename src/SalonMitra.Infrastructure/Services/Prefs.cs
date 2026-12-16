using System.Collections.Concurrent;

namespace SalonMitra.Infrastructure.Services;

/// <summary>How one salon wants things shown. Times are always stored in UTC; this only changes presentation and "today".</summary>
public record SalonPrefs(string TimeZoneId = "Asia/Kolkata", string Currency = "INR", string Language = "en",
    string DateFormat = "dd MMM yyyy", string TimeFormat = "hh:mm tt");

public static class Prefs
{
    private static readonly AsyncLocal<SalonPrefs?> Ambient = new();
    private static readonly ConcurrentDictionary<string, TimeZoneInfo> Zones = new();
    private static readonly SalonPrefs Default = new();

    public static readonly string[] TimeZones = ["Asia/Kolkata", "Asia/Dubai", "Asia/Kathmandu", "Asia/Colombo", "Asia/Dhaka", "Asia/Singapore", "Europe/London", "America/New_York"];
    public static readonly (string Code, string Symbol)[] Currencies = [("INR", "₹"), ("AED", "AED "), ("USD", "$"), ("GBP", "£"), ("EUR", "€"), ("NPR", "Rs "), ("LKR", "Rs "), ("BDT", "Tk "), ("SGD", "S$")];
    public static readonly (string Code, string Name)[] Languages = [("en", "English"), ("mr", "मराठी"), ("hi", "हिन्दी")];
    public static readonly string[] DateFormats = ["dd MMM yyyy", "dd/MM/yyyy", "dd-MM-yyyy", "MM/dd/yyyy", "yyyy-MM-dd"];
    public static readonly string[] TimeFormats = ["hh:mm tt", "HH:mm"];

    /// <summary>Set for the current request or job; null goes back to the platform defaults.</summary>
    public static SalonPrefs? Set { set => Ambient.Value = value; }
    public static SalonPrefs Current => Ambient.Value ?? Default;

    public static TimeZoneInfo Zone => Zones.GetOrAdd(Current.TimeZoneId, TimeZoneInfo.FindSystemTimeZoneById);
    public static string Symbol => Currencies.FirstOrDefault(c => c.Code == Current.Currency).Symbol ?? "₹";
    public static string Date => Current.DateFormat;
    public static string Time => Current.TimeFormat;
    public static string DateTime => $"{Date}, {Time}";
    public static string DayMonth => Date.StartsWith("MM") ? "MM/dd" : "dd MMM";
    public static string ShortDateTime => $"{DayMonth}, {Time}";
}
