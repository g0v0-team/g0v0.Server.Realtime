// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Collections.Concurrent;
using g0v0.Server.Common.Communication;
using g0v0.Server.Realtime.Hubs;
using g0v0.Server.Realtime.Objects.Rooms;
using g0v0.Server.Realtime.Services;
using g0v0.Server.Realtime.Tests.Multiplayer;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NUnit.Framework;
using osu.Game.Online.Metadata;
using osu.Game.Online.Multiplayer;
using osu.Game.Online.Rooms;
using osu.Game.Online.Spectator;

namespace g0v0.Server.Realtime.Tests.Services;

[TestFixture]
public class ServerMaintenanceServiceTests : MultiplayerTestBase
{
    [Test]
    public async Task Schedule_AddsCountdownToExistingAndNewRooms()
    {
        TestHarness harness = CreateHarness();
        IRoom existing = await RoomManager.CreateRoom(CreateRoomRequest(), UserId);

        await SendMaintenanceAsync(harness, delaySeconds: 60);

        Assert.That(existing.ActiveCountdowns.OfType<ServerShuttingDownCountdown>().Count(), Is.EqualTo(1));

        IRoom createdLater = await RoomManager.CreateRoom(CreateRoomRequest(), UserId2);
        ServerShuttingDownCountdown countdown =
            createdLater.ActiveCountdowns.OfType<ServerShuttingDownCountdown>().Single();
        Assert.That(countdown.TimeRemaining, Is.GreaterThan(TimeSpan.FromSeconds(55)));
    }

    [Test]
    public async Task Cancel_StopsCountdownInAllRooms()
    {
        TestHarness harness = CreateHarness();
        IRoom room = await RoomManager.CreateRoom(CreateRoomRequest(), UserId);
        await SendMaintenanceAsync(harness, delaySeconds: 60);

        Assert.That(room.ActiveCountdowns.OfType<ServerShuttingDownCountdown>(), Is.Not.Empty);

        await harness.LazerIpc.SendNoticeAsync("realtime-tests", "server_maintenance", new { cancel = true });

        Assert.That(room.ActiveCountdowns.OfType<ServerShuttingDownCountdown>(), Is.Empty);
    }

    [Test]
    public async Task Deadline_WithDisconnectClients_SignalsServerShuttingDown()
    {
        TaskCompletionSource metadataShutdown = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource spectatorShutdown = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource multiplayerShutdown = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TestHarness harness = CreateHarness(metadataShutdown, spectatorShutdown, multiplayerShutdown);
        await RoomManager.CreateRoom(CreateRoomRequest(), UserId);

        await SendMaintenanceAsync(harness, delaySeconds: 1, disconnectClients: true);

        await Task.WhenAll(metadataShutdown.Task, spectatorShutdown.Task, multiplayerShutdown.Task)
            .WaitAsync(TimeSpan.FromSeconds(5));
        harness.MetadataClient.Verify(client => client.ServerShuttingDown(), Times.Once);
        harness.SpectatorClient.Verify(client => client.ServerShuttingDown(), Times.Once);
        harness.MultiplayerClient.Verify(client => client.ServerShuttingDown(), Times.Once);
    }

    [Test]
    public async Task NoticeFromUnknownSource_IsIgnored()
    {
        TestHarness harness = CreateHarness();
        IRoom room = await RoomManager.CreateRoom(CreateRoomRequest(), UserId);
        InterProcessCommunicationClient otherIpc = new(harness.Transport, "stable");

        await otherIpc.SendNoticeAsync("realtime-tests", "server_maintenance", new { delay_seconds = 60 });

        Assert.That(room.ActiveCountdowns.OfType<ServerShuttingDownCountdown>(), Is.Empty);
    }

    private static async Task SendMaintenanceAsync(
        TestHarness harness,
        int delaySeconds,
        bool disconnectClients = false)
    {
        await harness.LazerIpc.SendNoticeAsync("realtime-tests", "server_maintenance", new
        {
            delay_seconds = delaySeconds,
            disconnect_clients = disconnectClients,
            cancel = false,
        });
    }

