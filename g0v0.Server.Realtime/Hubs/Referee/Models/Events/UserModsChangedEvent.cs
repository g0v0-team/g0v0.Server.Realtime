// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Events;

/// <summary>
/// A user has changed their selection of allowed mods.
/// </summary>
public class UserModsChangedEvent
{
    /// <summary>
    /// Gets or sets the ID of the room.
    /// </summary>
    [JsonPropertyName("room_id")]
    public long RoomId { get; set; }

    /// <summary>
    /// Gets or sets the ID of the user.
    /// </summary>
    [JsonPropertyName("user_id")]
    public int UserId { get; set; }

    /// <summary>
    /// Gets or sets the mods selected by the user.
    /// Note that these do NOT contain any mods required by the current playlist item.
    /// </summary>
    [JsonPropertyName("mods")]
    public RefereeMod[] UserMods { get; set; } = [];
}