// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models;

/// <summary>
/// Enumerates user statuses exposed to referees.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MatchUserStatus
{
    /// <summary>
    /// The player is idle in the lobby.
    /// </summary>
    [JsonStringEnumMemberName("idle")]
    Idle,

    /// <summary>
    /// The player is in the lobby, readied up for gameplay.
    /// </summary>
    [JsonStringEnumMemberName("ready")]
    Ready,

    /// <summary>
    /// The user is in gameplay.
    /// </summary>
    [JsonStringEnumMemberName("playing")]
    Playing,

    /// <summary>
    /// The user has finished gameplay.
    /// </summary>
    [JsonStringEnumMemberName("finished_play")]
    FinishedPlay,

    /// <summary>
    /// The user is either actively spectating gameplay or waiting for gameplay to start in order to spectate it.
    /// </summary>
    [JsonStringEnumMemberName("spectating")]
    Spectating
}