// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

namespace g0v0.Server.Realtime.Hubs.Referee;

/// <summary>
/// Referee protocol error numbers. The local connection guard has no wire code.
/// </summary>
internal enum RefereeError
{
    NotConnected = 0,
    UserRestricted = 1,
    NotReferee = 2,
    CannotJoinRoom = 3,
    RoomNotFound = 4,
    UserNotInRoom = 5,
    BeatmapNotFound = 6,
    IncorrectMatchType = 7,
    NoActiveCountdown = 8,
    InvalidRoomState = 9,
    InvalidRuleset = 10,
    InvalidBeatmapRulesetCombination = 11,
    InvalidMods = 12,
    AllowedModsInFreestyle = 13,
    PlaylistItemNotFound = 14,
    CannotTargetSelf = 15,
    UserBanned = 16,
    InvalidRoll = 17,
    NotHost = 18,
    UserNotConnected = 19,
}