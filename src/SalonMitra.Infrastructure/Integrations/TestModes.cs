namespace SalonMitra.Infrastructure.Integrations;

/// <summary>
/// Dummy payment and message providers for development and demos. They are switched on in settings
/// (Razorpay:Mode and Messaging:Mode set to Dummy) and are refused outright when the app runs in Production.
/// </summary>
public static class TestModes
{
    /// <summary>Set once at start-up, false unless the environment is not Production.</summary>
    public static bool Allowed { get; set; }
}
