using Microsoft.Extensions.Caching.Memory;

namespace SalonMitra.Web.Infrastructure;

public sealed class AiPreviewStore : IDisposable
{
    private readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit = 32 * 1024 * 1024 });
    private readonly object sync = new();
    private sealed record Preview(Guid Token, byte[] Bytes);

    public Guid? Save(int tenantId, int customerId, byte[] bytes)
    {
        var key = (tenantId, customerId);
        var entry = new Preview(Guid.NewGuid(), bytes);
        lock (sync)
        {
            cache.Set(key, entry, new MemoryCacheEntryOptions().SetSize(bytes.Length).SetAbsoluteExpiration(TimeSpan.FromMinutes(10)));
            return cache.Get<Preview>(key)?.Token == entry.Token ? entry.Token : null;
        }
    }

    public byte[]? Read(int tenantId, int customerId, Guid token)
    {
        var entry = cache.Get<Preview>((tenantId, customerId));
        return entry?.Token == token ? entry.Bytes : null;
    }

    public void Delete(int tenantId, int customerId, Guid token)
    {
        var key = (tenantId, customerId);
        lock (sync)
        {
            if (cache.Get<Preview>(key)?.Token == token) cache.Remove(key);
        }
    }

    public void Dispose() => cache.Dispose();
}
