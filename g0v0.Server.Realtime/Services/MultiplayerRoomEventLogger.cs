// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Globalization;
using System.Text.Json;
using g0v0.Server.Common.Database.Models;
using g0v0.Server.Common.Database.Repository;
using osu.Game.Online.Multiplayer;
using osu.Game.Online.Multiplayer.MatchTypes.TeamVersus;
using OsuMatchType = osu.Game.Online.Rooms.MatchType;

namespace g0v0.Server.Realtime.Services;

/// <summary>
/// Persists realtime multiplayer room events (match history) on a best-effort
/// basis. Persistence failures are logged and swallowed so event recording can
/// never break room operations.
/// </summary>
public static class MultiplayerRoomEventLogger
{
    /// <summary>
    /// Records that a room was created.
    /// </summary>
    /// <param name="scopeFactory">The service scope factory.</param>
    /// <param name="logger">The logger used when persistence fails.</param>
    /// <param name="roomId">The room ID.</param>
    /// <param name="userId">The ID of the user who created the room.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static Task RoomCreatedAsync(IServiceScopeFactory scopeFactory, ILogger? logger, long roomId, int userId)
        => LogAsync(scopeFactory, logger, roomId, "room_created", userId: userId);

    /// <summary>
    /// Records that the room was disbanded.
    /// </summary>
    /// <param name="scopeFactory">The service scope factory.</param>
    /// <param name="logger">The logger used when persistence fails.</param>
    /// <param name="roomId">The room ID.</param>
    /// <param name="userId">The ID of the room's last known host, when available.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static Task RoomDisbandedAsync(IServiceScopeFactory scopeFactory, ILogger? logger, long roomId, int? userId)
        => LogAsync(scopeFactory, logger, roomId, "room_disbanded", userId: userId);

    /// <summary>
    /// Records that a user joined the room.
    /// </summary>
    /// <param name="scopeFactory">The service scope factory.</param>
    /// <param name="logger">The logger used when persistence fails.</param>
    /// <param name="roomId">The room ID.</param>
    /// <param name="userId">The ID of the joining user.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static Task PlayerJoinedAsync(IServiceScopeFactory scopeFactory, ILogger? logger, long roomId, int userId)
        => LogAsync(scopeFactory, logger, roomId, "player_joined", userId: userId);

    /// <summary>
    /// Records that a user left the room.
    /// </summary>
    /// <param name="scopeFactory">The service scope factory.</param>
    /// <param name="logger">The logger used when persistence fails.</param>
    /// <param name="roomId">The room ID.</param>
    /// <param name="userId">The ID of the leaving user.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static Task PlayerLeftAsync(IServiceScopeFactory scopeFactory, ILogger? logger, long roomId, int userId)
        => LogAsync(scopeFactory, logger, roomId, "player_left", userId: userId);

    /// <summary>
    /// Records that a user was kicked from the room.
    /// </summary>
    /// <param name="scopeFactory">The service scope factory.</param>
    /// <param name="logger">The logger used when persistence fails.</param>
    /// <param name="roomId">The room ID.</param>
    /// <param name="userId">The ID of the kicked user.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static Task PlayerKickedAsync(IServiceScopeFactory scopeFactory, ILogger? logger, long roomId, int userId)
        => LogAsync(scopeFactory, logger, roomId, "player_kicked", userId: userId);

    /// <summary>
    /// Records that the room host changed.
    /// </summary>
    /// <param name="scopeFactory">The service scope factory.</param>
    /// <param name="logger">The logger used when persistence fails.</param>
    /// <param name="roomId">The room ID.</param>
    /// <param name="userId">The ID of the new host.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static Task HostChangedAsync(IServiceScopeFactory scopeFactory, ILogger? logger, long roomId, int userId)
        => LogAsync(scopeFactory, logger, roomId, "host_changed", userId: userId);

