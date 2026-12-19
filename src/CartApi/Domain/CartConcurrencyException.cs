namespace CartApi.Domain;

public sealed class CartConcurrencyException(string userId, long expectedVersion, long actualVersion)
    : Exception($"Cart '{userId}' was modified concurrently (expected version {expectedVersion}, actual {actualVersion}).")
{
    public string UserId { get; } = userId;
    public long ExpectedVersion { get; } = expectedVersion;
    public long ActualVersion { get; } = actualVersion;
}
