// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Requests;

/// <summary>
/// Common parameters for playlist item edit requests.
/// </summary>
public abstract class EditPlaylistItemRequestParameters
{
    /// <summary>
    /// Gets or sets the new ruleset of the playlist item.
    /// Pass <see langword="null"/> to keep the previous one.
    /// </summary>
    [JsonPropertyName("ruleset_id")]
    public int? RulesetId { get; set; }

    /// <summary>
    /// Gets or sets the new beatmap of the playlist item.
    /// Pass <see langword="null"/> to keep the previous one.
    /// </summary>
    [JsonPropertyName("beatmap_id")]
    public int? BeatmapId { get; set; }

    /// <summary>
    /// Gets or sets the new required mods of the playlist item.
    /// Pass <see langword="null"/> to keep the previous ones.
    /// If <see cref="RulesetId"/> is also changed in the same request and mods are not given, mods will be reset.
    /// </summary>
    [JsonPropertyName("required_mods")]
    public IEnumerable<RefereeMod>? RequiredMods { get; set; }

    /// <summary>
    /// Gets or sets the new allowed mods of the playlist item.
    /// Pass <see langword="null"/> to keep the previous ones.
    /// If <see cref="RulesetId"/> is also changed in the same request and mods are not given, mods will be reset.
    /// </summary>
    [JsonPropertyName("allowed_mods")]
    public IEnumerable<RefereeMod>? AllowedMods { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the new item allows freestyle.
    /// Pass <see langword="null"/> to keep the previous one.
    /// </summary>
    [JsonPropertyName("freestyle")]
    public bool? Freestyle { get; set; }
}