// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Collections.Concurrent;
using g0v0.Server.Realtime.Hubs;
using osu.Game.Online.Multiplayer;

namespace g0v0.Server.Realtime.Objects.Rooms;

/// <summary>
/// Tracks room-scoped grants independently of live referee connections. Only
/// <see cref="Contains"/> runs outside the room lock, when listing rooms.
/// </summary>
public sealed class RoomReferees
{
    private readonly ConcurrentDictionary<int, HashSet<string>> _connections = new();
    private readonly long _roomId;
    private readonly MultiplayerEventDispatcher _events;

    internal RoomReferees(long roomId, MultiplayerEventDispatcher events)
    {
        _roomId = roomId;
        _events = events;
    }

    internal bool Contains(int userId) => _connections.ContainsKey(userId);

    internal bool IsJoined(int userId, string connectionId)
        => _connections.TryGetValue(userId, out HashSet<string>? connections) && connections.Contains(connectionId);

    internal bool HasConnections(int userId)
        => _connections.TryGetValue(userId, out HashSet<string>? connections) && connections.Count > 0;

    internal async Task Grant(int userId, bool notify = true)
    {
        if (_connections.TryAdd(userId, new HashSet<string>(StringComparer.Ordinal)) && notify)
        {
            await _events.PostRefereeAddedAsync(_roomId, userId);
        }
    }

    internal async Task Subscribe(int userId, string connectionId)
    {
        if (!_connections.TryGetValue(userId, out HashSet<string>? connections))
        {
            throw new InvalidStateException("You are not a referee of this room.");
        }

        await _events.SubscribeRefereeAsync(_roomId, connectionId);
        connections.Add(connectionId);
    }

    internal bool Disconnect(int userId, string connectionId)
        => _connections.TryGetValue(userId, out HashSet<string>? connections)
           && connections.Remove(connectionId) && connections.Count == 0;

    internal async Task Revoke(int userId)
    {
        if (!_connections.TryRemove(userId, out HashSet<string>? connections))
        {
            return;
        }

        try
        {
            await _events.PostRefereeRemovedAsync(_roomId, userId);
        }
        finally
        {
            await Task.WhenAll(connections.Select(id => _events.UnsubscribeRefereeAsync(_roomId, id)));
        }
    }

    internal async Task Clear()
    {
        foreach (int userId in _connections.Keys)
        {
            await Revoke(userId);
        }
    }
}