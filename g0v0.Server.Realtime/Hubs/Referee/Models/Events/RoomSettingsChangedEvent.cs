// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;
using osu.Game.Online.Multiplayer;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Events;

/// <summary>
/// A room's settings have changed.
/// </summary>
public class RoomSettingsChangedEvent
{
    internal RoomSettingsChangedEvent(long roomId, MultiplayerRoomSettings settings)
    {
        RoomId = roomId;
        Name = settings.Name;
        Password = settings.Password;
        Type = (MatchType)settings.MatchType;
        PlaylistItemId = settings.PlaylistItemId;
        MaxParticipants = settings.MaxParticipants;
    }

    /// <summary>
    /// Gets or sets the ID of the room.
    /// </summary>
    [JsonPropertyName("room_id")]
    public long RoomId { get; set; }

    /// <summary>
    /// Gets or sets the new name of the room.
    /// </summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the new password of the room.
    /// </summary>
    [JsonPropertyName("password")]
    public string Password { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the new type of the room.
    /// </summary>
    [JsonPropertyName("type")]
    public MatchType Type { get; set; }

    /// <summary>
    /// Gets or sets the ID of the current playlist item in the room.
    /// </summary>
    [JsonPropertyName("playlist_item_id")]
    public long PlaylistItemId { get; set; }

    /// <inheritdoc cref="Requests.MakeRoomRequest.MaxParticipants"/>
    [JsonPropertyName("max_participants")]
    public byte? MaxParticipants { get; set; }
}