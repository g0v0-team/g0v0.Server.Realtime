// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models;

/// <summary>
/// Enumerates possible types of refereed matches.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MatchType
{
    /// <summary>
    /// Players compete one against another.
    /// </summary>
    [JsonStringEnumMemberName("head_to_head")]
    HeadToHead = osu.Game.Online.Rooms.MatchType.HeadToHead,

    /// <summary>
    /// Players are grouped in two teams which compete against each other.
    /// Users' total scores are tallied together to obtain a team total.
    /// </summary>
    [JsonStringEnumMemberName("team_versus")]
    TeamVersus = osu.Game.Online.Rooms.MatchType.TeamVersus,
}