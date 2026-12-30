// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using g0v0.Server.Common.Database.Models;
using g0v0.Server.Realtime.Objects.Rooms;
using NUnit.Framework;
using osu.Game.Online.Multiplayer;
using osu.Game.Online.Rooms;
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
    public async Task FirstTournamentJoinerBecomesHostAndIsUsedWhenDisbanded()
    {
        MultiplayerRoom request = new(RoomId)
        {
            Playlist = [new MultiplayerPlaylistItem { OwnerID = UserId, BeatmapID = 1234, RulesetID = 0 }],
        };
        IRoom room = await RoomManager.CreateRoom(request, UserId, tournamentMode: true);

        SetUserContext(ContextUser2);
        await Hub.JoinRoomExplicit(RoomId);

        IReadOnlyList<MultiplayerEvent> afterJoin = MultiplayerEventRepository.Events;
        Assert.That(afterJoin.Select(e => e.EventType), Is.EqualTo(["room_created", "player_joined", "host_changed"]));
        Assert.That(afterJoin[^1].UserId, Is.EqualTo(UserId2));
        Assert.That(room.Host?.UserID, Is.EqualTo(UserId2));
        Assert.That(room.HostUserId, Is.EqualTo(UserId));

        await room.LeaveRoom(UserId2);
        await room.Disband();

        MultiplayerEvent disbanded = MultiplayerEventRepository.Events[^1];
        Assert.That(disbanded.EventType, Is.EqualTo("room_disbanded"));
        Assert.That(disbanded.UserId, Is.EqualTo(UserId2));
    }

    [Test]
    public async Task KickingLastUser_RecordsKickBeforeDisband()
    {
        await Hub.JoinRoom(RoomId);
        IRoom room = Hub.GetRoom(RoomId)!;

        await room.KickUser(UserId, kickedBy: UserId2);

        Assert.That(
            MultiplayerEventRepository.Events.Select(e => e.EventType),
            Is.EqualTo(["room_created", "player_joined", "player_kicked", "room_disbanded"]));
    }

    [Test]
    public async Task FailedLeave_DoesNotRecordPlayerLeft()
    {
        await Hub.JoinRoom(RoomId);
        IRoom room = Hub.GetRoom(RoomId)!;
        RoomRepository.FailRemoveUserFromRoom = true;

        Assert.That(
            async () => await room.LeaveRoom(UserId),
            Throws.TypeOf<InvalidOperationException>());

        Assert.That(MultiplayerEventRepository.Events.Select(e => e.EventType), Does.Not.Contain("player_left"));
    }

    [Test]
    public async Task LastPlayerLeavingDuringPlay_RecordsGameAborted()
    {
        await Hub.JoinRoom(RoomId);
        IRoom room = Hub.GetRoom(RoomId)!;
        long playlistItemId = room.CurrentItem.ID;

        SetUserContext(ContextUser);
        await MarkCurrentUserReadyAndAvailable();
        await Hub.StartMatch();
        await LoadGameplay(ContextUser);

        await Hub.LeaveRoom();

        Assert.That(
            MultiplayerEventRepository.Events.Select(e => e.EventType),
            Is.EqualTo(["room_created", "player_joined", "game_started", "player_left", "game_aborted", "room_disbanded"]));
        Assert.That(MultiplayerEventRepository.Events[^2].PlaylistItemId, Is.EqualTo(playlistItemId));
    }

    [Test]
    public async Task FinishedPlayerLeaving_StillRecordsGameCompleted()
    {
        await Hub.JoinRoom(RoomId);
        SetUserContext(ContextUser2);
        await Hub.JoinRoomExplicit(RoomId);
        SetUserContext(ContextUser);
        await MarkCurrentUserReadyAndAvailable();
        SetUserContext(ContextUser2);
        await MarkCurrentUserReadyAndAvailable();
        SetUserContext(ContextUser);
        await Hub.StartMatch();
        await LoadGameplay(ContextUser, ContextUser2);

        // One player finishes while the other is still playing, then leaves.
        SetUserContext(ContextUser);
        await Hub.ChangeState(MultiplayerUserState.FinishedPlay);
        await Hub.LeaveRoom();

        // The remaining player aborts; the round still completed because a
        // player reached FinishedPlay before leaving.
        SetUserContext(ContextUser2);
        await Hub.AbortGameplay();

        IReadOnlyList<MultiplayerEvent> events = MultiplayerEventRepository.Events;
        Assert.That(events[^1].EventType, Is.EqualTo("game_completed"));
        Assert.That(events.Select(e => e.EventType), Does.Not.Contain("game_aborted"));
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
