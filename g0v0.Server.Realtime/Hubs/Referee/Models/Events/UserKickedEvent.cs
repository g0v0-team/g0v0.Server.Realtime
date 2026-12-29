// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Events;

/// <summary>
/// A user has been kicked from a refereed room.
/// </summary>
public class UserKickedEvent
{
    /// <summary>
    /// Gets the ID of the room.
    /// </summary>
    [JsonPropertyName("room_id")]
    public required long RoomId { get; init; }

    /// <summary>
    /// Gets the ID of the user who was kicked.
    /// </summary>
    [JsonPropertyName("kicked_user_id")]
    public required long KickedUserId { get; init; }

    /// <summary>
    /// Gets the ID of the user who performed the kick.
    /// </summary>
    [JsonPropertyName("kicking_user_id")]
    public required long KickingUserId { get; init; }
}