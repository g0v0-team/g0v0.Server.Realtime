// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Events;

/// <summary>
/// A user has changed the selected style for the current playlist item.
/// Only applicable when the playlist item in question supports freestyle.
/// </summary>
public class UserStyleChangedEvent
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
    /// Gets or sets the ID of the beatmap difficulty selected by the user.
    /// </summary>
    [JsonPropertyName("beatmap_id")]
    public int? BeatmapId { get; set; }

    /// <summary>
    /// Gets or sets the ID of the ruleset selected by the user.
    /// </summary>
    [JsonPropertyName("ruleset_id")]
    public int? RulesetId { get; set; }
}