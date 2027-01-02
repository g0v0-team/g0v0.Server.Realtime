// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using g0v0.Server.Common.Configuration;

namespace g0v0.Server.Realtime.Objects.Rooms;

/// <summary>
/// Builds public web links for multiplayer rooms.
/// </summary>
internal static class RoomLinks
{
    /// <summary>
    /// Builds the public match history link for a room.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="config">The general configuration providing the public web URL.</param>
    /// <returns>The absolute match history URL.</returns>
    public static string MatchHistory(long roomId, GeneralConfig config)
    {
        return FormattableString.Invariant($"{config.WebUrl}multiplayer/rooms/{roomId}/events");
    }

    /// <summary>
    /// Builds the chat announcement for a room's match history link.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="config">The general configuration providing the public web URL.</param>
    /// <returns>The announcement text.</returns>
    public static string MatchHistoryMessage(long roomId, GeneralConfig config)
    {
        return $"Match history: {MatchHistory(roomId, config)}";
    }
}
