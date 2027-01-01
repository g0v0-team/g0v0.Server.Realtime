// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Events;

/// <summary>
/// A user has joined a refereed room.
/// </summary>
public class UserJoinedEvent
{
    /// <summary>
    /// Gets the ID of the room.
    /// </summary>
    [JsonPropertyName("room_id")]
    public required long RoomId { get; init; }

    /// <summary>
    /// Gets the ID of the user who joined.
    /// </summary>
    [JsonPropertyName("user_id")]
    public required long UserId { get; init; }
}