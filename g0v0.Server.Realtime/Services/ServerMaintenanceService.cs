// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using g0v0.Server.Common.Communication;
using g0v0.Server.Realtime.Hubs;
using g0v0.Server.Realtime.Manager;
using g0v0.Server.Realtime.Objects.Rooms;
using Microsoft.AspNetCore.SignalR;
using Newtonsoft.Json;
using osu.Game.Online;
using osu.Game.Online.Metadata;
using osu.Game.Online.Multiplayer;
using osu.Game.Online.Spectator;

namespace g0v0.Server.Realtime.Services;

/// <summary>
/// Handles <c>server_maintenance</c> IPC notices from the lazer server or an
/// operations script and propagates a scheduled shutdown to connected clients.
/// </summary>
/// <remarks>
/// A notice starts a <see cref="ServerShuttingDownCountdown"/> in every active
/// room, which makes the lazer client display its server shutdown notification
/// with a live countdown. Rooms created or loaded while the schedule is active
/// receive the same countdown before their initial snapshot is returned. When
/// the deadline is reached the service can additionally signal
/// <see cref="IStatefulUserHubClient.ServerShuttingDown"/> on all realtime hubs
/// so clients reconnect once they are idle.
/// </remarks>
public sealed class ServerMaintenanceService
{
    /// <summary>
    /// The <c>server_maintenance</c> IPC notice name.
    /// </summary>
    public const string ServerMaintenanceNoticeName = "server_maintenance";

    private static readonly string LazerServerIdentifier = InterProcessCommunicationClient.GetServerIdentifier(ServerIdentify.Lazer);

    private readonly ILogger<ServerMaintenanceService> _logger;
    private readonly RoomManager _roomManager;
    private readonly IHubContext<MetadataHub, IMetadataClient> _metadataHubContext;
    private readonly IHubContext<SpectatorHub, ISpectatorClient> _spectatorHubContext;
    private readonly IHubContext<MultiplayerHub, IMultiplayerClient> _multiplayerHubContext;
    private readonly Lock _scheduleLock = new();

    private CancellationTokenSource? _deadlineCancellation;
    private DateTimeOffset? _shutdownAt;

    /// <summary>
    /// Initializes a new instance of the <see cref="ServerMaintenanceService"/> class
    /// and registers the <c>server_maintenance</c> IPC notice handler.
    /// </summary>
    /// <param name="ipcClient">The inter-process communication client.</param>
    /// <param name="roomManager">The live room registry.</param>
    /// <param name="metadataHubContext">The metadata hub context.</param>
    /// <param name="spectatorHubContext">The spectator hub context.</param>
    /// <param name="multiplayerHubContext">The multiplayer hub context.</param>
    /// <param name="logger">The logger.</param>
    public ServerMaintenanceService(
        InterProcessCommunicationClient ipcClient,
        RoomManager roomManager,
        IHubContext<MetadataHub, IMetadataClient> metadataHubContext,
        IHubContext<SpectatorHub, ISpectatorClient> spectatorHubContext,
        IHubContext<MultiplayerHub, IMultiplayerClient> multiplayerHubContext,
        ILogger<ServerMaintenanceService> logger)
    {
        _roomManager = roomManager;
        _metadataHubContext = metadataHubContext;
        _spectatorHubContext = spectatorHubContext;
        _multiplayerHubContext = multiplayerHubContext;
        _logger = logger;

        _roomManager.RoomAdded = OnRoomAddedAsync;
        ipcClient.RegisterNoticeHandler<ServerMaintenancePayload>(ServerMaintenanceNoticeName, HandleServerMaintenanceAsync);
    }

