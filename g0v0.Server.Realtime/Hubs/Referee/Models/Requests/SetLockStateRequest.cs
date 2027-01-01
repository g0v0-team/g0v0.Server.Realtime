// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Requests;

/// <summary>
/// Sets the room's lock state.
/// In a locked room, players cannot change their own teams, but the host and referees can move players between teams.
/// </summary>
public class SetLockStateRequest
{
    /// <summary>
    /// Gets or sets a value indicating whether the room should be locked.
    /// </summary>
    [JsonPropertyName("locked")]
    public bool Locked { get; set; }
}