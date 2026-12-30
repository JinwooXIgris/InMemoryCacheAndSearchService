namespace InMemoryCacheAndSearchService.DataStructures;

/// <summary>
/// Fixed-size sliding request window with FIFO timestamps, keyed by user.
/// Each timestamp is removed once as it expires, giving amortized O(1) requests.
/// </summary>
public sealed class SlidingWindowRateLimiter
{
    private readonly int _maxRequests;
    private readonly TimeSpan _window;
    private readonly Dictionary<string, Queue<DateTime>> _requestsByUser =
        new(StringComparer.OrdinalIgnoreCase);

    public SlidingWindowRateLimiter(int maxRequests, TimeSpan window)
    {
        if (maxRequests <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxRequests), "Maximum requests must be positive.");
        }

        if (window <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(window), "Window duration must be positive.");
        }

        _maxRequests = maxRequests;
        _window = window;
    }

    /// <summary>Prunes expired timestamps, then admits the request if the window has capacity.</summary>
    public bool AllowRequest(string userId, DateTime? now = null)
    {
        var normalizedUserId = NormalizeUserId(userId);
        var timestamp = now ?? DateTime.UtcNow;

        if (!timestamp.Kind.Equals(DateTimeKind.Utc))
        {
            timestamp = timestamp.ToUniversalTime();
        }

        if (!_requestsByUser.TryGetValue(normalizedUserId, out var requests))
        {
            requests = new Queue<DateTime>();
            _requestsByUser.Add(normalizedUserId, requests);
        }

        Prune(requests, timestamp);
        if (requests.Count >= _maxRequests)
        {
            return false;
        }

        requests.Enqueue(timestamp);
        return true;
    }

    /// <summary>Returns capacity remaining after expired timestamps are pruned.</summary>
    public int GetRemaining(string userId, DateTime? now = null)
    {
        var normalizedUserId = NormalizeUserId(userId);
        var timestamp = now ?? DateTime.UtcNow;

        if (!timestamp.Kind.Equals(DateTimeKind.Utc))
        {
            timestamp = timestamp.ToUniversalTime();
        }

        if (!_requestsByUser.TryGetValue(normalizedUserId, out var requests))
        {
            return _maxRequests;
        }

        Prune(requests, timestamp);
        return Math.Max(0, _maxRequests - requests.Count);
    }

    public void ResetUser(string userId)
    {
        _requestsByUser.Remove(NormalizeUserId(userId));
    }

    private void Prune(Queue<DateTime> requests, DateTime now)
    {
        while (requests.Count > 0 && now - requests.Peek() >= _window)
        {
            requests.Dequeue();
        }
    }

    private static string NormalizeUserId(string userId)
    {
        ArgumentNullException.ThrowIfNull(userId);
        var normalized = userId.Trim();
        return normalized.Length > 0
            ? normalized
            : throw new ArgumentException("User ID cannot be empty or whitespace.", nameof(userId));
    }
}
