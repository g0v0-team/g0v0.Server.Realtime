// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Requests;

/// <summary>
/// Changes an existing playlist item.
/// </summary>
public class EditPlaylistItemRequest : EditPlaylistItemRequestParameters
{
    /// <summary>
    /// Gets or sets the ID of the playlist item to change.
    /// </summary>
    [JsonPropertyName("playlist_item_id")]
    public long PlaylistItemId { get; set; }
}