    /// <summary>
    /// Records that gameplay started for a playlist item.
    /// </summary>
    /// <param name="scopeFactory">The service scope factory.</param>
    /// <param name="logger">The logger used when persistence fails.</param>
    /// <param name="roomId">The room ID.</param>
    /// <param name="playlistItemId">The playlist item being played.</param>
    /// <param name="matchType">The room's match type.</param>
    /// <param name="users">The room's users, used to resolve the team of each player.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static Task GameStartedAsync(
        IServiceScopeFactory scopeFactory,
        ILogger? logger,
        long roomId,
        long playlistItemId,
        OsuMatchType matchType,
        IEnumerable<MultiplayerRoomUser> users)
    {
        string detail = BuildGameStartedDetail(matchType, users);
        return LogAsync(scopeFactory, logger, roomId, "game_started", playlistItemId: playlistItemId, eventDetail: detail);
    }

    /// <summary>
    /// Records that gameplay completed because at least one player finished playing.
    /// </summary>
    /// <param name="scopeFactory">The service scope factory.</param>
    /// <param name="logger">The logger used when persistence fails.</param>
    /// <param name="roomId">The room ID.</param>
    /// <param name="playlistItemId">The playlist item that was played.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static Task GameCompletedAsync(IServiceScopeFactory scopeFactory, ILogger? logger, long roomId, long playlistItemId)
        => LogAsync(scopeFactory, logger, roomId, "game_completed", playlistItemId: playlistItemId);

    /// <summary>
    /// Records that gameplay aborted without anyone finishing playing.
    /// </summary>
    /// <param name="scopeFactory">The service scope factory.</param>
    /// <param name="logger">The logger used when persistence fails.</param>
    /// <param name="roomId">The room ID.</param>
    /// <param name="playlistItemId">The playlist item that was aborted.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static Task GameAbortedAsync(IServiceScopeFactory scopeFactory, ILogger? logger, long roomId, long playlistItemId)
        => LogAsync(scopeFactory, logger, roomId, "game_aborted", playlistItemId: playlistItemId);

    /// <summary>
    /// Builds the JSON payload stored on <c>game_started</c> events, matching the
    /// shape the match history consumer expects from osu-web.
    /// </summary>
    /// <param name="matchType">The room's match type.</param>
    /// <param name="users">The room's users.</param>
    /// <returns>The serialized event detail.</returns>
    private static string BuildGameStartedDetail(OsuMatchType matchType, IEnumerable<MultiplayerRoomUser> users)
    {
        Dictionary<string, object?> payload = new(StringComparer.Ordinal)
        {
            ["room_type"] = matchType == OsuMatchType.TeamVersus ? "team_versus" : "head_to_head",
        };

        if (matchType == OsuMatchType.TeamVersus)
        {
            Dictionary<string, string> teams = new(StringComparer.Ordinal);

            foreach (MultiplayerRoomUser user in users)
            {
                switch ((user.MatchState as TeamVersusUserState)?.TeamID)
                {
                    case 0:
                        teams[user.UserID.ToString(CultureInfo.InvariantCulture)] = "red";
                        break;

                    case 1:
                        teams[user.UserID.ToString(CultureInfo.InvariantCulture)] = "blue";
                        break;
                }
            }

            payload["teams"] = teams;
        }

        return JsonSerializer.Serialize(payload);
    }

    /// <summary>
    /// Persists a single event, swallowing and logging any failure.
    /// </summary>
    /// <param name="scopeFactory">The service scope factory.</param>
    /// <param name="logger">The logger used when persistence fails.</param>
    /// <param name="roomId">The room ID.</param>
    /// <param name="eventType">The event type.</param>
    /// <param name="userId">The associated user ID, when applicable.</param>
    /// <param name="playlistItemId">The associated playlist item ID, when applicable.</param>
    /// <param name="eventDetail">The JSON payload, when applicable.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private static async Task LogAsync(
        IServiceScopeFactory scopeFactory,
        ILogger? logger,
        long roomId,
        string eventType,
        int? userId = null,
        long? playlistItemId = null,
        string? eventDetail = null)
    {
        try
        {
            using IServiceScope scope = scopeFactory.CreateScope();
            IMultiplayerEventRepository? repository = scope.ServiceProvider.GetService<IMultiplayerEventRepository>();
            if (repository == null)
            {
                return;
            }

            DateTimeOffset now = DateTimeOffset.UtcNow;
            await repository.AddEvent(new MultiplayerEvent
            {
                RoomId = roomId,
                PlaylistItemId = playlistItemId,
                UserId = userId,
                EventType = eventType,
                EventDetail = eventDetail,
                CreatedAt = now,
                UpdatedAt = now,
            }).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            logger?.LogWarning(
                exception,
                "Failed to record room event {EventType} for room {RoomId}.",
                eventType,
                roomId);
        }
    }
}
