namespace InMemoryCacheAndSearchService.Models;

/// <summary>Snapshot-friendly counters for cache operations.</summary>
public sealed class CacheStats
{
    public long Hits { get; private set; }
    public long Misses { get; private set; }
    public long Evictions { get; private set; }
    public long Count { get; private set; }

    public double HitRate => Hits + Misses == 0
        ? 0
        : (double)Hits / (Hits + Misses);

    public void RecordHit() => Hits++;
    public void RecordMiss() => Misses++;
    public void RecordEviction() => Evictions++;
    public void SetCount(long count)
    {
        if (count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "Count cannot be negative.");
        }

        Count = count;
    }

    public void Reset()
    {
        Hits = 0;
        Misses = 0;
        Evictions = 0;
        Count = 0;
    }
}
