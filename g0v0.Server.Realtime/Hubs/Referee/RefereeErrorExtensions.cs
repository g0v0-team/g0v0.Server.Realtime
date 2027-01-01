// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Collections.Frozen;
using Microsoft.AspNetCore.SignalR;

namespace g0v0.Server.Realtime.Hubs.Referee;

internal static class RefereeErrorExtensions
{
    private static readonly FrozenDictionary<RefereeError, string> Messages = new Dictionary<RefereeError, string>
    {
        [RefereeError.NotConnected] = "Not connected.",
        [RefereeError.UserRestricted] = "User is restricted.",
        [RefereeError.NotReferee] = "You are not a referee in the specified room.",
        [RefereeError.CannotJoinRoom] = "You cannot join this room.",
        [RefereeError.RoomNotFound] = "The specified room does not exist.",
        [RefereeError.UserNotInRoom] = "The specified user is not in the room.",
        [RefereeError.BeatmapNotFound] = "The specified beatmap does not exist.",
        [RefereeError.IncorrectMatchType] = "Cannot perform this operation with the current match type.",
        [RefereeError.NoActiveCountdown] = "No active match start countdown.",
        [RefereeError.InvalidRoomState] = "Cannot perform this operation in the current room state.",
        [RefereeError.InvalidRuleset] = "Invalid ruleset.",
        [RefereeError.InvalidBeatmapRulesetCombination] = "Invalid beatmap and ruleset combination.",
        [RefereeError.InvalidMods] = "Invalid mod setting.",
        [RefereeError.AllowedModsInFreestyle] = "Cannot specify allowed mods in freestyle.",
        [RefereeError.PlaylistItemNotFound] = "The specified playlist item does not exist.",
        [RefereeError.CannotTargetSelf] = "Cannot perform this operation on self.",
        [RefereeError.UserBanned] = "User is banned from room.",
        [RefereeError.InvalidRoll] = "Invalid roll. Max must be in [1, 100] range inclusive.",
        [RefereeError.NotHost] = "You are not the host of the room.",
        [RefereeError.UserNotConnected] = "The specified user is not connected to multiplayer.",
    }.ToFrozenDictionary();

    internal static HubException ToException(this RefereeError error)
    {
        string message = Messages[error];
        return new HubException(error == RefereeError.NotConnected ? message : $"Error {(int)error}: {message}");
    }
}