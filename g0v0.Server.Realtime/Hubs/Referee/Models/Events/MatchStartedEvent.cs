// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Events;

/// <summary>
/// A game has started in a multiplayer room.
/// </summary>
public class MatchStartedEvent
{
    /// <summary>
    /// Gets the ID of the room.
    /// </summary>
    [JsonPropertyName("room_id")]
    public long RoomId { get; init; }

    /// <summary>
    /// Gets the ID of the playlist item.
    /// </summary>
    [JsonPropertyName("playlist_item_id")]
    public long PlaylistItemId { get; init; }

    /// <summary>
    /// Gets the type of match.
    /// </summary>
    [JsonPropertyName("type")]
    public MatchType MatchType { get; init; }

    /// <summary>
    /// Gets mapping containing team membership of players in the room.
    /// Keys are user IDs, values are their <see cref="MatchTeam"/>s.
    /// Only applicable in <see cref="Models.MatchType.TeamVersus"/>.
    /// </summary>
    [JsonPropertyName("teams")]
    public IReadOnlyDictionary<int, MatchTeam>? Teams { get; init; }

    /// <summary>
    /// Gets the current state of slots in the room.
    /// Keys are user IDs, values are the indices of the slots taken by those users.
    /// Only applicable if a participant count limit is active.
    /// </summary>
    /// <seealso cref="MatchState.Slots"/>
    [JsonPropertyName("slots")]
    public IReadOnlyDictionary<int, byte>? Slots { get; init; }
}