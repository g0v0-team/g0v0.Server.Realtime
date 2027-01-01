// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Requests;

/// <summary>
/// Moves a user in the room.
/// </summary>
public class MoveUserRequest
{
    /// <summary>
    /// Gets or sets the ID of the user.
    /// </summary>
    [JsonPropertyName("user_id")]
    public int UserId { get; set; }

    /// <summary>
    /// Gets or sets the slot to move the user to.
    /// Pass <see langword="null"/> to keep previous slot.
    /// Only has effect if slots are active; attempting to specify a non-<see langword="null"/> team in a room without a participant count limit will throw.
    /// </summary>
    /// <seealso cref="MakeRoomRequest.MaxParticipants"/>
    /// <seealso cref="Events.RoomSettingsChangedEvent.MaxParticipants"/>
    [JsonPropertyName("slot")]
    public byte? Slot { get; set; }

    /// <summary>
    /// Gets or sets the team to move the user to.
    /// Pass <see langword="null"/> to keep previous team.
    /// Only has effect in <see cref="MatchType.TeamVersus"/>; attempting to specify a non-<see langword="null"/> team in other match types will throw.
    /// </summary>
    [JsonPropertyName("team")]
    public MatchTeam? Team { get; set; }
}