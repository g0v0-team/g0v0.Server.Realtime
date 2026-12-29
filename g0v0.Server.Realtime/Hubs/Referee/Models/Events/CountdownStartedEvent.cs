// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;
using osu.Game.Online.Multiplayer;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Events;

/// <summary>
/// A countdown has started in a room.
/// </summary>
public class CountdownStartedEvent
{
    /// <summary>
    /// Gets or sets the ID of the room.
    /// </summary>
    [JsonPropertyName("room_id")]
    public long RoomId { get; set; }

    /// <summary>
    /// Gets or sets the ID of the countdown.
    /// </summary>
    [JsonPropertyName("countdown_id")]
    public long CountdownId { get; set; }

    /// <summary>
    /// Gets or sets number of seconds (fractional) until the completion of the countdown.
    /// </summary>
    [JsonPropertyName("seconds")]
    public double Seconds { get; set; }

    /// <summary>
    /// Gets or sets the type of the countdown.
    /// </summary>
    [JsonPropertyName("type")]
    public CountdownType Type { get; set; }

    /// <summary>
    /// Creates a <see cref="CountdownStartedEvent"/> for the supplied <paramref name="roomId"/> and <paramref name="countdown"/>.
    /// </summary>
    /// <remarks>
    /// Some countdowns should not be conveyed to referee clients.
    /// </remarks>
    internal static CountdownStartedEvent? Create(long roomId, MultiplayerCountdown countdown)
    {
        CountdownStartedEvent result = new()
        {
            RoomId = roomId,
            CountdownId = countdown.ID,
            Seconds = countdown.TimeRemaining.TotalSeconds
        };

        switch (countdown)
        {
            case MatchStartCountdown:
                result.Type = CountdownType.MatchStart;
                return result;

            case ServerShuttingDownCountdown:
                result.Type = CountdownType.ServerShuttingDown;
                return result;

            default:
                return null;
        }
    }
}