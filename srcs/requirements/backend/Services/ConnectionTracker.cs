using System.Collections.Concurrent;

namespace backend.Services;

public class ConnectionTracker
{
   // key: userId, value: collection of connectionIds in the keys and values are empty strings, 
   // because we need concurrent set and no concurrent set exists in .NET 
   private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, string>> _connections = new();

   public void AddConnection(string userId, string connectionId)
   {
      _connections.TryAdd(userId, new ConcurrentDictionary<string, string>());
      _connections[userId].TryAdd(connectionId, string.Empty);
   }

   public void RemoveConnection(string userId, string connectionId)
   {
      if (_connections.TryGetValue(userId, out var userConnections))
      {
         userConnections.TryRemove(connectionId, out _);
         if (userConnections.IsEmpty)
         {
            _connections.TryRemove(userId, out _);
         }
      }
   }

   public IEnumerable<string> GetConnections(string userId)
   {
      if (_connections.TryGetValue(userId, out var userConnections))
      {
         return userConnections.Keys;
      }
      return Enumerable.Empty<string>();
   }
}
