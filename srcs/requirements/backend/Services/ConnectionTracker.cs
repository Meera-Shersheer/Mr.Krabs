using System.Collections.Concurrent;

namespace backend.Services;

public class ConnectionTracker
{
    private readonly ConcurrentDictionary<string, (string UserId, Action Abort)> _connections = new();

    public void AddConnection(string userId, string connectionId, Action abort) =>
        _connections.TryAdd(connectionId, (userId, abort));

    public void RemoveConnection(string userId, string connectionId)
    {
        if (_connections.TryGetValue(connectionId, out var connection) && connection.UserId == userId)
            _connections.TryRemove(connectionId, out _);
    }

    public IEnumerable<string> GetConnections(string userId) =>
        _connections.Where(entry => entry.Value.UserId == userId).Select(entry => entry.Key);

    public void AbortConnections(string userId)
    {
        foreach (var connection in _connections.Values.Where(connection => connection.UserId == userId))
            connection.Abort();
    }
}
