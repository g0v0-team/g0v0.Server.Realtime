// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using osu.Game.Online.Multiplayer;

namespace g0v0.Server.Realtime.Hubs.Referee.Models;

/// <summary>Maps player state transitions exposed by the referee API.</summary>
internal static class MatchUserStatusExtensions
{
    internal static MatchUserStatus? ToMatchUserStatus(this MultiplayerUserState state) => state switch
    {
        MultiplayerUserState.Idle => MatchUserStatus.Idle,
        MultiplayerUserState.Ready or MultiplayerUserState.WaitingForLoad
            or MultiplayerUserState.Loaded or MultiplayerUserState.ReadyForGameplay => MatchUserStatus.Ready,
        MultiplayerUserState.Playing => MatchUserStatus.Playing,
        MultiplayerUserState.FinishedPlay or MultiplayerUserState.Results => MatchUserStatus.FinishedPlay,
        MultiplayerUserState.Spectating => MatchUserStatus.Spectating,
        _ => null,
    };
}