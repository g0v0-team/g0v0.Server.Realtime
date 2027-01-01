// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using g0v0.Server.Realtime.Hubs.Referee.Models.Events;

namespace g0v0.Server.Realtime.Hubs.Referee;

/// <summary>
/// Defines all messages that a server can send to the client.
/// </summary>
public interface IRefereeHubClient
{
    /// <summary>
    /// A response to <see cref="IRefereeHubServer.Ping"/>.
    /// Used to test bidirectional connection.
    /// </summary>
    /// <param name="message">The message to echo.</param>
    /// <returns>A task that completes when the operation finishes.</returns>
    [Obsolete("Only exposed for testing purposes, will be removed when API reaches maturity. Do not use.")]
    Task Pong(string message);

    /// <summary>
    /// A user has joined a refereed room.
    /// </summary>
    /// <param name="info">The event payload.</param>
    /// <returns>A task that completes when the operation finishes.</returns>
    Task UserJoined(UserJoinedEvent info);

    /// <summary>
    /// A user has left a refereed room.
    /// </summary>
    /// <param name="info">The event payload.</param>
    /// <returns>A task that completes when the operation finishes.</returns>
    Task UserLeft(UserLeftEvent info);

    /// <summary>
    /// A user has been kicked from a refereed room.
    /// </summary>
    /// <param name="info">The event payload.</param>
    /// <returns>A task that completes when the operation finishes.</returns>
    Task UserKicked(UserKickedEvent info);

    /// <summary>
    /// A user has been banned from a refereed room.
    /// </summary>
    /// <param name="info">The event payload.</param>
    /// <returns>A task that completes when the operation finishes.</returns>
    Task UserBanned(UserBannedEvent info);

    /// <summary>
    /// A user has been given referee privileges to the room.
    /// This does not mean the user has joined the room yet; that is indicated by <see cref="UserJoined"/>.
    /// </summary>
    /// <param name="info">The event payload.</param>
    /// <returns>A task that completes when the operation finishes.</returns>
    Task RefereeAdded(RefereeAddedEvent info);

    /// <summary>
    /// A user's referee privileges to the room have been revoked.
    /// This may be concurrent with a <see cref="UserKickedEvent"/> if the user was joined to the room at the time of revocation.
    /// </summary>
    /// <param name="info">The event payload.</param>
    /// <returns>A task that completes when the operation finishes.</returns>
    Task RefereeRemoved(RefereeRemovedEvent info);

    /// <summary>
    /// A user has been invited to referee a room.
    /// Only sent directly to the user who the invite is intended for.
    /// </summary>
    /// <param name="info">The event payload.</param>
    /// <returns>A task that completes when the operation finishes.</returns>
    Task RefereeInvited(RefereeInvitedEvent info);

    /// <summary>
    /// A room's settings have changed.
    /// </summary>
    /// <param name="info">The event payload.</param>
    /// <returns>A task that completes when the operation finishes.</returns>
    Task RoomSettingsChanged(RoomSettingsChangedEvent info);

    /// <summary>
    /// A room's specific <see cref="Models.MatchType"/>-related state has changed.
    /// </summary>
    /// <param name="info">The event payload.</param>
    /// <returns>A task that completes when the operation finishes.</returns>
    Task MatchStateChanged(MatchStateChangedEvent info);

    /// <summary>
    /// A playlist item has been added to a room.
    /// </summary>
    /// <param name="info">The event payload.</param>
    /// <returns>A task that completes when the operation finishes.</returns>
    Task PlaylistItemAdded(PlaylistItemAddedEvent info);

    /// <summary>
    /// A playlist item in a room has changed.
    /// </summary>
    /// <param name="info">The event payload.</param>
    /// <returns>A task that completes when the operation finishes.</returns>
    Task PlaylistItemChanged(PlaylistItemChangedEvent info);

    /// <summary>
    /// A playlist item has been removed from a room.
    /// </summary>
    /// <param name="info">The event payload.</param>
    /// <returns>A task that completes when the operation finishes.</returns>
    Task PlaylistItemRemoved(PlaylistItemRemovedEvent info);

    /// <summary>
    /// A roll has completed in the room.
    /// </summary>
    /// <param name="info">The event payload.</param>
    /// <returns>A task that completes when the operation finishes.</returns>
    Task RollCompleted(RollCompletedEvent info);

    /// <summary>
    /// A user's status in a room has changed.
    /// </summary>
    /// <param name="info">The event payload.</param>
    /// <returns>A task that completes when the operation finishes.</returns>
    Task UserStatusChanged(UserStatusChangedEvent info);

    /// <summary>
    /// A user's selected free mods in a room have changed.
    /// </summary>
    /// <param name="info">The event payload.</param>
    /// <returns>A task that completes when the operation finishes.</returns>
    Task UserModsChanged(UserModsChangedEvent info);

    /// <summary>
    /// A user's selected style in a room has changed.
    /// </summary>
    /// <param name="info">The event payload.</param>
    /// <returns>A task that completes when the operation finishes.</returns>
    Task UserStyleChanged(UserStyleChangedEvent info);

    /// <summary>
    /// A user's team in a room has changed.
    /// </summary>
    /// <param name="info">The event payload.</param>
    /// <returns>A task that completes when the operation finishes.</returns>
    Task UserTeamChanged(UserTeamChangedEvent info);

    /// <summary>
    /// A countdown in a room has started.
    /// </summary>
    /// <param name="info">The event payload.</param>
    /// <returns>A task that completes when the operation finishes.</returns>
    Task CountdownStarted(CountdownStartedEvent info);

    /// <summary>
    /// A countdown in a room has stopped.
    /// </summary>
    /// <param name="info">The event payload.</param>
    /// <returns>A task that completes when the operation finishes.</returns>
    Task CountdownStopped(CountdownStoppedEvent info);

    /// <summary>
    /// A match in a room has started.
    /// </summary>
    /// <param name="info">The event payload.</param>
    /// <returns>A task that completes when the operation finishes.</returns>
    Task MatchStarted(MatchStartedEvent info);

    /// <summary>
    /// A match in a room has been aborted.
    /// </summary>
    /// <param name="info">The event payload.</param>
    /// <returns>A task that completes when the operation finishes.</returns>
    Task MatchAborted(MatchAbortedEvent info);

    /// <summary>
    /// A match in a room has completed.
    /// </summary>
    /// <param name="info">The event payload.</param>
    /// <returns>A task that completes when the operation finishes.</returns>
    Task MatchCompleted(MatchCompletedEvent info);
}