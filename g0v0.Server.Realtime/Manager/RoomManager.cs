// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Collections.Concurrent;
using g0v0.Server.Common.Communication;
using g0v0.Server.Common.Configuration;
using g0v0.Server.Common.Database.Models;
using g0v0.Server.Common.Database.Repository;
using g0v0.Server.Common.Fetching;
using g0v0.Server.Common.Multiplayer;
using g0v0.Server.Realtime.Extensions;
using g0v0.Server.Realtime.Notifications;
using g0v0.Server.Realtime.Notifications.Bot;
using g0v0.Server.Realtime.Objects.Rooms;
using osu.Game.Online.Multiplayer;
using OsuMatchType = osu.Game.Online.Rooms.MatchType;

namespace g0v0.Server.Realtime.Manager;

/// <summary>
/// Tracks active multiplayer rooms and provides thread-safe access to them.
/// </summary>
public class RoomManager(
    ILogger<RoomManager> logger,
    IServiceScopeFactory scopeFactory,
    IRoomFacade roomFacade)
{
    private readonly ConcurrentDictionary<long, IRoom> _rooms = new();
    private readonly Dictionary<int, int> _pendingTournaments = new();
    private readonly Lock _creationLock = new();

    /// <summary>
    /// Gets or sets the callback invoked after a room is registered or reloaded.
    /// </summary>
    /// <remarks>
    /// The callback is awaited before the room is returned to its creator, so
    /// server-wide room state (such as a scheduled shutdown countdown) is part
    /// of the initial room snapshot.
    /// </remarks>
    public Func<IRoom, Task>? RoomAdded { get; set; }

    /// <summary>
    /// Gets the room with the given ID.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <returns>The room, or <see langword="null"/> if not found.</returns>
    public IRoom? GetRoom(long roomId)
    {
        return _rooms.GetValueOrDefault(roomId);
    }

    /// <summary>
    /// Registers a room in the manager and wires its disband callback.
    /// </summary>
    /// <param name="room">The room to register.</param>
    public void AddRoom(IRoom room)
    {
        if (room is RoomBase roomBase)
        {
            roomBase.OnDisbanded = () =>
            {
                RemoveRoom(roomBase.RoomId);
                return Task.CompletedTask;
            };

            roomBase.OnMatchTypeChanged = newType => ChangeMatchTypeLocked(roomBase, newType);
        }

        _rooms[room.RoomId] = room;
    }

    /// <summary>
    /// Removes a room from the manager.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    public void RemoveRoom(long roomId)
    {
        // Disbanding is handled by room itself.
        _rooms.TryRemove(roomId, out _);
    }

    /// <summary>
    /// Creates a new multiplayer room of the given match type and registers it.
    /// </summary>
    /// <param name="room">The room details from the client.</param>
    /// <param name="hostUserId">The user ID of the room host.</param>
    /// <param name="tournamentMode">Whether the room is a tournament room.</param>
    /// <returns>The created room.</returns>
    /// <exception cref="InvalidStateException">The match type is not supported.</exception>
    public async Task<IRoom> CreateRoom(
        MultiplayerRoom room,
        int hostUserId,
        bool tournamentMode = false)
    {
        IRoom created = await PrepareRoom(room, hostUserId, tournamentMode);
        AddRoom(created);
        await NotifyRoomAddedAsync(created).ConfigureAwait(false);
        await LogRoomCreatedAsync(created, hostUserId);
        return created;
    }

    /// <summary>
    /// Retrieves the room with the given ID, or loads it from the database when
    /// it is not currently active.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <returns>The room, or <see langword="null"/> if it does not exist.</returns>
    public async Task<IRoom?> GetOrLoadRoom(long roomId)
    {
        if (_rooms.TryGetValue(roomId, out IRoom? existing))
        {
            return existing;
        }

        using IServiceScope scope = scopeFactory.CreateScope();
        IRoomRepository roomRepository = scope.ServiceProvider.GetRequiredService<IRoomRepository>();
        Room? dbRoom = await roomRepository.GetRoom(roomId, ServerIdentify.Realtime);

        if (dbRoom == null)
        {
            return null;
        }

        // Rooms whose end date has passed are considered destroyed and are not
        // reloaded. A future end date (e.g. an empty tournament room awaiting
        // destruction) is loaded and the end date is cleared so it can be joined
        // again.
        if (dbRoom.EndsAt != null && dbRoom.EndsAt.Value.UtcDateTime < DateTime.UtcNow)
        {
            return null;
        }

        if (dbRoom.EndsAt != null)
        {
            await roomRepository.SetRoomEndDate(roomId, endDate: null);
        }

        IRoom roomInstance = CreateRoomInstance(dbRoom, dbRoom.Type);

        await ((RoomBase)roomInstance).InitializeMatchState();

        if (roomInstance.ChannelId == 0)
        {
            roomInstance.ChannelId = await EnsureRoomChannelAsync(dbRoom);
        }

        AddRoom(roomInstance);
        await NotifyRoomAddedAsync(roomInstance).ConfigureAwait(false);
        logger.LogInformation("Loaded room {RoomId} from database.", roomInstance.RoomId);

        return roomInstance;
    }

    /// <summary>
    /// Changes the match type of an existing room, swapping its implementation
    /// instance while keeping the same room ID and settings. The database record
    /// is updated in place (only the type field changes); the old instance is
    /// destroyed and replaced by a new one of the target type.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <param name="newType">The new match type.</param>
    /// <returns>The new room instance.</returns>
    /// <exception cref="InvalidStateException">The room does not exist or the match type is unsupported.</exception>
    public Task<IRoom> ChangeMatchType(long roomId, OsuMatchType newType)
        => WithRoom(roomId, room => ChangeMatchTypeLocked((RoomBase)room, newType));

    /// <summary>
    /// Gets all currently active rooms.
    /// </summary>
    /// <returns>All currently active rooms.</returns>
    public IEnumerable<IRoom> GetAllRooms() => _rooms.Values.ToArray();

    /// <summary>
    /// Determines whether a room should receive the automatic match history link announcement.
    /// </summary>
    /// <param name="room">The persisted room.</param>
    /// <param name="matchType">The room's match type.</param>
    /// <returns><see langword="true"/> only for regular realtime multiplayer rooms.</returns>
    internal static bool ShouldAnnounceRoomLink(Room room, OsuMatchType matchType)
    {
        return room.Category == G0V0RoomCategory.Realtime
               && matchType is OsuMatchType.HeadToHead or OsuMatchType.TeamVersus;
    }

    internal Task WithRoom(long roomId, Func<IRoom, Task> action)
        => WithRoom(roomId, async room =>
        {
            await action(room);
            return true;
        });

    internal async Task<T> WithRoom<T>(long roomId, Func<IRoom, Task<T>> action)
    {
        // A queued command may have been waiting while a settings change
        // replaced the match implementation. Never mutate the retired room.
        while (true)
        {
            IRoom room = GetRoom(roomId) ?? throw new InvalidStateException("Room not found.");
            await room.RoomLock.WaitAsync();

            try
            {
                if (GetRoom(roomId) == room)
                {
                    return await action(room);
                }
            }
            finally
            {
                room.RoomLock.Release();
            }
        }
    }

    // The quota check and publication must be atomic across !mp and all referee connections.
    internal async Task<IRoom> CreateTournamentRoom(MultiplayerRoom room, int hostUserId)
    {
        if (string.IsNullOrWhiteSpace(room.Settings.Name) || room.Settings.Name.Length > RoomBase.MaxNameLength)
        {
            throw new InvalidStateException("Invalid room name.");
        }

        if (room.Settings.MaxParticipants is < 2 or > RoomBase.MaxParticipantsLimit)
        {
            throw new InvalidStateException($"Max participants must be between 2 and {RoomBase.MaxParticipantsLimit}.");
        }

        lock (_creationLock)
        {
            int limit = (roomFacade.ConfigManager?.Get<RealtimeConfig>() ?? new RealtimeConfig()).MaxActiveTournamentRooms;
            int pending = _pendingTournaments.GetValueOrDefault(hostUserId);

            if (pending + _rooms.Values.Count(r => r.TournamentMode && r.HostUserId == hostUserId) >= limit)
            {
                throw new InvalidStateException("You've reached the maximum active tournament rooms limit.");
            }

            _pendingTournaments[hostUserId] = pending + 1;
        }

        IRoom created;

        try
        {
            created = await PrepareRoom(room, hostUserId, tournamentMode: true);
        }
        catch
        {
            lock (_creationLock)
            {
                ReleaseTournamentReservation(hostUserId);
            }

            throw;
        }

        // Quota checks must see either the reservation or the registered room.
        lock (_creationLock)
        {
            ReleaseTournamentReservation(hostUserId);
            AddRoom(created);
        }

        await NotifyRoomAddedAsync(created).ConfigureAwait(false);
        await LogRoomCreatedAsync(created, hostUserId);
        return created;
    }

    internal async Task<Beatmap?> GetBeatmapAsync(int beatmapId, IServiceScopeFactory? lookupScope = null)
    {
        using IServiceScope scope = (lookupScope ?? scopeFactory).CreateScope();
        IBeatmapRepository? repository = scope.ServiceProvider.GetService<IBeatmapRepository>();

        if (repository == null || beatmapId <= 0)
        {
            return null;
        }

        IFetcher? fetcher = scope.ServiceProvider.GetService<IFetcher>();

        try
        {
            return fetcher == null
                ? await repository.GetByIdAsync(beatmapId)
                : await repository.GetOrFetchByIdAsync(beatmapId, fetcher);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not fetch beatmap {BeatmapId}.", beatmapId);
            return null;
        }
    }

    private void ReleaseTournamentReservation(int hostUserId)
    {
        if (--_pendingTournaments[hostUserId] == 0)
        {
            _pendingTournaments.Remove(hostUserId);
        }
    }

    private async Task LogRoomCreatedAsync(IRoom room, int hostUserId)
    {
        await MultiplayerRoomEventLogger.RoomCreatedAsync(scopeFactory, logger, room.RoomId, hostUserId);
        logger.LogInformation(
            "Created room {RoomId} of type {MatchType} hosted by {HostUserId}.",
            room.RoomId,
            room.Settings.MatchType,
            hostUserId);
    }

    private async Task<IRoom> PrepareRoom(MultiplayerRoom room, int hostUserId, bool tournamentMode)
    {
        using IServiceScope scope = scopeFactory.CreateScope();
        IRoomRepository roomRepository = scope.ServiceProvider.GetRequiredService<IRoomRepository>();

        if (!Enum.IsDefined(room.Settings.QueueMode))
        {
            throw new InvalidStateException("Invalid queue mode selected.");
        }

        // Validate the playlist items' mods before persisting the room.
        if (roomFacade.RulesetManager != null)
        {
            foreach (osu.Game.Online.Rooms.MultiplayerPlaylistItem item in room.Playlist)
            {
                if (item.Freestyle && item.AllowedMods.Any())
                {
                    throw new InvalidStateException("Cannot enqueue freestyle item with mods.");
                }

                item.EnsureModsValid(roomFacade.RulesetManager);
            }
        }

        Room dbRoom = await roomRepository.CreateRoom(room, hostUserId, ServerIdentify.Realtime, G0V0RoomCategory.Realtime, tournamentMode);

        IRoom roomInstance;

        try
        {
            roomInstance = CreateRoomInstance(dbRoom, room.Settings.MatchType);

            // Initialise the match-type specific state.
            await ((RoomBase)roomInstance).InitializeMatchState();
        }
        catch
        {
            // Clean up the orphaned database room so failed creations do not leak.
            await roomRepository.DeleteRoom(dbRoom.Id);
            throw;
        }

        roomInstance.ChannelId = await EnsureRoomChannelAsync(dbRoom);

        if (tournamentMode)
        {
            await roomInstance.Referees.Grant(hostUserId, notify: false);
        }

        if (ShouldAnnounceRoomLink(dbRoom, room.Settings.MatchType))
        {
            await AnnounceRoomLinkAsync(roomInstance, scope.ServiceProvider).ConfigureAwait(false);
        }

        return roomInstance;
    }

    /// <summary>
    /// Posts the match history link into the room channel as a BanchoBot message.
    /// </summary>
    /// <param name="room">The created room.</param>
    /// <param name="services">The service provider used to resolve configuration.</param>
    /// <returns>A task representing the announcement attempt.</returns>
    private async Task AnnounceRoomLinkAsync(IRoom room, IServiceProvider services)
    {
        INotificationServer? notificationServer = roomFacade.NotificationServer;

        if (notificationServer == null || room.ChannelId <= 0)
        {
            return;
        }

        GeneralConfig generalConfig = services.GetService<ConfigManager>()?.TryGet<GeneralConfig>() ?? new GeneralConfig();
        string message = RoomLinks.MatchHistoryMessage(room.RoomId, generalConfig);

        try
        {
            await notificationServer.SendMessage(room.ChannelId, IBanchoBot.BanchoBotId, message, isAction: false).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Could not announce the match history link for room {RoomId}.", room.RoomId);
        }
    }

    private async Task<IRoom> ChangeMatchTypeLocked(RoomBase oldRoom, OsuMatchType newType)
    {
        if (newType is not (OsuMatchType.HeadToHead or OsuMatchType.TeamVersus))
        {
            throw new InvalidStateException("Invalid match type selected.");
        }

        long roomId = oldRoom.RoomId;

        // Update the database record in place (type field only); the record
        // itself is not deleted and recreated.
        if (oldRoom.Settings.MatchType != newType)
        {
            oldRoom.Settings.MatchType = newType;
            await oldRoom.UpdateRoomSettings(oldRoom.Settings);
        }

        // Build the new instance from the same database room (same id/settings).
        using IServiceScope scope = scopeFactory.CreateScope();
        IRoomRepository roomRepository = scope.ServiceProvider.GetRequiredService<IRoomRepository>();
        Room dbRoom = await roomRepository.GetRoom(roomId, ServerIdentify.Realtime)
                      ?? throw new InvalidStateException("Room not found.");

        IRoom newInstance = CreateRoomInstance(dbRoom, newType);

        // Migrate live in-memory state (users, host, playlist, bans) and
        // initialise the new match-type specific state.
        await ((RoomBase)newInstance).CopyStateFrom(oldRoom);

        // Swap the registry entry and wire callbacks on the replacement.
        oldRoom.OnDisbanded = null;
        oldRoom.OnMatchTypeChanged = null;
        AddRoom(newInstance);
        await NotifyRoomAddedAsync(newInstance).ConfigureAwait(false);

        logger.LogInformation("Room {RoomId} changed match type to {MatchType}.", roomId, newType);
        return newInstance;
    }

    private async Task NotifyRoomAddedAsync(IRoom room)
    {
        if (RoomAdded is { } handler)
        {
            await handler(room).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Creates a room instance of the given match type.
    /// </summary>
    /// <param name="dbRoom">The database room.</param>
    /// <param name="matchType">The match type.</param>
    /// <returns>The room instance.</returns>
    /// <exception cref="InvalidStateException">The match type is not supported.</exception>
    private IRoom CreateRoomInstance(Room dbRoom, OsuMatchType matchType)
    {
        return matchType switch
        {
            OsuMatchType.TeamVersus => new TeamVersusRoom(dbRoom, roomFacade),
            OsuMatchType.HeadToHead => new HeadToHeadRoom(dbRoom, roomFacade),
            _ => throw new InvalidStateException($"Unsupported match type '{matchType}'."),
        };
    }

    /// <summary>
    /// Ensures a multiplayer chat channel exists for a room, creating it with
    /// the name <c>mp_{roomId}</c> when needed and returning its channel ID.
    /// </summary>
    /// <param name="dbRoom">The database room.</param>
    /// <returns>The chat channel ID.</returns>
    private async Task<int> EnsureRoomChannelAsync(Room dbRoom)
    {
        if (dbRoom.ChannelId > 0)
        {
            return dbRoom.ChannelId;
        }

        using IServiceScope scope = scopeFactory.CreateScope();
        IChatRepository chatRepository = scope.ServiceProvider.GetRequiredService<IChatRepository>();

        ChatChannel channel = await chatRepository.GetOrCreateMultiplayerChannelAsync(dbRoom.Id);

        if (dbRoom.ChannelId == channel.ChannelId)
        {
            return channel.ChannelId;
        }

        IRoomRepository roomRepository = scope.ServiceProvider.GetRequiredService<IRoomRepository>();
        await roomRepository.UpdateRoomChannelId(dbRoom.Id, channel.ChannelId);
        return channel.ChannelId;
    }
}