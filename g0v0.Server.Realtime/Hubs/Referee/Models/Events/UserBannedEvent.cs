// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Events;

/// <summary>
/// A user has been banned from a refereed room.
/// </summary>
public class UserBannedEvent
{
    /// <summary>
    /// Gets the ID of the room.
    /// </summary>
    [JsonPropertyName("room_id")]
    public required long RoomId { get; init; }

    /// <summary>
    /// Gets the ID of the user who was banned.
    /// </summary>
    [JsonPropertyName("banned_user_id")]
    public required long BannedUserId { get; init; }

    /// <summary>
    /// Gets the ID of the user who performed the ban.
    /// </summary>
    [JsonPropertyName("banning_user_id")]
    public required long BanningUserId { get; init; }
}