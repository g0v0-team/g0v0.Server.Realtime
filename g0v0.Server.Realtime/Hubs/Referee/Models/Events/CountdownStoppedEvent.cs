// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;
using osu.Game.Online.Multiplayer;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Events;

/// <summary>
/// A countdown has stopped in a room.
/// </summary>
public class CountdownStoppedEvent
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
    /// Gets or sets the type of the countdown.
    /// </summary>
    [JsonPropertyName("type")]
    public CountdownType Type { get; set; }

    /// <summary>
    /// Creates a <see cref="CountdownStoppedEvent"/> for the supplied <paramref name="roomId"/> and <paramref name="countdown"/>.
    /// </summary>
    /// <remarks>
    /// Some countdowns should not be conveyed to referee clients.
    /// </remarks>
    internal static CountdownStoppedEvent? Create(long roomId, MultiplayerCountdown countdown)
    {
        CountdownStoppedEvent result = new()
        {
            RoomId = roomId,
            CountdownId = countdown.ID,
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