using System.Threading.RateLimiting;

namespace API.RateLimiting;

internal sealed class SharedRateLimitLease : RateLimitLease
{
    public static readonly SharedRateLimitLease Acquired = new(true);
    public static readonly SharedRateLimitLease Rejected = new(false);

    private SharedRateLimitLease(bool isAcquired)
    {
        IsAcquired = isAcquired;
    }

    public override bool IsAcquired { get; }

    public override IEnumerable<string> MetadataNames => [];

    public override bool TryGetMetadata(string metadataName, out object? metadata)
    {
        metadata = null;
        return false;
    }
}
