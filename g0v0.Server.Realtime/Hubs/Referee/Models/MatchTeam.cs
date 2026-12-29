// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models;

/// <summary>
/// Enumerates possible teams in rooms.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MatchTeam
{
    /// <summary>The red team.</summary>
    [JsonStringEnumMemberName("red")]
    Red = 0,

    /// <summary>The blue team.</summary>
    [JsonStringEnumMemberName("blue")]
    Blue = 1,
}