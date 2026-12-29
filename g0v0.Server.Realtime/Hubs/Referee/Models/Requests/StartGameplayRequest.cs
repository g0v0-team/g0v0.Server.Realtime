// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Requests;

/// <summary>
/// Starts gameplay now or in the immediate future.
/// </summary>
public class StartGameplayRequest
{
    /// <summary>
    /// Gets or sets amount of seconds to count down before starting gameplay.
    /// If <see langword="null"/>, gameplay will be started immediately.
    /// </summary>
    [JsonPropertyName("countdown")]
    public int? Countdown { get; set; }
}