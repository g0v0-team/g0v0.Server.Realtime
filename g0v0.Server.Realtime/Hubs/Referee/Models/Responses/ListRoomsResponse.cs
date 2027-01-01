// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Responses;

/// <summary>
/// Contains the list of all rooms that the caller is a referee in.
/// </summary>
public class ListRoomsResponse
{
    /// <summary>
    /// Gets or sets the list of IDs of rooms in which the caller is a referee.
    /// </summary>
    [JsonPropertyName("room_ids")]
    public IEnumerable<long> RoomIDs { get; set; } = [];
}