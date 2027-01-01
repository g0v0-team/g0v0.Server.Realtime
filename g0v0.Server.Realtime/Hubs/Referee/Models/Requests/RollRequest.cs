// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Requests;

/// <summary>
/// Initiates a random roll in the room.
/// </summary>
public class RollRequest
{
    /// <summary>
    /// Gets or sets the maximum possible result of the roll. In the range [2, 100] inclusive.
    /// Defaults to 100 if omitted.
    /// </summary>
    [JsonPropertyName("max")]
    public uint? Max { get; set; }
}