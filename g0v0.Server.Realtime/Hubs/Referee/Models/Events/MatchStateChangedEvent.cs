// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Events;

/// <summary>
/// The room's <see cref="MatchType"/>-related state has changed.
/// </summary>
public class MatchStateChangedEvent
{
    /// <summary>
    /// Gets or sets the ID of the room.
    /// </summary>
    [JsonPropertyName("room_id")]
    public long RoomId { get; set; }

    /// <summary>
    /// Gets or sets the updated state of the room.
    /// </summary>
    [JsonPropertyName("state")]
    public MatchState State { get; set; } = null!;
}