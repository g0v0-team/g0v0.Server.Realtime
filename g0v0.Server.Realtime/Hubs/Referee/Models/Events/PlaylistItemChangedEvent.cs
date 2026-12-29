// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;
using osu.Game.Online.Rooms;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Events;

/// <summary>
/// A playlist item in a multiplayer room has changed.
/// </summary>
public class PlaylistItemChangedEvent
{
    internal PlaylistItemChangedEvent(long roomId, MultiplayerPlaylistItem item)
    {
        RoomId = roomId;
        PlaylistItem = new PlaylistItem(item);
    }

    /// <summary>
    /// Gets or sets the ID of the room.
    /// </summary>
    [JsonPropertyName("room_id")]
    public long RoomId { get; set; }

    /// <summary>
    /// Gets or sets the playlist item that was changed.
    /// </summary>
    [JsonPropertyName("playlist_item")]
    public PlaylistItem PlaylistItem { get; set; } = null!;
}