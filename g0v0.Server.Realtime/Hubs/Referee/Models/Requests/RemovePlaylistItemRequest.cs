// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Requests;

/// <summary>
/// Removes an item from the room playlist.
/// </summary>
public class RemovePlaylistItemRequest
{
    /// <summary>
    /// Gets or sets the ID of the playlist item.
    /// </summary>
    [JsonPropertyName("playlist_item_id")]
    public long PlaylistItemId { get; set; }
}