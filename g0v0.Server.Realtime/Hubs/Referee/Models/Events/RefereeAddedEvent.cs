// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Events;

/// <summary>
/// A user has been given referee privileges to the room.
/// This does not mean the user has joined the room yet; that is indicated by <see cref="UserJoinedEvent"/>.
/// </summary>
public class RefereeAddedEvent
{
    /// <summary>
    /// Gets or sets the ID of the room.
    /// </summary>
    [JsonPropertyName("room_id")]
    public long RoomId { get; set; }

    /// <summary>
    /// Gets or sets the user ID of the referee.
    /// </summary>
    [JsonPropertyName("user_id")]
    public int UserId { get; set; }
}