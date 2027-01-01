// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using g0v0.Server.Common.Communication;
using g0v0.Server.Common.Configuration;
using g0v0.Server.Common.Database.Models;
using g0v0.Server.Common.Database.Repository;
using g0v0.Server.Common.Rulesets;
using g0v0.Server.Realtime.Extensions;
using g0v0.Server.Realtime.Hubs;
using g0v0.Server.Realtime.Hubs.Referee;
using g0v0.Server.Realtime.Manager;
using g0v0.Server.Realtime.Notifications.Bot;
using g0v0.Server.Realtime.Notifications.Bot.Commands;
using g0v0.Server.Realtime.Objects.Players;
using g0v0.Server.Realtime.Objects.Rooms;
using g0v0.Server.Realtime.Tests.Multiplayer;
using g0v0.Server.Realtime.Tests.Notifications;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using NUnit.Framework;
using osu.Game.Online;
using osu.Game.Online.Chat;
using osu.Game.Online.Multiplayer;
using osu.Game.Online.Multiplayer.MatchTypes.TeamVersus;
using osu.Game.Online.Rooms;

namespace g0v0.Server.Realtime.Tests.Hubs;

[TestFixture]
public class RefereeHubTests
{
    private const string Secret = "referee-test-key-012345678901234567890";
    private const string Scope = "multiplayer.write_manage";
    private readonly FakeOAuthTokenRepository _tokens = new();
    private TestServer _server = null!;
    private DirectoryInfo _root = null!;

    private RoomManager Rooms => _server.Services.GetRequiredService<RoomManager>();

    [SetUp]
    public void SetUp()
    {
        _root = Directory.CreateTempSubdirectory();
        DirectoryInfo config = _root.CreateSubdirectory("config");
        File.WriteAllText(Path.Combine(config.FullName, "general.json"), JsonSerializer.Serialize(new
        {
            JwtSecretKey = Secret,
            JwtIssuer = "test",
            JwtAudience = "referee",
        }));

        FakeUserRepository users = new();
        for (int id = 1; id <= 4; id++)
        {
            users.AddUser(new User { Id = id, Username = $"User {id}", IsActive = id != 4 });
        }

        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        IServiceCollection services = builder.Services;
        services.AddSingleton(new ConfigManager(_root.FullName));
        services.AddSingleton<IOAuthTokenRepository>(_tokens);
        services.AddRealtimeAuthentication();
        services.AddSingleton<IUserRepository>(users);
        services.AddSingleton<IBeatmapRepository>(new FakeBeatmapRepository());
        services.AddSingleton<IRoomRepository>(new FakeRoomRepository());
        services.AddSingleton<IChatRepository>(new FakeChatRepository());
        services.AddSingleton(new InterProcessCommunicationClient(new NoOpMultiplayerTransport(), "referee-tests"));
        services.AddSingleton<PlayerManager>();
        services.AddSingleton<MultiplayerEventDispatcher>();
        services.AddSingleton(new RulesetManager(_root.FullName));
        services.AddSingleton<IRoomFacade>(provider => new RoomFacade(
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetRequiredService<MultiplayerEventDispatcher>())
        {
            PlayerManager = provider.GetRequiredService<PlayerManager>(),
            RulesetManager = provider.GetRequiredService<RulesetManager>(),
        });
        services.AddSingleton<RoomManager>();
        services.AddSingleton<MultiplayerCommands>();
        services.AddSignalR()
            .AddMessagePackProtocol(o => o.SerializerOptions = SignalRUnionWorkaroundResolver.OPTIONS)
            .AddHubOptions<RefereeHub>(RefereeHub.ConfigureProtocol)
            .AddHubOptions<MultiplayerHub>(o => o.SupportedProtocols = ["messagepack"]);
        services.AddSingleton<IUserIdProvider, JwtUserIdProvider>();

        WebApplication app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapHub<RefereeHub>("/signalr/referee");
        app.MapHub<MultiplayerHub>("/signalr/multiplayer");
        app.Start();
        _server = app.GetTestServer();
    }

    [TearDown]
    public void TearDown()
    {
        _server.Dispose();
        _root.Delete(recursive: true);
    }