    private static MultiplayerRoom CreateRoomRequest() => new(0)
    {
        Settings = new MultiplayerRoomSettings
        {
            Name = "maintenance test room",
            MatchType = osu.Game.Online.Rooms.MatchType.HeadToHead,
            QueueMode = QueueMode.HostOnly,
        },
        Playlist = new List<MultiplayerPlaylistItem>
        {
            new()
            {
                OwnerID = UserId,
                BeatmapID = 1234,
                RulesetID = 0,
                RequiredMods = [],
                AllowedMods = [],
                Freestyle = false,
                Expired = false,
                PlaylistOrder = 0,
                WinCondition = WinCondition.Score,
            },
        },
    };

    private TestHarness CreateHarness(
        TaskCompletionSource? metadataShutdown = null,
        TaskCompletionSource? spectatorShutdown = null,
        TaskCompletionSource? multiplayerShutdown = null)
    {
        InMemoryIpcTransport transport = new();
        InterProcessCommunicationClient realtimeIpc = new(transport, "realtime-tests");
        InterProcessCommunicationClient lazerIpc = new(transport, "lazer");

        Mock<IMetadataClient> metadataClient = new();
        metadataClient.Setup(client => client.ServerShuttingDown())
            .Callback(() => metadataShutdown?.TrySetResult())
            .Returns(Task.CompletedTask);
        Mock<IHubClients<IMetadataClient>> metadataClients = new();
        metadataClients.Setup(clients => clients.All).Returns(metadataClient.Object);
        Mock<IHubContext<MetadataHub, IMetadataClient>> metadataHub = new();
        metadataHub.Setup(context => context.Clients).Returns(metadataClients.Object);

        Mock<ISpectatorClient> spectatorClient = new();
        spectatorClient.Setup(client => client.ServerShuttingDown())
            .Callback(() => spectatorShutdown?.TrySetResult())
            .Returns(Task.CompletedTask);
        Mock<IHubClients<ISpectatorClient>> spectatorClients = new();
        spectatorClients.Setup(clients => clients.All).Returns(spectatorClient.Object);
        Mock<IHubContext<SpectatorHub, ISpectatorClient>> spectatorHub = new();
        spectatorHub.Setup(context => context.Clients).Returns(spectatorClients.Object);

        Mock<IMultiplayerClient> multiplayerClient = new();
        multiplayerClient.Setup(client => client.ServerShuttingDown())
            .Callback(() => multiplayerShutdown?.TrySetResult())
            .Returns(Task.CompletedTask);
        Mock<IHubClients<IMultiplayerClient>> multiplayerClients = new();
        multiplayerClients.Setup(clients => clients.All).Returns(multiplayerClient.Object);
        Mock<IHubContext<MultiplayerHub, IMultiplayerClient>> multiplayerHub = new();
        multiplayerHub.Setup(context => context.Clients).Returns(multiplayerClients.Object);

        ServerMaintenanceService service = new(
            realtimeIpc,
            RoomManager,
            metadataHub.Object,
            spectatorHub.Object,
            multiplayerHub.Object,
            NullLogger<ServerMaintenanceService>.Instance);

        return new TestHarness(service, lazerIpc, metadataClient, spectatorClient, multiplayerClient, transport);
    }

    private sealed record TestHarness(
        ServerMaintenanceService Service,
        InterProcessCommunicationClient LazerIpc,
        Mock<IMetadataClient> MetadataClient,
        Mock<ISpectatorClient> SpectatorClient,
        Mock<IMultiplayerClient> MultiplayerClient,
        InMemoryIpcTransport Transport);

    private sealed class InMemoryIpcTransport : IInterProcessCommunicationTransport
    {
        private readonly ConcurrentDictionary<string, ConcurrentBag<Func<string, Task>>> _subscriptions = new(StringComparer.Ordinal);

        public Task PublishAsync(string channel, string payload)
            => _subscriptions.TryGetValue(channel, out ConcurrentBag<Func<string, Task>>? handlers)
                ? Task.WhenAll(handlers.Select(handler => handler(payload)))
                : Task.CompletedTask;

        public void Subscribe(string channel, Func<string, Task> handler)
        {
            _subscriptions.GetOrAdd(channel, _ => []).Add(handler);
        }
    }
}