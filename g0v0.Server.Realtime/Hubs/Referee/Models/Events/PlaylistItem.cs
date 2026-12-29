// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;
using osu.Game.Online.Rooms;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Events;

/// <summary>
/// Represents a playlist item.
/// </summary>
public class PlaylistItem
{
    internal PlaylistItem(MultiplayerPlaylistItem item)
    {
        PlaylistItemId = item.ID;
        RulesetId = item.RulesetID;
        BeatmapId = item.BeatmapID;
        RequiredMods = item.RequiredMods.Select(RefereeMod.FromAPIMod).ToArray();
        AllowedMods = item.AllowedMods.Select(RefereeMod.FromAPIMod).ToArray();
        Freestyle = item.Freestyle;
        WasPlayed = item.Expired;
        Order = item.PlaylistOrder;
    }

    /// <summary>
    /// Gets or sets the ID of the playlist item.
    /// </summary>
    [JsonPropertyName("id")]
    public long PlaylistItemId { get; set; }

    /// <summary>
    /// Gets or sets the ID of the ruleset of the playlist item.
    /// </summary>
    [JsonPropertyName("ruleset_id")]
    public int RulesetId { get; set; }

    /// <summary>
    /// Gets or sets the ID of the beatmap of the playlist item.
    /// </summary>
    [JsonPropertyName("beatmap_id")]
    public int BeatmapId { get; set; }

    /// <summary>
    /// Gets or sets the mods required by this playlist item.
    /// </summary>
    [JsonPropertyName("required_mods")]
    public RefereeMod[] RequiredMods { get; set; } = [];

    /// <summary>
    /// Gets or sets the mods allowed for player selection by this playlist item.
    /// </summary>
    [JsonPropertyName("allowed_mods")]
    public RefereeMod[] AllowedMods { get; set; } = [];

    /// <summary>
    /// Gets or sets a value indicating whether this playlist item permits players to freestyle.
    /// </summary>
    [JsonPropertyName("freestyle")]
    public bool Freestyle { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether this playlist item has already been played.
    /// </summary>
    [JsonPropertyName("was_played")]
    public bool WasPlayed { get; set; }

    /// <summary>
    /// Gets or sets the order of this item in the room's playlist.
    /// Lower is earlier.
    /// </summary>
    [JsonPropertyName("order")]
    public int Order { get; set; }
}