namespace SalonMitra.Web.Infrastructure;

public sealed class LoginRateLimitOptions
{
    public int LoginPerMinute { get; init; } = 10;
}

public sealed class BackgroundJobOptions
{
    public bool Enabled { get; init; } = true;
}