    private async Task HandleServerMaintenanceAsync(string sourceServer, ServerMaintenancePayload? payload)
    {
        if (payload == null)
        {
            _logger.LogWarning("Received server_maintenance notice without a payload; ignoring.");
            return;
        }

        if (!string.Equals(sourceServer, LazerServerIdentifier, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning(
                "Ignoring server_maintenance notice from unexpected source '{SourceServer}'.",
                sourceServer);
            return;
        }

        if (payload.Cancel)
        {
            await CancelAsync().ConfigureAwait(false);
            return;
        }

        if (payload.DelaySeconds <= 0)
        {
            _logger.LogWarning("Received server_maintenance notice with non-positive delay_seconds; ignoring.");
            return;
        }

        int seconds = Math.Clamp(payload.DelaySeconds, 1, RoomBase.MaxCountdownSeconds);
        DateTimeOffset shutdownAt = DateTimeOffset.UtcNow.AddSeconds(seconds);
        CancellationTokenSource cancellation = new();

        lock (_scheduleLock)
        {
            _deadlineCancellation?.Cancel();
            _deadlineCancellation = cancellation;
            _shutdownAt = shutdownAt;
        }

        _logger.LogInformation(
            "Scheduled server maintenance shutdown at {ShutdownAt:O} (delay {DelaySeconds}s, disconnectClients={DisconnectClients}).",
            shutdownAt,
            seconds,
            payload.DisconnectClients);

        await ApplyToAllRoomsAsync(shutdownAt).ConfigureAwait(false);
        _ = RunDeadlineAsync(shutdownAt, payload.DisconnectClients, cancellation);
    }

    private async Task CancelAsync()
    {
        CancellationTokenSource? cancellation;

        lock (_scheduleLock)
        {
            cancellation = _deadlineCancellation;
            _deadlineCancellation = null;
            _shutdownAt = null;
        }

        if (cancellation != null)
        {
            await cancellation.CancelAsync().ConfigureAwait(false);
        }

        _logger.LogInformation("Cancelled scheduled server maintenance.");

        foreach (IRoom room in _roomManager.GetAllRooms())
        {
            try
            {
                await StopRoomCountdownsAsync(room).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Failed to stop maintenance countdown in room {RoomId}.", room.RoomId);
            }
        }
    }

    private async Task ApplyToAllRoomsAsync(DateTimeOffset shutdownAt)
    {
        foreach (IRoom room in _roomManager.GetAllRooms())
        {
            try
            {
                await ApplyToRoomAsync(room, shutdownAt).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Failed to start maintenance countdown in room {RoomId}.", room.RoomId);
            }
        }
    }

    private async Task ApplyToRoomAsync(IRoom room, DateTimeOffset shutdownAt)
    {
        await room.RoomLock.WaitAsync().ConfigureAwait(false);

        try
        {
            lock (_scheduleLock)
            {
                if (_shutdownAt != shutdownAt)
                {
                    return;
                }
            }

            TimeSpan remaining = shutdownAt - DateTimeOffset.UtcNow;

            if (remaining <= TimeSpan.Zero)
            {
                return;
            }

            await room.StartCountdown(new ServerShuttingDownCountdown { TimeRemaining = remaining }).ConfigureAwait(false);
        }
        finally
        {
            room.RoomLock.Release();
        }
    }

    private async Task StopRoomCountdownsAsync(IRoom room)
    {
        await room.RoomLock.WaitAsync().ConfigureAwait(false);

        try
        {
            foreach (ServerShuttingDownCountdown countdown in room.ActiveCountdowns.OfType<ServerShuttingDownCountdown>().ToArray())
            {
                await room.StopCountdown(countdown.ID).ConfigureAwait(false);
            }
        }
        finally
        {
            room.RoomLock.Release();
        }
    }

    private async Task OnRoomAddedAsync(IRoom room)
    {
        DateTimeOffset? shutdownAt;

        lock (_scheduleLock)
        {
            shutdownAt = _shutdownAt;
        }

        if (shutdownAt is not { } at)
        {
            return;
        }

        try
        {
            await ApplyToRoomAsync(room, at).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Failed to start maintenance countdown in new room {RoomId}.", room.RoomId);
        }
    }

    private async Task RunDeadlineAsync(DateTimeOffset shutdownAt, bool disconnectClients, CancellationTokenSource cancellation)
    {
        try
        {
            TimeSpan delay = shutdownAt - DateTimeOffset.UtcNow;

            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, cancellation.Token).ConfigureAwait(false);
            }

            lock (_scheduleLock)
            {
                if (_shutdownAt != shutdownAt)
                {
                    return;
                }

                _shutdownAt = null;

                if (ReferenceEquals(_deadlineCancellation, cancellation))
                {
                    _deadlineCancellation = null;
                }
            }

            _logger.LogInformation("Scheduled server maintenance deadline reached (disconnectClients={DisconnectClients}).", disconnectClients);

            if (disconnectClients)
            {
                await NotifyServerShuttingDownAsync().ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Replaced or cancelled by a newer notice.
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Failed to execute the scheduled server maintenance deadline.");
        }
        finally
        {
            cancellation.Dispose();
        }
    }

    private Task NotifyServerShuttingDownAsync()
    {
        return Task.WhenAll(
            _metadataHubContext.Clients.All.ServerShuttingDown(),
            _spectatorHubContext.Clients.All.ServerShuttingDown(),
            _multiplayerHubContext.Clients.All.ServerShuttingDown());
    }

    private sealed class ServerMaintenancePayload
    {
        [JsonProperty("delay_seconds")]
        public int DelaySeconds { get; set; }

        [JsonProperty("cancel")]
        public bool Cancel { get; set; }

        [JsonProperty("disconnect_clients")]
        public bool DisconnectClients { get; set; }
    }
}