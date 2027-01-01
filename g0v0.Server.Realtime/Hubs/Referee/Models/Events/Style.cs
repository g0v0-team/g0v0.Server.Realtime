// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Events;

/// <summary>The personal beatmap and ruleset overrides.</summary>
public class Style
{
    /// <summary>
    /// Gets or sets the ID of the ruleset selected by the user.
    /// </summary>
    [JsonPropertyName("ruleset_id")]
    public int? RulesetId { get; set; }

    /// <summary>
    /// Gets or sets the ID of the beatmap difficulty selected by the user.
    /// </summary>
    [JsonPropertyName("beatmap_id")]
    public int? BeatmapId { get; set; }
}