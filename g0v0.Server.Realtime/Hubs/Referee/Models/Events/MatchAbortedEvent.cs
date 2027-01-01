// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Events;

/// <summary>
/// A game in a multiplayer room has been aborted mid-gameplay.
/// </summary>
public class MatchAbortedEvent
{
    /// <summary>
    /// Gets the ID of the room.
    /// </summary>
    [JsonPropertyName("room_id")]
    public long RoomId { get; init; }

    /// <summary>
    /// Gets the ID of the playlist item which was being played.
    /// </summary>
    [JsonPropertyName("playlist_item_id")]
    public long PlaylistItemId { get; init; }
}