// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Events;

/// <summary>
/// A user's referee privileges to the room have been revoked.
/// This may be concurrent with a <see cref="UserKickedEvent"/> if the user was joined to the room at the time of revocation.
/// </summary>
public class RefereeRemovedEvent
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