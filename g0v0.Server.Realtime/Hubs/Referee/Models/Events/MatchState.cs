// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text.Json.Serialization;
using g0v0.Server.Realtime.Hubs.Referee.Models.Requests;
using g0v0.Server.Realtime.Objects.Rooms;
using osu.Game.Online.Multiplayer;

namespace g0v0.Server.Realtime.Hubs.Referee.Models.Events;

/// <summary>
/// Contains the current state of the room.
/// </summary>
public class MatchState
{
    internal MatchState(MatchType type, bool locked, int?[]? slots)
    {
        Type = type;
        Locked = locked;
        Slots = slots;
    }

    /// <summary>
    /// Gets the current match type.
    /// </summary>
    [JsonPropertyName("type")]
    public MatchType Type { get; }

    /// <summary>
    /// Gets a value indicating whether the room is currently locked.
    /// When the room is locked, players cannot change teams themselves, but the host and referees can move them between teams.
    /// </summary>
    [JsonPropertyName("locked")]
    public bool Locked { get; }

    /// <summary>
    /// Gets the current state of slots in the room.
    /// <para>
    /// If the whole array is <see langword="null"/>, then slots are not active in the room
    /// (there is no limit to number of participants).
    /// </para>
    /// <para>
    /// If the array is not <see langword="null"/>:
    /// <list type="bullet">
    /// <item>The length of the array is equal to the number of slots in the room.</item>
    /// <item>If a slot is empty, its corresponding entry in the array will be <see langword="null"/></item>.
    /// <item>If a slot is not empty, its corresponding entry in the array will be the ID of the user occupying it.</item>
    /// </list>
    /// </para>
    /// </summary>
    /// <seealso cref="MakeRoomRequest.MaxParticipants"/>
    /// <seealso cref="RoomSettingsChangedEvent.MaxParticipants"/>
    [JsonPropertyName("slots")]
    public int?[]? Slots { get; }

    internal static MatchState Create(IRoom room)
    {
        StandardMatchRoomState? state = room.MatchState as StandardMatchRoomState;
        return new MatchState((MatchType)room.Settings.MatchType, state?.Locked ?? false, state?.Slots?.ToArray());
    }
}