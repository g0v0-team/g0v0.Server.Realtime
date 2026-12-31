// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using g0v0.Server.Common.Database.Models;
using g0v0.Server.Common.Database.Repository;

namespace g0v0.Server.Realtime.Tests.Hubs;

/// <summary>
/// In-memory <see cref="IMultiplayerEventRepository"/> used by multiplayer tests.
/// </summary>
internal sealed class FakeMultiplayerEventRepository : IMultiplayerEventRepository
{
    private readonly List<MultiplayerEvent> _events = new();
    private long _nextId = 1;

    /// <summary>
    /// Gets the recorded events in insertion order.
    /// </summary>
    public IReadOnlyList<MultiplayerEvent> Events => _events;

    /// <inheritdoc/>
    public Task AddEvent(MultiplayerEvent multiplayerEvent)
    {
        multiplayerEvent.Id = _nextId++;
        _events.Add(multiplayerEvent);
        return Task.CompletedTask;
    }
}
