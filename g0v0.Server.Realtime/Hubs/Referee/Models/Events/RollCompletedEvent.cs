// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;
using osu.Game.Online.Multiplayer;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Events;

/// <summary>
/// A roll has completed in the room.
/// </summary>
public class RollCompletedEvent
{
    internal RollCompletedEvent(long roomId, RollEvent e)
    {
        RoomId = roomId;
        UserId = e.UserID;
        Max = e.Max;
        Result = e.Result;
    }

    /// <summary>
    /// Gets or sets the ID of the room.
    /// </summary>
    [JsonPropertyName("room_id")]
    public long RoomId { get; set; }

    /// <summary>
    /// Gets or sets the ID of the user who initiated the roll.
    /// </summary>
    [JsonPropertyName("user_id")]
    public int UserId { get; set; }

    /// <summary>
    /// Gets or sets the maximum possible result of the roll. In the range [2, 100] inclusive.
    /// </summary>
    [JsonPropertyName("max")]
    public uint Max { get; set; }

    /// <summary>
    /// Gets or sets the actual result of the roll. In the range [1, <see cref="Max"/>] inclusive.
    /// </summary>
    [JsonPropertyName("result")]
    public uint Result { get; set; }
}