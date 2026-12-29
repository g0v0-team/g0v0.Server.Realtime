// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using g0v0.Server.Common.Authentication;
using g0v0.Server.Common.Database.Repository;
using g0v0.Server.Realtime.Extensions;
using g0v0.Server.Realtime.Hubs.Referee.Models.Requests;
using g0v0.Server.Realtime.Hubs.Referee.Models.Responses;
using g0v0.Server.Realtime.Manager;
using g0v0.Server.Realtime.Objects.Players;
using g0v0.Server.Realtime.Objects.Rooms;
using Microsoft.AspNetCore.SignalR;
using osu.Game.Online.Multiplayer;
using osu.Game.Online.Rooms;
using Beatmap = g0v0.Server.Common.Database.Models.Beatmap;
using MatchType = osu.Game.Online.Rooms.MatchType;

namespace g0v0.Server.Realtime.Hubs.Referee;

/// <summary>
/// JSON tournament control for one or more live multiplayer rooms per connection.
/// </summary>
/// <param name="rooms">The live room registry.</param>
/// <param name="players">The connected players.</param>
/// <param name="users">The user repository.</param>
/// <param name="logger">The hub logger.</param>
[RequireUserId]
[RequireScope("multiplayer.write_manage")]
public sealed partial class RefereeHub(
    RoomManager rooms,
    PlayerManager players,
    IUserRepository users,
    ILogger<RefereeHub> logger) : Hub<IRefereeHubClient>, IRefereeHubServer
{
    private static readonly object JoinedRoomsKey = new();

    private RoomManager Rooms => rooms;

    private int UserId => Context.GetUserId();

    private HashSet<long> JoinedRooms => (HashSet<long>)(Context.Items[JoinedRoomsKey] ?? throw RefereeError.NotConnected.ToException());

    /// <inheritdoc />
    public override async Task OnConnectedAsync()
    {
        _ = Context.GetUserId();
        Context.Items[JoinedRoomsKey] = new HashSet<long>();
        await base.OnConnectedAsync();
    }

    /// <inheritdoc />
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        foreach (long roomId in JoinedRooms)
        {
            try
            {
                if (Rooms.GetRoom(roomId) == null)
                {
                    continue;
                }

                await Rooms.WithRoom(roomId, async room =>
                {
                    // A second referee connection or an in-game membership owns
                    // the same visible user. Only the final departure removes it.
                    if (room.Referees.Disconnect(UserId, Context.ConnectionId)
                        && players.GetPlayer<LazerPlayer>(UserId, "Lazer")?.State.CurrentRoom != roomId
                        && room.Users.Any(u => u.UserID == UserId && u.Role == MultiplayerRoomUserRole.Referee))
                    {
                        await room.LeaveRoom(UserId);
                    }
                });
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to detach referee from room {RoomId}.", roomId);
            }
        }

        await base.OnDisconnectedAsync(exception);
    }

    /// <inheritdoc />
    [Obsolete("Only exposed for testing.")]
    public async Task Ping(string message)
    {
        string? username = await users.GetUsernameByIdAsync(UserId);
        await Clients.Caller.Pong($"Hi {username}! Here's your message back: {message}");
    }

    /// <inheritdoc />
    public async Task<RoomJoinedResponse> MakeRoom(MakeRoomRequest request)
    {
        await EnsureActive(UserId);
        Beatmap beatmap = await GetRefereeBeatmap(request.BeatmapId, request.RulesetId);

        MultiplayerRoom definition = new(0)
        {
            Settings =
            {
                Name = request.RoomName,
                Password = Guid.NewGuid().ToString(),
                MatchType = MatchType.HeadToHead,
                QueueMode = QueueMode.HostOnly,
                AutoSkip = true,
                MaxParticipants = request.MaxParticipants == 0 ? null : request.MaxParticipants,
            },
            Playlist =
            [
                new MultiplayerPlaylistItem
                {
                    OwnerID = UserId,
                    BeatmapID = beatmap.Id,
                    BeatmapChecksum = beatmap.Checksum ?? string.Empty,
                    RulesetID = request.RulesetId,
                    StarRating = beatmap.DifficultyRating,
                    WinCondition = WinCondition.Score,
                },
            ],
        };

        IRoom created = await Rooms.CreateTournamentRoom(definition, UserId);
        return await Rooms.WithRoom(created.RoomId, async room =>
        {
            try
            {
                return await Join(room);
            }
            catch
            {
                await room.Disband();
                throw;
            }
        });
    }

    /// <inheritdoc />
    public async Task<RoomJoinedResponse> JoinRoom(long roomId)
    {
        await EnsureActive(UserId);
        return await Rooms.WithRoom(roomId, Join);
    }

    /// <inheritdoc />
    public Task<ListRoomsResponse> ListRooms()
        => Task.FromResult(new ListRoomsResponse
        {
            RoomIDs = Rooms.GetAllRooms().Where(r => r.Referees.Contains(UserId)).Select(r => r.RoomId).Order().ToArray(),
        });

    /// <inheritdoc />
    public Task CloseRoom(long roomId) => InRoom(roomId, room => room.CloseRoom(UserId));

    /// <inheritdoc />
    public Task InvitePlayer(long roomId, int userId)
        => InRoom(roomId, room => room.BannedUsers.Contains(userId)
            ? throw RefereeError.UserBanned.ToException()
            : players.GetPlayer<LazerPlayer>(userId, "Lazer")?.HasMultiplayerConnection() != true
                ? throw RefereeError.UserNotConnected.ToException()
                : room.InvitePlayer(userId, UserId));

    /// <inheritdoc />
    public Task KickPlayer(long roomId, int userId)
        => InRoom(roomId, room => room.Users.Any(u => u.UserID == userId)
            ? room.KickUser(userId, UserId)
            : throw RefereeError.UserNotInRoom.ToException());

    /// <inheritdoc />
    public Task BanUser(long roomId, int bannedUserId)
        => InRoom(roomId, room => room.BanUserAsync(bannedUserId, UserId));

    /// <inheritdoc />
    public Task AddReferee(long roomId, int targetUserId)
        => InRoom(roomId, async room =>
        {
            EnsureCanManageReferee(room, targetUserId);
            if (room.BannedUsers.Contains(targetUserId))
            {
                throw RefereeError.UserBanned.ToException();
            }

            await EnsureActive(targetUserId);
            if (room.Users.Any(user => user.UserID == targetUserId))
            {
                await room.ChangeUserRole(targetUserId, MultiplayerRoomUserRole.Referee);
            }
            else
            {
                await room.Referees.Grant(targetUserId);
            }
        });

    /// <inheritdoc />
    public Task RemoveReferee(long roomId, int targetUserId)
        => InRoom(roomId, async room =>
        {
            EnsureCanManageReferee(room, targetUserId);
            await room.RemoveReferee(targetUserId, UserId);
        });

    internal static void ConfigureProtocol(HubOptions options) => options.SupportedProtocols = ["json"];

    // Tournament clients use the official ruleset IDs. Gameplay and chat can
    // also use custom rulesets registered with this server.
    private async Task<Beatmap> GetRefereeBeatmap(int beatmapId, int rulesetId)
    {
        if (rulesetId is < 0 or > RoomBase.HighestOfficialRulesetId)
        {
            throw RefereeError.InvalidRuleset.ToException();
        }

        Beatmap beatmap = await Rooms.GetBeatmapAsync(beatmapId)
                          ?? throw RefereeError.BeatmapNotFound.ToException();
        return beatmap.Mode != 0 && rulesetId != beatmap.Mode
            ? throw RefereeError.InvalidBeatmapRulesetCombination.ToException()
            : beatmap;
    }

    private async Task EnsureActive(int userId)
    {
        if (await users.GetByIdAsync(userId) is not { IsActive: true })
        {
            throw RefereeError.UserRestricted.ToException();
        }
    }

    private void EnsureCanManageReferee(IRoom room, int targetUserId)
    {
        if (room.Host?.UserID != UserId)
        {
            throw RefereeError.NotHost.ToException();
        }

        if (targetUserId == UserId)
        {
            throw RefereeError.CannotTargetSelf.ToException();
        }
    }

    private async Task<RoomJoinedResponse> Join(IRoom room)
    {
        if (!room.Referees.Contains(UserId) || room.BannedUsers.Contains(UserId))
        {
            throw RefereeError.NotReferee.ToException();
        }

        MultiplayerRoomUser? existing = room.Users.SingleOrDefault(u => u.UserID == UserId);
        if (existing == null)
        {
            RoomJoinResult result = await room.JoinRoom(UserId, MultiplayerRoomUserRole.Referee);
            if (!result.Success)
            {
                throw RefereeError.CannotJoinRoom.ToException();
            }
        }
        else if (existing.Role != MultiplayerRoomUserRole.Referee)
        {
            throw RefereeError.CannotJoinRoom.ToException();
        }

        try
        {
            RoomJoinedResponse response = new(room);
            await room.Referees.Subscribe(UserId, Context.ConnectionId);
            JoinedRooms.Add(room.RoomId);
            return response;
        }
        catch
        {
            if (existing == null)
            {
                await room.LeaveRoom(UserId);
            }

            throw;
        }
    }

    private Task InRoom(long roomId, Func<IRoom, Task> action)
        => Rooms.WithRoom(roomId, room =>
            room.Referees.IsJoined(UserId, Context.ConnectionId)
            && room.Users.Any(u => u.UserID == UserId && u.Role == MultiplayerRoomUserRole.Referee)
                ? action(room)
                : throw RefereeError.NotReferee.ToException());
}