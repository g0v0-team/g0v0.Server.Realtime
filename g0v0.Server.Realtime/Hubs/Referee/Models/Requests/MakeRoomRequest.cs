// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Requests;

/// <summary>
/// Makes a new multiplayer room.
/// </summary>
public class MakeRoomRequest
{
    /// <summary>
    /// Gets or sets the ID of the ruleset to play.
    /// </summary>
    [JsonPropertyName("ruleset_id")]
    public int RulesetId { get; set; }

    /// <summary>
    /// Gets or sets the ID of the beatmap to play.
    /// </summary>
    [JsonPropertyName("beatmap_id")]
    public int BeatmapId { get; set; }

    /// <summary>
    /// Gets or sets the name of the room to create.
    /// </summary>
    [JsonPropertyName("name")]
    public string RoomName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the maximum number of players in the room.
    /// <list type="bullet">
    /// <item>If 0 or missing, the room will allow an unlimited number of participants, but will not have enabled player slots.</item>
    /// <item>If in the range [2, 16] inclusive, the room will have the given number of slots to be occupied by participants.</item>
    /// </list>
    /// </summary>
    [JsonPropertyName("max_participants")]
    public byte MaxParticipants { get; set; }
}