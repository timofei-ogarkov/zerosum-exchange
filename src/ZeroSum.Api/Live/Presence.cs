using System.Collections.Concurrent;

namespace ZeroSum.Api.Live;

public record PresenceView(int Players, int Watching);

public class Presence
{
    private readonly ConcurrentDictionary<string, string> _connections = new();

    public void Add(string connectionId, string? userName)
    {
        _connections[connectionId] = userName ?? "";
    }

    public void Remove(string connectionId)
    {
        _connections.TryRemove(connectionId, out _);
    }

    public PresenceView Snapshot()
    {
        var names = _connections.Values.ToList();
        return new PresenceView(names.Where(n => n != "").Distinct().Count(), names.Count(n => n == ""));
    }
}
