// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Requests;

/// <summary>
/// Adds a new playlist item.
/// </summary>
public class AddPlaylistItemRequest
{
    /// <summary>
    /// Gets or sets the ruleset of the new playlist item.
    /// </summary>
    [JsonPropertyName("ruleset_id")]
    public int RulesetId { get; set; }

    /// <summary>
    /// Gets or sets the beatmap of the new playlist item.
    /// </summary>
    [JsonPropertyName("beatmap_id")]
    public int BeatmapId { get; set; }

    /// <summary>
    /// Gets or sets the required mods of the new playlist item.
    /// </summary>
    [JsonPropertyName("required_mods")]
    public IEnumerable<RefereeMod> RequiredMods { get; set; } = [];

    /// <summary>
    /// Gets or sets the allowed mods of the new playlist item.
    /// </summary>
    [JsonPropertyName("allowed_mods")]
    public IEnumerable<RefereeMod> AllowedMods { get; set; } = [];

    /// <summary>
    /// Gets or sets a value indicating whether the new item allows freestyle.
    /// </summary>
    [JsonPropertyName("freestyle")]
    public bool Freestyle { get; set; }
}