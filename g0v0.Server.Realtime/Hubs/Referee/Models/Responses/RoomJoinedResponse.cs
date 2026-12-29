// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;
using g0v0.Server.Realtime.Hubs.Referee.Models.Events;
using g0v0.Server.Realtime.Objects.Rooms;
using osu.Game.Online.Multiplayer;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Responses;

/// <summary>
/// Contains information about a room that was just joined.
/// </summary>
public class RoomJoinedResponse
{
    internal RoomJoinedResponse(IRoom room)
    {
        RoomId = room.RoomId;
        ChatChannelId = room.ChannelId;
        Name = room.Settings.Name;
        Password = room.Settings.Password;
        State = MatchState.Create(room);
        Playlist = room.Playlist.Select(item => new PlaylistItem(item)).ToArray();
        Players = room.Users.Where(u => u.Role == MultiplayerRoomUserRole.Player).Select(u => new Player(u)).ToArray();
        Referees = room.Users.Where(u => u.Role == MultiplayerRoomUserRole.Referee).Select(u => new Events.Referee(u)).ToArray();
    }

    /// <summary>
    /// Gets or sets the ID of the room.
    /// </summary>
    [JsonPropertyName("room_id")]
    public long RoomId { get; set; }

    /// <summary>
    /// Gets or sets the ID of the chat channel for the joined multiplayer room.
    /// </summary>
    [JsonPropertyName("chat_channel_id")]
    public int ChatChannelId { get; set; }

    /// <summary>
    /// Gets or sets the name of the room.
    /// </summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the password to the room.
    /// </summary>
    [JsonPropertyName("password")]
    public string Password { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the state of the room.
    /// Includes the <see cref="MatchType"/>, as well as any additional information specific to that match type.
    /// </summary>
    [JsonPropertyName("state")]
    public MatchState State { get; set; } = null!;

    /// <summary>Gets or sets the room playlist.</summary>
    [JsonPropertyName("playlist")]
    public PlaylistItem[] Playlist { get; set; } = [];

    /// <summary>Gets or sets the current players.</summary>
    [JsonPropertyName("players")]
    public Player[] Players { get; set; } = [];

    /// <summary>Gets or sets the joined referees.</summary>
    [JsonPropertyName("referees")]
    public Events.Referee[] Referees { get; set; } = [];
}