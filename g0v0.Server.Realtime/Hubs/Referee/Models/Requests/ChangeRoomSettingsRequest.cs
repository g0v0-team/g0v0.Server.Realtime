// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Requests;

/// <summary>
/// Changes a room's settings.
/// </summary>
public class ChangeRoomSettingsRequest
{
    /// <summary>
    /// Gets or sets the new name of the room.
    /// Pass <see langword="null"/> to keep the previous one.
    /// </summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    /// <summary>
    /// Gets or sets the new password to the room.
    /// Pass <see langword="null"/> to keep the previous one.
    /// Pass empty string to set no password.
    /// </summary>
    [JsonPropertyName("password")]
    public string? Password { get; set; }

    /// <summary>
    /// Gets or sets the new match type.
    /// Pass <see langword="null"/> to keep the previous one.
    /// </summary>
    [JsonPropertyName("type")]
    public MatchType? MatchType { get; set; }

    // Upstream promises 128 slots here and 256 at creation. Only 16 made it through qualifiers.

    /// <summary>
    /// Gets or sets the new maximum number of participants.
    /// Pass <see langword="null"/> to keep the previous one.
    /// Pass 0 to remove the limit.
    /// Pass a value in the range [2, 16] to set the new limit.
    /// </summary>
    /// <seealso cref="MakeRoomRequest.MaxParticipants"/>
    [JsonPropertyName("max_participants")]
    public byte? MaxParticipants { get; set; }
}