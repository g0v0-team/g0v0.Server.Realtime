// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using g0v0.Server.Realtime.Hubs.Referee;
using g0v0.Server.Realtime.Hubs.Referee.Models;
using g0v0.Server.Realtime.Hubs.Referee.Models.Events;
using g0v0.Server.Realtime.Objects.Rooms;
using Microsoft.AspNetCore.SignalR;
using osu.Game.Online.API;
using osu.Game.Online.Multiplayer;
using osu.Game.Online.Multiplayer.MatchTypes.TeamVersus;
using osu.Game.Online.Rooms;
using MatchType = g0v0.Server.Realtime.Hubs.Referee.Models.MatchType;

namespace g0v0.Server.Realtime.Hubs;

/// <summary>
/// Centralises delivery of multiplayer room events to connected lazer clients.
/// </summary>
/// <remarks>
/// All room-wide events are delivered to the SignalR group named
/// <c>multiplayer:room:{roomId}</c> which every room member joins on connect.
/// Transient events (countdowns) use <see cref="IMultiplayerClient.MatchEvent"/>,
/// gameplay lifecycle events use dedicated client callbacks, while persistent
/// state changes use the state callbacks so late joiners can reconstruct the
/// room from the snapshot.
/// When a referee hub context is supplied, every referee-facing event is
/// additionally relayed to the same-named group of the referee hub, using the
/// JSON contract of <see cref="IRefereeHubClient"/>.
/// </remarks>
public class MultiplayerEventDispatcher(
    IHubContext<MultiplayerHub, IMultiplayerClient> hubContext,
    ILogger<MultiplayerEventDispatcher> logger,
    IHubContext<RefereeHub, IRefereeHubClient>? refereeHub = null)
{
    /// <summary>
    /// Builds the SignalR group name for a room.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <returns>The group name.</returns>
    public static string GetGroupId(long roomId) => $"multiplayer:room:{roomId}";

    /// <summary>
    /// Subscribes a connection to a room's event group.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="connectionId">The connection ID.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task SubscribePlayerAsync(long roomId, string connectionId)
    {
        await hubContext.Groups.AddToGroupAsync(connectionId, GetGroupId(roomId));
    }

    /// <summary>
    /// Unsubscribes a connection from a room's event group.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="connectionId">The connection ID.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task UnsubscribePlayerAsync(long roomId, string connectionId)
    {
        await hubContext.Groups.RemoveFromGroupAsync(connectionId, GetGroupId(roomId));
    }

    /// <summary>
    /// Sends the room state change to all members.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="newState">The new room state.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public Task PostRoomStateChangedAsync(long roomId, MultiplayerRoomState newState)
    {
        logger.LogDebug("Room {RoomId} state changed to {State}.", roomId, newState);
        return hubContext.Clients.Group(GetGroupId(roomId)).RoomStateChanged(newState);
    }

    /// <summary>
    /// Sends the room settings change to all members and the room's referees.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="newSettings">The new room settings.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task PostRoomSettingsChangedAsync(long roomId, MultiplayerRoomSettings newSettings)
    {
        logger.LogDebug("Room {RoomId} settings changed.", roomId);
        await hubContext.Clients.Group(GetGroupId(roomId)).SettingsChanged(newSettings);
        await PostToRefereeGroupAsync(roomId, referees => referees.RoomSettingsChanged(new RoomSettingsChangedEvent(roomId, newSettings)));
    }

    /// <summary>
    /// Sends a user-joined event to all members and the room's referees.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="user">The user who joined.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task PostUserJoinedAsync(long roomId, MultiplayerRoomUser user)
    {
        logger.LogDebug("User {UserId} joined room {RoomId}.", user.UserID, roomId);
        await hubContext.Clients.Group(GetGroupId(roomId)).UserJoined(user);
        await PostToRefereeGroupAsync(roomId, referees => referees.UserJoined(new UserJoinedEvent
        {
            RoomId = roomId,
            UserId = user.UserID,
        }));
    }

    /// <summary>
    /// Sends a user-left event to all members and the room's referees.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="user">The user who left.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task PostUserLeftAsync(long roomId, MultiplayerRoomUser user)
    {
        logger.LogDebug("User {UserId} left room {RoomId}.", user.UserID, roomId);
        await hubContext.Clients.Group(GetGroupId(roomId)).UserLeft(user);
        await PostToRefereeGroupAsync(roomId, referees => referees.UserLeft(new UserLeftEvent
        {
            RoomId = roomId,
            UserId = user.UserID,
        }));
    }

    /// <summary>
    /// Sends a user-kicked event to all members and the kicked user.
    /// </summary>
    /// <remarks>
    /// When a referee hub is registered, the kick is also relayed to the room's
    /// referee group, and directly to the kicked user when they held the referee
    /// role, as they have already left the group at this point.
    /// </remarks>
    /// <param name="roomId">The room ID.</param>
    /// <param name="user">The user who was kicked.</param>
    /// <param name="kickedBy">The ID of the user who performed the kick.</param>
    /// <param name="notifyPlayer">Whether the kicked user was also connected to this room in game.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task PostUserKickedAsync(long roomId, MultiplayerRoomUser user, int kickedBy, bool notifyPlayer)
    {
        logger.LogDebug("User {UserId} was kicked from room {RoomId}.", user.UserID, roomId);
        UserKickedEvent refereeEvent = new()
        {
            RoomId = roomId,
            KickedUserId = user.UserID,
            KickingUserId = kickedBy,
        };

        await Task.WhenAll(
            notifyPlayer ? hubContext.Clients.User(user.UserID.ToString()).UserKicked(user) : Task.CompletedTask,
            hubContext.Clients.Group(GetGroupId(roomId)).UserKicked(user));

        if (user.Role == MultiplayerRoomUserRole.Referee)
        {
            await PostToRefereeUserAsync(user.UserID, referees => referees.UserKicked(refereeEvent));
        }

        await PostToRefereeGroupAsync(roomId, referees => referees.UserKicked(refereeEvent));
    }

    /// <summary>
    /// Sends a host-changed event to all members.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="userId">The ID of the new host.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public Task PostHostChangedAsync(long roomId, int userId)
    {
        logger.LogDebug("Host of room {RoomId} changed to user {UserId}.", roomId, userId);
        return hubContext.Clients.Group(GetGroupId(roomId)).HostChanged(userId);
    }

    /// <summary>
    /// Sends a user-role change to all members.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="userId">The user whose role changed.</param>
    /// <param name="newRole">The new role.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public Task PostUserRoleChangedAsync(long roomId, int userId, MultiplayerRoomUserRole newRole)
    {
        logger.LogDebug("User {UserId} in room {RoomId} changed role to {Role}.", userId, roomId, newRole);
        return hubContext.Clients.Group(GetGroupId(roomId)).UserRoleChanged(userId, newRole);
    }

    /// <summary>
    /// Sends a user-state change to all members and the room's referees.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="userId">The user ID.</param>
    /// <param name="previousState">The state before this transition.</param>
    /// <param name="newUserState">The new user state.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task PostUserStateChangedAsync(long roomId, int userId, MultiplayerUserState previousState, MultiplayerUserState newUserState)
    {
        logger.LogDebug("User {UserId} in room {RoomId} changed state to {State}.", userId, roomId, newUserState);
        await hubContext.Clients.Group(GetGroupId(roomId)).UserStateChanged(userId, newUserState);

        if (newUserState.ToMatchUserStatus() is { } status && status != previousState.ToMatchUserStatus())
        {
            await PostToRefereeGroupAsync(roomId, referees => referees.UserStatusChanged(new UserStatusChangedEvent
            {
                RoomId = roomId,
                UserId = userId,
                Status = status,
            }));
        }
    }

    /// <summary>
    /// Sends a match user-state change to all members and the room's referees.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="userId">The user ID.</param>
    /// <param name="newMatchUserState">The new match user state.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task PostMatchUserStateChangedAsync(long roomId, int userId, MatchUserState? newMatchUserState)
    {
        logger.LogDebug("User {UserId} in room {RoomId} changed match state.", userId, roomId);
        await hubContext.Clients.Group(GetGroupId(roomId)).MatchUserStateChanged(userId, newMatchUserState!);

        if (newMatchUserState is TeamVersusUserState teamVersusUserState)
        {
            await PostToRefereeGroupAsync(roomId, referees => referees.UserTeamChanged(new UserTeamChangedEvent
            {
                RoomId = roomId,
                UserId = userId,
                Team = (MatchTeam)teamVersusUserState.TeamID,
            }));
        }
    }

    /// <summary>
    /// Sends a match room-state change to all members and the room's referees.
    /// </summary>
    /// <param name="room">The active room.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task PostMatchRoomStateChangedAsync(IRoom room)
    {
        long roomId = room.RoomId;
        logger.LogDebug("Match state of room {RoomId} changed.", roomId);
        await hubContext.Clients.Group(GetGroupId(roomId)).MatchRoomStateChanged(room.MatchState!);
        await PostToRefereeGroupAsync(roomId, referees => referees.MatchStateChanged(new MatchStateChangedEvent
        {
            RoomId = roomId,
            State = MatchState.Create(room),
        }));
    }

    /// <summary>
    /// Sends a transient match event (roll, countdown) to all members.
    /// </summary>
    /// <remarks>
    /// Rolls are additionally relayed to the room's referees as a
    /// <see cref="RollCompletedEvent"/>, as they have no referee-facing
    /// counterpart on the multiplayer client.
    /// </remarks>
    /// <param name="roomId">The room ID.</param>
    /// <param name="e">The match event.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task PostMatchEventAsync(long roomId, MatchServerEvent e)
    {
        logger.LogDebug("Match event {EventType} in room {RoomId}.", e.GetType().Name, roomId);
        await hubContext.Clients.Group(GetGroupId(roomId)).MatchEvent(e);

        if (e is RollEvent rollEvent)
        {
            await PostToRefereeGroupAsync(roomId, referees => referees.RollCompleted(new RollCompletedEvent(roomId, rollEvent)));
        }
    }

    /// <summary>
    /// Sends a countdown-started event to all members and the room's referees.
    /// </summary>
    /// <typeparam name="T">The countdown type.</typeparam>
    /// <param name="roomId">The room ID.</param>
    /// <param name="countdown">The started countdown.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task PostCountdownStartedAsync<T>(long roomId, T countdown)
        where T : MultiplayerCountdown
    {
        logger.LogDebug("Countdown {CountdownId} started in room {RoomId}.", countdown.ID, roomId);
        await hubContext.Clients.Group(GetGroupId(roomId)).MatchEvent(
            new osu.Game.Online.Multiplayer.Countdown.CountdownStartedEvent(countdown));

        CountdownStartedEvent? refereeEvent = CountdownStartedEvent.Create(roomId, countdown);
        if (refereeEvent != null)
        {
            await PostToRefereeGroupAsync(roomId, referees => referees.CountdownStarted(refereeEvent));
        }
    }

    /// <summary>
    /// Sends a countdown-stopped event to all members and the room's referees.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="countdown">The stopped countdown.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task PostCountdownStoppedAsync(long roomId, MultiplayerCountdown countdown)
    {
        logger.LogDebug("Countdown {CountdownId} stopped in room {RoomId}.", countdown.ID, roomId);
        await hubContext.Clients.Group(GetGroupId(roomId)).MatchEvent(
            new osu.Game.Online.Multiplayer.Countdown.CountdownStoppedEvent(countdown.ID));

        CountdownStoppedEvent? refereeEvent = CountdownStoppedEvent.Create(roomId, countdown);
        if (refereeEvent != null)
        {
            await PostToRefereeGroupAsync(roomId, referees => referees.CountdownStopped(refereeEvent));
        }
    }

    /// <summary>
    /// Sends a user beatmap-availability change to all members.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="userId">The user ID.</param>
    /// <param name="beatmapAvailability">The new beatmap availability.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public Task PostUserBeatmapAvailabilityChangedAsync(long roomId, int userId, BeatmapAvailability beatmapAvailability)
    {
        return hubContext.Clients.Group(GetGroupId(roomId)).UserBeatmapAvailabilityChanged(userId, beatmapAvailability);
    }

    /// <summary>
    /// Sends a user style change to all members and the room's referees.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="userId">The user ID.</param>
    /// <param name="beatmapId">The selected beatmap ID.</param>
    /// <param name="rulesetId">The selected ruleset ID.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task PostUserStyleChangedAsync(long roomId, int userId, int? beatmapId, int? rulesetId)
    {
        await hubContext.Clients.Group(GetGroupId(roomId)).UserStyleChanged(userId, beatmapId, rulesetId);
        await PostToRefereeGroupAsync(roomId, referees => referees.UserStyleChanged(new UserStyleChangedEvent
        {
            RoomId = roomId,
            UserId = userId,
            BeatmapId = beatmapId,
            RulesetId = rulesetId,
        }));
    }

    /// <summary>
    /// Sends a user mods change to all members and the room's referees.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="userId">The user ID.</param>
    /// <param name="mods">The new mods.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task PostUserModsChangedAsync(long roomId, int userId, IEnumerable<APIMod> mods)
    {
        APIMod[] modArray = mods as APIMod[] ?? mods.ToArray();
        await hubContext.Clients.Group(GetGroupId(roomId)).UserModsChanged(userId, modArray);
        await PostToRefereeGroupAsync(roomId, referees => referees.UserModsChanged(new UserModsChangedEvent
        {
            RoomId = roomId,
            UserId = userId,
            UserMods = modArray.Select(RefereeMod.FromApiMod).ToArray(),
        }));
    }

    /// <summary>
    /// Sends a playlist-item-added event to all members and the room's referees.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="item">The added playlist item.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task PostPlaylistItemAddedAsync(long roomId, MultiplayerPlaylistItem item)
    {
        logger.LogDebug("Playlist item {ItemId} added to room {RoomId}.", item.ID, roomId);
        await hubContext.Clients.Group(GetGroupId(roomId)).PlaylistItemAdded(item);
        await PostToRefereeGroupAsync(roomId, referees => referees.PlaylistItemAdded(new PlaylistItemAddedEvent(roomId, item)));
    }

    /// <summary>
    /// Sends a playlist-item-changed event to all members and the room's referees.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="item">The changed playlist item.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task PostPlaylistItemChangedAsync(long roomId, MultiplayerPlaylistItem item)
    {
        logger.LogDebug("Playlist item {ItemId} changed in room {RoomId}.", item.ID, roomId);
        await hubContext.Clients.Group(GetGroupId(roomId)).PlaylistItemChanged(item);
        await PostToRefereeGroupAsync(roomId, referees => referees.PlaylistItemChanged(new PlaylistItemChangedEvent(roomId, item)));
    }

    /// <summary>
    /// Sends a playlist-item-removed event to all members and the room's referees.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="playlistItemId">The removed playlist item ID.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task PostPlaylistItemRemovedAsync(long roomId, long playlistItemId)
    {
        logger.LogDebug("Playlist item {ItemId} removed from room {RoomId}.", playlistItemId, roomId);
        await hubContext.Clients.Group(GetGroupId(roomId)).PlaylistItemRemoved(playlistItemId);
        await PostToRefereeGroupAsync(roomId, referees => referees.PlaylistItemRemoved(new PlaylistItemRemovedEvent
        {
            RoomId = roomId,
            PlaylistItemId = playlistItemId,
        }));
    }

    /// <summary>
    /// Sends a user-voted-to-skip-intro event to all members.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="userId">The user ID.</param>
    /// <param name="voted">Whether the user voted to skip.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public Task PostUserVotedToSkipIntroAsync(long roomId, int userId, bool voted)
    {
        return hubContext.Clients.Group(GetGroupId(roomId)).UserVotedToSkipIntro(userId, voted);
    }

    /// <summary>
    /// Sends a vote-to-skip-intro-passed event to all members.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public Task PostVoteToSkipIntroPassedAsync(long roomId)
    {
        return hubContext.Clients.Group(GetGroupId(roomId)).VoteToSkipIntroPassed();
    }

    /// <summary>
    /// Sends an invite to a single user.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="invitedUserId">The invited user ID.</param>
    /// <param name="invitedBy">The inviting user ID.</param>
    /// <param name="password">The room password.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public Task PostUserInvitedAsync(long roomId, int invitedUserId, int invitedBy, string password)
    {
        logger.LogDebug("User {InvitedBy} invited user {InvitedUserId} to room {RoomId}.", invitedBy, invitedUserId, roomId);
        return hubContext.Clients.User(invitedUserId.ToString()).Invited(invitedBy, roomId, password);
    }

    /// <summary>
    /// Sends the load-requested event to a single user.
    /// </summary>
    /// <param name="userId">The user ID.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public Task PostLoadRequestedAsync(int userId)
    {
        return hubContext.Clients.User(userId.ToString()).LoadRequested();
    }

    /// <summary>
    /// Broadcasts the load-requested event to all members of a room.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public Task PostLoadRequestedToGroupAsync(long roomId)
    {
        return hubContext.Clients.Group(GetGroupId(roomId)).LoadRequested();
    }

    /// <summary>
    /// Sends the gameplay-started event to a single user.
    /// </summary>
    /// <param name="userId">The user ID.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public Task PostGameplayStartedAsync(int userId)
    {
        return hubContext.Clients.User(userId.ToString()).GameplayStarted();
    }

    /// <summary>
    /// Sends the gameplay-aborted event to a single user.
    /// </summary>
    /// <param name="userId">The user ID.</param>
    /// <param name="reason">The abort reason.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public Task PostGameplayAbortedAsync(int userId, GameplayAbortReason reason)
    {
        return hubContext.Clients.User(userId.ToString()).GameplayAborted(reason);
    }

    /// <summary>
    /// Broadcasts the gameplay-aborted event to all members of a room.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="reason">The abort reason.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public Task PostGameplayAbortedToGroupAsync(long roomId, GameplayAbortReason reason)
    {
        return hubContext.Clients.Group(GetGroupId(roomId)).GameplayAborted(reason);
    }

    /// <summary>
    /// Sends the results-ready event to a single user.
    /// </summary>
    /// <param name="userId">The user ID.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public Task PostResultsReadyAsync(int userId)
    {
        return hubContext.Clients.User(userId.ToString()).ResultsReady();
    }

    /// <summary>
    /// Broadcasts the results-ready event to all members of a room.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public Task PostResultsReadyToGroupAsync(long roomId)
    {
        return hubContext.Clients.Group(GetGroupId(roomId)).ResultsReady();
    }

    /// <summary>
    /// Sends a match-started event to the room's referees.
    /// </summary>
    /// <remarks>
    /// The player-facing load request is broadcast separately through
    /// <see cref="PostLoadRequestedToGroupAsync"/>, so this method only feeds
    /// the referee hub and never duplicates a player event.
    /// </remarks>
    /// <param name="room">The room in which the match started.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public Task PostMatchStartedAsync(IRoom room)
    {
        logger.LogDebug("Match started in room {RoomId}.", room.RoomId);
        return PostToRefereeGroupAsync(room.RoomId, referees => referees.MatchStarted(new MatchStartedEvent
        {
            RoomId = room.RoomId,
            PlaylistItemId = room.Settings.PlaylistItemId,
            MatchType = (MatchType)room.Settings.MatchType,
            Teams = CreateRefereeTeams(room),
            Slots = CreateRefereeSlots(room),
        }));
    }

    /// <summary>
    /// Sends a match-completed event to the room's referees.
    /// </summary>
    /// <remarks>
    /// The player-facing results notification is broadcast separately through
    /// <see cref="PostResultsReadyToGroupAsync"/>, so this method only feeds
    /// the referee hub and never duplicates a player event.
    /// </remarks>
    /// <param name="roomId">The room ID.</param>
    /// <param name="playlistItemId">The ID of the playlist item which was played.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public Task PostMatchCompletedAsync(long roomId, long playlistItemId)
    {
        logger.LogDebug("Match completed in room {RoomId}.", roomId);
        return PostToRefereeGroupAsync(roomId, referees => referees.MatchCompleted(new MatchCompletedEvent
        {
            RoomId = roomId,
            PlaylistItemId = playlistItemId,
        }));
    }

    /// <summary>
    /// Sends a match-aborted event to the room's referees.
    /// </summary>
    /// <remarks>
    /// The player-facing abort notification is broadcast separately through
    /// <see cref="PostGameplayAbortedToGroupAsync"/>, so this method only feeds
    /// the referee hub and never duplicates a player event.
    /// </remarks>
    /// <param name="roomId">The room ID.</param>
    /// <param name="playlistItemId">The ID of the playlist item which was being played.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public Task PostMatchAbortedAsync(long roomId, long playlistItemId)
    {
        logger.LogDebug("Match aborted in room {RoomId}.", roomId);
        return PostToRefereeGroupAsync(roomId, referees => referees.MatchAborted(new MatchAbortedEvent
        {
            RoomId = roomId,
            PlaylistItemId = playlistItemId,
        }));
    }

    /// <summary>
    /// Sends a referee-added event to the room's referees and a referee
    /// invitation to the added user.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="userId">The ID of the user who was given referee privileges.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task PostRefereeAddedAsync(long roomId, int userId)
    {
        logger.LogDebug("User {UserId} was added as a referee of room {RoomId}.", userId, roomId);
        await PostToRefereeUserAsync(userId, referees => referees.RefereeInvited(new RefereeInvitedEvent
        {
            RoomId = roomId,
        }));
        await PostToRefereeGroupAsync(roomId, referees => referees.RefereeAdded(new RefereeAddedEvent
        {
            RoomId = roomId,
            UserId = userId,
        }));
    }

    /// <summary>
    /// Sends a referee-removed event to the room's referees.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="userId">The ID of the user whose referee privileges were revoked.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public Task PostRefereeRemovedAsync(long roomId, int userId)
    {
        logger.LogDebug("User {UserId} was removed as a referee of room {RoomId}.", userId, roomId);
        return PostToRefereeGroupAsync(roomId, referees => referees.RefereeRemoved(new RefereeRemovedEvent
        {
            RoomId = roomId,
            UserId = userId,
        }));
    }

    /// <summary>
    /// Sends a user-banned event to the room's referees.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="bannedUserId">The ID of the user who was banned.</param>
    /// <param name="banningUserId">The ID of the user who performed the ban.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public Task PostUserBannedAsync(long roomId, int bannedUserId, int banningUserId)
    {
        logger.LogDebug("User {BannedUserId} was banned from room {RoomId} by user {BanningUserId}.", bannedUserId, roomId, banningUserId);
        return PostToRefereeGroupAsync(roomId, referees => referees.UserBanned(new UserBannedEvent
        {
            RoomId = roomId,
            BannedUserId = bannedUserId,
            BanningUserId = banningUserId,
        }));
    }

    /// <summary>
    /// Subscribes a referee connection to a room's referee event group.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="connectionId">The connection ID.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    internal Task SubscribeRefereeAsync(long roomId, string connectionId)
        => refereeHub?.Groups.AddToGroupAsync(connectionId, GetGroupId(roomId)) ?? Task.CompletedTask;

    /// <summary>
    /// Unsubscribes a referee connection from a room's referee event group.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="connectionId">The connection ID.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    internal Task UnsubscribeRefereeAsync(long roomId, string connectionId)
        => refereeHub?.Groups.RemoveFromGroupAsync(connectionId, GetGroupId(roomId)) ?? Task.CompletedTask;

    /// <summary>
    /// Collects the room's team membership for referee clients.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <returns>The team membership keyed by user ID, or <see langword="null"/> when no user has a team.</returns>
    private static Dictionary<int, MatchTeam>? CreateRefereeTeams(IRoom room)
    {
        Dictionary<int, MatchTeam>? teams = null;

        foreach (MultiplayerRoomUser user in room.Users)
        {
            if (user.MatchState is not TeamVersusUserState teamVersusUserState)
            {
                continue;
            }

            teams ??= new Dictionary<int, MatchTeam>();
            teams[user.UserID] = (MatchTeam)teamVersusUserState.TeamID;
        }

        return teams;
    }

    /// <summary>
    /// Collects the room's slot assignment for referee clients.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <returns>The occupied slots keyed by user ID, or <see langword="null"/> when the room has no slot array.</returns>
    private static Dictionary<int, byte>? CreateRefereeSlots(IRoom room)
    {
        if (room.MatchState is not StandardMatchRoomState standardRoomState || standardRoomState.Slots == null)
        {
            return null;
        }

        Dictionary<int, byte> slots = new();

        for (int slot = 0; slot < standardRoomState.Slots.Length; slot++)
        {
            if (standardRoomState.Slots[slot] is { } userId)
            {
                slots[userId] = (byte)slot;
            }
        }

        return slots;
    }

    /// <summary>
    /// Sends an event to the room's referee group, when a referee hub is registered.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="send">The callback invoking the referee client event.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private Task PostToRefereeGroupAsync(long roomId, Func<IRefereeHubClient, Task> send)
    {
        IRefereeHubClient? group = refereeHub?.Clients.Group(GetGroupId(roomId));
        return group != null ? send(group) : Task.CompletedTask;
    }

    /// <summary>
    /// Sends an event to a single user's referee connections, when a referee hub is registered.
    /// </summary>
    /// <param name="userId">The user ID.</param>
    /// <param name="send">The callback invoking the referee client event.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private Task PostToRefereeUserAsync(int userId, Func<IRefereeHubClient, Task> send)
    {
        IRefereeHubClient? user = refereeHub?.Clients.User(userId.ToString());
        return user != null ? send(user) : Task.CompletedTask;
    }
}