// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using g0v0.Server.Common.Database.Models;
using NUnit.Framework;
using osu.Game.Online.Multiplayer;
using OsuMatchType = osu.Game.Online.Rooms.MatchType;
using RoomBase = g0v0.Server.Realtime.Objects.Rooms.IRoom;

namespace g0v0.Server.Realtime.Tests.Multiplayer;

/// <summary>
/// Tests that realtime multiplayer room events are recorded for the match history.
/// </summary>
[TestFixture]
public class MultiplayerEventHistoryTests : MultiplayerTestBase
{
    private static readonly string[] ExpectedLifecycleEvents =
    [
        "room_created",
        "player_joined",
        "player_joined",
        "host_changed",
        "player_kicked",
        "player_left",
        "room_disbanded",
    ];

    [Test]
    public async Task RoomLifecycle_RecordsEvents()
    {
        await Hub.JoinRoom(RoomId);

        SetUserContext(ContextUser2);
        await Hub.JoinRoomExplicit(RoomId);

        SetUserContext(ContextUser);
        await Hub.TransferHost(UserId2);

        SetUserContext(ContextUser2);
        await Hub.KickUser(UserId);
        await Hub.LeaveRoom();

        IReadOnlyList<MultiplayerEvent> events = MultiplayerEventRepository.Events;

        Assert.That(events.Select(e => e.EventType), Is.EqualTo(ExpectedLifecycleEvents));

        Assert.That(events[0].UserId, Is.EqualTo(UserId));
        Assert.That(events[0].RoomId, Is.EqualTo(RoomId));
        Assert.That(events[1].UserId, Is.EqualTo(UserId));
        Assert.That(events[2].UserId, Is.EqualTo(UserId2));
        Assert.That(events[3].UserId, Is.EqualTo(UserId2));
        Assert.That(events[4].UserId, Is.EqualTo(UserId));
        Assert.That(events[5].UserId, Is.EqualTo(UserId2));
        Assert.That(events[6].UserId, Is.EqualTo(UserId2));
    }

    [Test]
    public async Task Gameplay_RecordsStartedAndCompleted()
    {
        await Hub.JoinRoom(RoomId);
        RoomBase room = Hub.GetRoom(RoomId)!;
        long playlistItemId = room.CurrentItem.ID;

        SetUserContext(ContextUser);
        await MarkCurrentUserReadyAndAvailable();
        await Hub.StartMatch();
        await LoadGameplay(ContextUser);

        MultiplayerEvent started = MultiplayerEventRepository.Events[^1];
        Assert.That(started.EventType, Is.EqualTo("game_started"));
        Assert.That(started.PlaylistItemId, Is.EqualTo(playlistItemId));
        Assert.That(started.EventDetail, Is.EqualTo("{\"room_type\":\"head_to_head\"}"));

        SetUserContext(ContextUser);
        await Hub.ChangeState(MultiplayerUserState.FinishedPlay);

        MultiplayerEvent completed = MultiplayerEventRepository.Events[^1];
        Assert.That(completed.EventType, Is.EqualTo("game_completed"));
        Assert.That(completed.PlaylistItemId, Is.EqualTo(playlistItemId));
        Assert.That(completed.UserId, Is.Null);
    }

    [Test]
    public async Task AbortedGameplay_RecordsGameAborted()
    {
        await Hub.JoinRoom(RoomId);
        RoomBase room = Hub.GetRoom(RoomId)!;
        long playlistItemId = room.CurrentItem.ID;

        SetUserContext(ContextUser);
        await MarkCurrentUserReadyAndAvailable();
        await Hub.StartMatch();
        await LoadGameplay(ContextUser);
        await Hub.AbortMatch();

        MultiplayerEvent aborted = MultiplayerEventRepository.Events[^1];
        Assert.That(aborted.EventType, Is.EqualTo("game_aborted"));
        Assert.That(aborted.PlaylistItemId, Is.EqualTo(playlistItemId));
        Assert.That(aborted.UserId, Is.Null);
    }

    [Test]
    public async Task TeamVersusGameStarted_RecordsTeamMapping()
    {
        await Hub.JoinRoom(RoomId);
        await Hub.ChangeSettings(new MultiplayerRoomSettings { MatchType = OsuMatchType.TeamVersus });

        SetUserContext(ContextUser);
        await MarkCurrentUserReadyAndAvailable();
        await Hub.StartMatch();
        await LoadGameplay(ContextUser);

        MultiplayerEvent started = MultiplayerEventRepository.Events.Single(e => string.Equals(e.EventType, "game_started", StringComparison.Ordinal));
        Assert.That(
            started.EventDetail,
            Is.EqualTo("{\"room_type\":\"team_versus\",\"teams\":{\"1234\":\"red\"}}"));
    }
}
