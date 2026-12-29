// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models;

/// <summary>
/// Enumerates types of countdowns relevant to referees.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CountdownType
{
    /// <summary>
    /// A match will start in the room once this countdown completes.
    /// </summary>
    [JsonStringEnumMemberName("match_start")]
    MatchStart,

    /// <summary>
    /// This instance of the spectator server will shut down once this countdown completes.
    /// </summary>
    [JsonStringEnumMemberName("server_shutting_down")]
    ServerShuttingDown,
}