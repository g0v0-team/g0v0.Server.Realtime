// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;
using osu.Game.Online.Multiplayer;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Events;

/// <summary>
/// Represents a referee in the room.
/// </summary>
public class Referee
{
    internal Referee(MultiplayerRoomUser user)
    {
        if (user.Role != MultiplayerRoomUserRole.Referee)
        {
            throw new ArgumentException("Unexpected room role.", nameof(user));
        }

        UserId = user.UserID;
    }

    /// <summary>
    /// Gets or sets the ID of the referee.
    /// </summary>
    [JsonPropertyName("user_id")]
    public int UserId { get; set; }
}