    [Test]
    public async Task RequiresVerifiedUserAndManagementScope()
    {
        using HttpClient client = _server.CreateClient();
        using HttpResponseMessage removed = await client.PostAsync("/referee/negotiate", content: null);
        Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        using HttpResponseMessage anonymous = await client.PostAsync("/signalr/referee/negotiate", content: null);
        Assert.That(anonymous.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        foreach (string token in new[] { Token(userId: null, Scope), Token(1, "public") })
        {
            using HttpResponseMessage denied = await client.PostAsync($"/signalr/referee/negotiate?access_token={token}", content: null);
            Assert.That(denied.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        }

        await using HubConnection wrongProtocol = Connection(1, "/signalr/referee", messagePack: true);
        await AssertRejected(wrongProtocol.StartAsync());
    }

    [Test]
    public async Task ChatCommandsShareGrantsEventsAndRoomLimitsWithReferees()
    {
        await using HubConnection host = await Connect(1);
        MultiplayerCommands commands = _server.Services.GetRequiredService<MultiplayerCommands>();
        await commands.HandleAsync(new BotCommandContext(1, 0, ChannelType.Public, ["make", "Cup"]));
        IRoom room = Rooms.GetAllRooms().Single();
        Assert.That(await ListRooms(host), Is.EqualTo<long[]>([room.RoomId]));
        await host.InvokeAsync("JoinRoom", room.RoomId);
        Task<JsonElement> changed = Next(host, "RoomSettingsChanged");
        await commands.HandleAsync(new BotCommandContext(1, room.ChannelId, ChannelType.Multiplayer, ["name", "Finals"]));
        Assert.That((await changed).GetProperty("name").GetString(), Is.EqualTo("Finals"));
        for (int i = 1; i < new RealtimeConfig().MaxActiveTournamentRooms; i++)
        {
            await MakeRoom(host);
        }

        await AssertRejected(MakeRoom(host));
        await commands.HandleAsync(new BotCommandContext(1, room.ChannelId, ChannelType.Multiplayer, ["close"]));
        Assert.That(await ListRooms(host), Does.Not.Contain(room.RoomId));
        foreach (long remaining in await ListRooms(host))
        {
            await host.InvokeAsync("CloseRoom", remaining);
        }
    }

    [Test]
    public async Task RejectsInactiveAccountsAndInvalidBeatmapsBeforeCreation()
    {
        await using HubConnection inactive = await Connect(4);
        await using HubConnection host = await Connect(1);
        await AssertRejected(MakeRoom(inactive), "Error 1: User is restricted.");
        await AssertRejected(host.InvokeAsync("MakeRoom", new { name = "Invalid", beatmap_id = 100, ruleset_id = 0 }), "Error 11:");
        Assert.That(Rooms.GetAllRooms(), Is.Empty);
    }

    [Test]
    public async Task AddingAnExistingPlayerChangesTheirRoleAndAllowsRefereeJoin()
    {
        await using HubConnection host = await Connect(1);
        await using HubConnection player = await Connect(2, "/signalr/multiplayer");
        await using HubConnection referee = await Connect(2);
        JsonElement snapshot = await MakeRoom(host);
        long id = snapshot.GetProperty("room_id").GetInt64();
        await player.InvokeAsync<MultiplayerRoom>("JoinRoomWithPassword", id, snapshot.GetProperty("password").GetString());

        TaskCompletionSource<MultiplayerRoomUserRole> changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        player.On<int, MultiplayerRoomUserRole>("UserRoleChanged", (userId, role) =>
        {
            if (userId == 2)
            {
                changed.TrySetResult(role);
            }
        });

        await host.InvokeAsync("AddReferee", id, 2);
        Assert.That(await changed.Task.WaitAsync(TimeSpan.FromSeconds(5)), Is.EqualTo(MultiplayerRoomUserRole.Referee));
        JsonElement joined = await referee.InvokeAsync<JsonElement>("JoinRoom", id);
        Assert.That(joined.GetProperty("players").GetArrayLength(), Is.Zero);
        Assert.That(joined.GetProperty("referees").GetArrayLength(), Is.EqualTo(2));
        await host.InvokeAsync("CloseRoom", id);
    }

    [Test]
    public async Task InvitationsRequireJoinAndAreRevokedAcrossConnections()
    {
        await using HubConnection host = await Connect(1);
        await using HubConnection other = await Connect(2);
        await using HubConnection second = await Connect(2);
        JsonElement snapshot = await MakeRoom(host);
        long id = snapshot.GetProperty("room_id").GetInt64();
        Assert.That(snapshot.GetProperty("password").GetString(), Is.Not.Empty);
        Assert.That(snapshot.GetProperty("state").GetProperty("type").GetString(), Is.EqualTo("head_to_head"));
        Assert.That(snapshot.GetProperty("referees")[0].GetProperty("user_id").GetInt32(), Is.EqualTo(1));
        Assert.That(snapshot.GetProperty("players").GetArrayLength(), Is.Zero);
        Assert.That(snapshot.GetProperty("chat_channel_id").GetInt32(), Is.Positive);
        await AssertRejected(other.InvokeAsync("JoinRoom", id));
        await AssertRejected(host.InvokeAsync("AddReferee", id, 4));
        Task<JsonElement> invited = Next(other, "RefereeInvited");
        await host.InvokeAsync("AddReferee", id, 2);
        Assert.That((await invited).GetProperty("room_id").GetInt64(), Is.EqualTo(id));
        Assert.That(await ListRooms(other), Is.EqualTo<long[]>([id]));
        await AssertRejected(other.InvokeAsync("CloseRoom", id));
        await other.InvokeAsync("JoinRoom", id);
        await second.InvokeAsync("JoinRoom", id);
        Assert.That(Rooms.GetRoom(id)!.Users, Has.Count.EqualTo(2));
        await AssertRejected(other.InvokeAsync("AddReferee", id, 3));
        await host.InvokeAsync("ChangeRoomSettings", id, new { type = "team_versus" });
        await other.InvokeAsync("SetLockState", id, new { locked = true });
        await host.InvokeAsync("RemoveReferee", id, 2);
        Assert.That(await ListRooms(other), Is.Empty);
        Assert.That(Rooms.GetRoom(id)!.Users, Has.Count.EqualTo(1));
        await AssertRejected(second.InvokeAsync("CloseRoom", id));
        await AssertRejected(other.InvokeAsync("JoinRoom", id));
        await host.InvokeAsync("CloseRoom", id);
        Assert.That(Rooms.GetRoom(id), Is.Null);
    }

    [Test]
    public async Task DisconnectRetainsGrantsAndOnlyLeavesAfterLastConnection()
    {
        await using HubConnection first = await Connect(1);
        await using HubConnection second = await Connect(1);
        long id = (await MakeRoom(first)).GetProperty("room_id").GetInt64();
        long another = (await MakeRoom(first)).GetProperty("room_id").GetInt64();
        await second.InvokeAsync("JoinRoom", id);
        await first.StopAsync();
        Assert.That(() => Rooms.GetRoom(another)!.Users.Count, Is.Zero.After(5000, 25));
        Assert.That(Rooms.GetRoom(id)!.Users, Has.Count.EqualTo(1));
        Assert.That(await ListRooms(second), Is.EqualTo<long[]>([id, another]));
        await second.InvokeAsync("JoinRoom", another);
        await second.InvokeAsync("CloseRoom", another);
        Assert.That(await ListRooms(second), Is.EqualTo<long[]>([id]));
        await second.InvokeAsync("CloseRoom", id);
    }

    [Test]
    public async Task RefereeCanSpectateInLazerWithoutDuplicatingMembership()
    {
        await using HubConnection host = await Connect(1);
        await using HubConnection spectator = await Connect(1, "/signalr/multiplayer");
        JsonElement snapshot = await MakeRoom(host);
        long id = snapshot.GetProperty("room_id").GetInt64();
        string password = snapshot.GetProperty("password").GetString()!;
        MultiplayerRoom joined = await spectator.InvokeAsync<MultiplayerRoom>("JoinRoomWithPassword", id, password);
        Assert.That(joined.Users.Single().Role, Is.EqualTo(MultiplayerRoomUserRole.Referee));
        await spectator.InvokeAsync("ChangeState", MultiplayerUserState.Spectating);
        await spectator.InvokeAsync("LeaveRoom");
        Assert.That(Rooms.GetRoom(id)!.Users.Single().State, Is.EqualTo(MultiplayerUserState.Idle));
        await host.InvokeAsync("CloseRoom", id);
    }

    [Test]
    public async Task InvitationsRequireAnActiveMultiplayerConnection()
    {
        await using HubConnection host = await Connect(1);
        long id = (await MakeRoom(host)).GetProperty("room_id").GetInt64();
        LazerPlayer target = LazerPlayer.GetOrCreate(_server.Services.GetRequiredService<PlayerManager>(), 2);
        await target.HubConnected("MetadataHub", "metadata");
        await AssertRejected(host.InvokeAsync("InvitePlayer", id, 2), "Error 19:");
        await target.HubDisconnected("MetadataHub", "metadata", exception: null);
        await host.InvokeAsync("CloseRoom", id);
    }

    [Test]
    public async Task RemovingARefereeDoesNotKickTheirGameClientFromAnotherRoom()
    {
        await using HubConnection host = await Connect(1);
        await using HubConnection referee = await Connect(2);
        await using HubConnection player = await Connect(2, "/signalr/multiplayer");
        long id = (await MakeRoom(host)).GetProperty("room_id").GetInt64();
        JsonElement another = await MakeRoom(host);
        long otherId = another.GetProperty("room_id").GetInt64();
        await player.InvokeAsync<MultiplayerRoom>("JoinRoomWithPassword", otherId, another.GetProperty("password").GetString());
        await host.InvokeAsync("AddReferee", id, 2);
        await referee.InvokeAsync("JoinRoom", id);

        TaskCompletionSource kicked = new(TaskCreationOptions.RunContinuationsAsynchronously);
        player.On<MultiplayerRoomUser>("UserKicked", _ => { kicked.TrySetResult(); });
        Task<JsonElement> removed = Next(referee, "UserKicked");
        await host.InvokeAsync("RemoveReferee", id, 2);
        Assert.That((await removed).GetProperty("room_id").GetInt64(), Is.EqualTo(id));

        // A round trip drains preceding messages on the player's connection.
        await player.InvokeAsync("ChangeBeatmapAvailability", BeatmapAvailability.LocallyAvailable());
        Assert.That(kicked.Task.IsCompleted, Is.False);
        await host.InvokeAsync("KickPlayer", otherId, 2);
        await kicked.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await host.InvokeAsync("CloseRoom", id);
        await host.InvokeAsync("CloseRoom", otherId);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task LoadingReportsReadyOnceAndMatchesTheRoomSnapshot(bool readyBeforeStart)
    {
        await using HubConnection host = await Connect(1);
        await using HubConnection player = await Connect(2, "/signalr/multiplayer");
        JsonElement room = await MakeRoom(host);
        long id = room.GetProperty("room_id").GetInt64();
        await player.InvokeAsync<MultiplayerRoom>("JoinRoomWithPassword", id, room.GetProperty("password").GetString());
        await player.InvokeAsync("ChangeBeatmapAvailability", BeatmapAvailability.LocallyAvailable());

        ConcurrentQueue<string> statuses = new();
        host.On<JsonElement>("UserStatusChanged", info => statuses.Enqueue(info.GetProperty("status").GetString()!));
        Task<JsonElement> started = Next(host, "MatchStarted");
        Task<JsonElement> completed = Next(host, "MatchCompleted");
        if (readyBeforeStart)
        {
            await player.InvokeAsync("ChangeState", MultiplayerUserState.Ready);
        }

        await host.InvokeAsync("StartMatch", id, new { });
        await started;
        JsonElement snapshot = await host.InvokeAsync<JsonElement>("JoinRoom", id);
        Assert.That(snapshot.GetProperty("players")[0].GetProperty("status").GetString(), Is.EqualTo("ready"));
        Assert.That(statuses, Is.EqualTo<string[]>(["ready"]));

        await player.InvokeAsync("ChangeState", MultiplayerUserState.Loaded);
        await player.InvokeAsync("ChangeState", MultiplayerUserState.ReadyForGameplay);
        await player.InvokeAsync("ChangeState", MultiplayerUserState.FinishedPlay);
        await completed;
        Assert.That(statuses, Is.EqualTo<string[]>(["ready", "playing", "finished_play"]));
        await host.InvokeAsync("CloseRoom", id);
    }

    [Test]
    public async Task PlayerAndRefereeShareMatchEventsAndModeration()
    {
        await using HubConnection host = await Connect(1);
        await using HubConnection player = await Connect(2, "/signalr/multiplayer");
        JsonElement snapshot = await MakeRoom(host);
        long id = snapshot.GetProperty("room_id").GetInt64();
        string password = snapshot.GetProperty("password").GetString()!;
        Task<JsonElement> joined = Next(host, "UserJoined");

        // A SignalR handshake can complete before OnConnectedAsync registers the player.
        await player.InvokeAsync("GetMatchmakingPoolsOfType", 0);
        await host.InvokeAsync("InvitePlayer", id, 2);
        await player.InvokeAsync<MultiplayerRoom>("JoinRoomWithPassword", id, password);
        Assert.That((await joined).GetProperty("user_id").GetInt32(), Is.EqualTo(2));
        await host.InvokeAsync("ChangeRoomSettings", id, new { type = "team_versus", max_participants = 4 });
        Task<JsonElement> state = Next(host, "MatchStateChanged");
        await host.InvokeAsync("SetLockState", id, new { locked = true });
        Assert.That((await state).GetProperty("state").GetProperty("locked").GetBoolean(), Is.True);
        await AssertRejected(player.InvokeAsync("SendMatchRequest", new SetLockStateRequest { Locked = false }));
        await AssertRejected(player.InvokeAsync("SendMatchRequest", new ChangeTeamRequest { TeamID = 1 }));
        await AssertRejected(host.InvokeAsync("MoveUser", id, new { user_id = 2, team = 99, slot = 3 }));
        Assert.That(((StandardMatchRoomState)Rooms.GetRoom(id)!.MatchState!).Slots![3], Is.Null);
        await host.InvokeAsync("MoveUser", id, new { user_id = 2, team = "blue", slot = 3 });
        Task<JsonElement> started = Next(host, "MatchStarted");
        Task<JsonElement> completed = Next(host, "MatchCompleted");
        await player.InvokeAsync("ChangeBeatmapAvailability", BeatmapAvailability.LocallyAvailable());
        await player.InvokeAsync("ChangeState", MultiplayerUserState.Ready);
        await host.InvokeAsync("StartMatch", id, new { });
        JsonElement game = await started;
        Assert.That(game.GetProperty("teams").GetProperty("2").GetString(), Is.EqualTo("blue"));
        Assert.That(game.GetProperty("slots").GetProperty("2").GetInt32(), Is.EqualTo(3));
        await player.InvokeAsync("ChangeState", MultiplayerUserState.Loaded);
        await player.InvokeAsync("ChangeState", MultiplayerUserState.ReadyForGameplay);
        await player.InvokeAsync("ChangeState", MultiplayerUserState.FinishedPlay);
        Assert.That((await completed).GetProperty("playlist_item_id").GetInt64(), Is.EqualTo(game.GetProperty("playlist_item_id").GetInt64()));
        Task<JsonElement> kicked = Next(host, "UserKicked");
        Task<JsonElement> banned = Next(host, "UserBanned");
        await host.InvokeAsync("BanUser", id, 2);
        Assert.That((await kicked).GetProperty("kicking_user_id").GetInt32(), Is.EqualTo(1));
        Assert.That((await banned).GetProperty("banned_user_id").GetInt32(), Is.EqualTo(2));
        await AssertRejected(player.InvokeAsync("JoinRoomWithPassword", id, password));
        await host.InvokeAsync("CloseRoom", id);
    }

    [Test]
    public async Task PlaylistRollCountdownAndAbortUseTheCurrentItem()
    {
        await using HubConnection host = await Connect(1);
        long id = (await MakeRoom(host)).GetProperty("room_id").GetInt64();
        IRoom room = Rooms.GetRoom(id)!;
        await AssertRejected(host.InvokeAsync("EditCurrentPlaylistItem", id, new { beatmap_id = 100 }), "Error 11:");
        await AssertRejected(host.InvokeAsync("AddPlaylistItem", id, new { beatmap_id = 3333, ruleset_id = -1 }), "Error 10:");
        Assert.That(room.Playlist.Single().BeatmapID, Is.EqualTo(1234));

        await host.InvokeAsync("EditCurrentPlaylistItem", id, new { beatmap_id = 3333 });
        Assert.That(room.CurrentItem.BeatmapID, Is.EqualTo(3333));
        await host.InvokeAsync("AddPlaylistItem", id, new { beatmap_id = 4444, ruleset_id = 0 });
        long queued = room.Playlist.Last().ID;
        await host.InvokeAsync("EditPlaylistItem", id, new { playlist_item_id = queued, beatmap_id = 12345 });
        Assert.That(room.Playlist.Last().BeatmapID, Is.EqualTo(12345));
        await host.InvokeAsync("RemovePlaylistItem", id, new { playlist_item_id = queued });
        await AssertRejected(host.InvokeAsync("RemovePlaylistItem", id, new { playlist_item_id = room.CurrentItem.ID }));
        Task<JsonElement> roll = Next(host, "RollCompleted");
        await host.InvokeAsync("Roll", id, new { max = 7 });
        Assert.That((await roll).GetProperty("result").GetInt32(), Is.InRange(1, 7));
        await AssertRejected(host.InvokeAsync("StartMatch", id, new { countdown = -1 }));
        Assert.That(room.ActiveCountdowns, Is.Empty);
        Task<JsonElement> timer = Next(host, "CountdownStarted");
        await host.InvokeAsync("StartMatch", id, new { countdown = 60 });
        Assert.That((await timer).GetProperty("type").GetString(), Is.EqualTo("match_start"));
        await host.InvokeAsync("StopMatchCountdown", id);
        Assert.That(room.ActiveCountdowns, Is.Empty);
        Task<JsonElement> aborted = Next(host, "MatchAborted");
        await host.InvokeAsync("StartMatch", id, new { });
        await host.InvokeAsync("AbortMatch", id);
        Assert.That((await aborted).GetProperty("room_id").GetInt64(), Is.EqualTo(id));
        await host.InvokeAsync("CloseRoom", id);
    }

    private static async Task AssertRejected(Task operation, string? error = null)
    {
        if (error == null)
        {
            await Assert.ThatAsync(() => operation, Throws.InstanceOf<HubException>());
        }
        else
        {
            await Assert.ThatAsync(() => operation, Throws.InstanceOf<HubException>().With.Message.Contains(error));
        }
    }

    private static Task<JsonElement> Next(HubConnection connection, string method)
    {
        TaskCompletionSource<JsonElement> result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<JsonElement>(method, value => { result.TrySetResult(value); });
        return result.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    private static Task<JsonElement> MakeRoom(HubConnection connection)
        => connection.InvokeAsync<JsonElement>("MakeRoom", new { name = "Finals", beatmap_id = 1234, ruleset_id = 0 });

    private static async Task<long[]> ListRooms(HubConnection connection)
        => (await connection.InvokeAsync<JsonElement>("ListRooms")).GetProperty("room_ids").Deserialize<long[]>()!;

    private async Task<HubConnection> Connect(int userId, string path = "/signalr/referee")
    {
        HubConnection connection = Connection(userId, path, string.Equals(path, "/signalr/multiplayer", StringComparison.Ordinal));
        await connection.StartAsync();
        return connection;
    }

    private HubConnection Connection(int userId, string path, bool messagePack)
    {
        IHubConnectionBuilder builder = new HubConnectionBuilder().WithUrl(
            new Uri(_server.BaseAddress, $"{path}?access_token={Token(userId, Scope)}"),
            options => options.HttpMessageHandlerFactory = _ => _server.CreateHandler());
        if (messagePack)
        {
            builder.AddMessagePackProtocol(o => o.SerializerOptions = SignalRUnionWorkaroundResolver.OPTIONS);
        }

        return builder.Build();
    }

    private string Token(int? userId, string scope)
    {
        JwtSecurityToken token = new(
            issuer: "test",
            audience: "referee",
            claims: [new Claim("sub", "999"), new Claim("jti", Guid.NewGuid().ToString())],
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secret)), SecurityAlgorithms.HmacSha256));
        string encoded = new JwtSecurityTokenHandler().WriteToken(token);
        _tokens.Register(userId, encoded, scope);
        return encoded;
    }
}