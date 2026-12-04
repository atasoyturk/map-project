using System.Collections.Concurrent;
using System.Net;
using BackendApi.Entities.Transit;
using BackendApi.Hubs;
using BackendApi.Tests.Infrastructure;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace BackendApi.Tests;

public sealed class RouteSimulationHubTests : ApiTestBase
{
    private const string TestMethod = "TestMessage";
    private const string Marker     = "marker";

    private readonly ApiFixture _fixture;

    public RouteSimulationHubTests(ApiFixture fixture) : base(fixture) => _fixture = fixture;

    [Fact]
    public async Task UserWithoutTransitStopRead_CannotJoinRoute()
    {
        var routeId = await CreateRouteAsync();
        await using var hub = await ConnectAsync([]);

        await Assert.ThrowsAsync<HubException>(() => hub.Connection.InvokeAsync("JoinRoute", routeId));

        Assert.Equal([Marker], await SendToGroupsAsync(hub, routeId));
    }

    [Fact]
    public async Task UserWithTransitStopRead_CannotJoinMissingOrDeletedRoute_ButJoinsExisting()
    {
        var routeId        = await CreateRouteAsync();
        var deletedRouteId = await CreateRouteAsync(isDeleted: true);
        var missingRouteId = deletedRouteId + 1000;
        await using var hub = await ConnectAsync([Roles.BasicUser]);

        await Assert.ThrowsAsync<HubException>(() => hub.Connection.InvokeAsync("JoinRoute", missingRouteId));
        await Assert.ThrowsAsync<HubException>(() => hub.Connection.InvokeAsync("JoinRoute", deletedRouteId));
        await hub.Connection.InvokeAsync("JoinRoute", routeId);

        Assert.Equal(
            [RouteSimulationHub.GroupName(routeId), Marker],
            await SendToGroupsAsync(hub, missingRouteId, deletedRouteId, routeId));
    }

    [Fact]
    public async Task Admin_CanJoinExistingRoute()
    {
        var routeId = await CreateRouteAsync();
        await using var hub = await ConnectAsync([Roles.Admin]);

        await hub.Connection.InvokeAsync("JoinRoute", routeId);

        Assert.Equal([RouteSimulationHub.GroupName(routeId), Marker], await SendToGroupsAsync(hub, routeId));
    }

    [Fact]
    public async Task LeaveRoute_StopsGroupMessages()
    {
        var routeId = await CreateRouteAsync();
        await using var hub = await ConnectAsync([Roles.BasicUser]);

        await hub.Connection.InvokeAsync("JoinRoute", routeId);
        await hub.Connection.InvokeAsync("LeaveRoute", routeId);

        Assert.Equal([Marker], await SendToGroupsAsync(hub, routeId));
    }

    [Fact]
    public async Task AnonymousConnection_Gets401()
    {
        await using var connection = BuildConnection(token: null);

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => connection.StartAsync());

        Assert.Equal(HttpStatusCode.Unauthorized, ex.StatusCode);
    }

    private sealed class HubClient : IAsyncDisposable
    {
        public required HubConnection Connection { get; init; }
        public ConcurrentQueue<string> Received { get; } = new();
        public TaskCompletionSource MarkerReceived { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ValueTask DisposeAsync() => Connection.DisposeAsync();
    }

    private async Task<int> CreateRouteAsync(bool isDeleted = false)
    {
        var routeId = 0;
        await WithDbAsync(async db =>
        {
            var route = new TransitRoute { Name = "Hat 1", Color = "#ff0000", IsDeleted = isDeleted };
            db.TransitRoutes.Add(route);
            await db.SaveChangesAsync();
            routeId = route.Id;
        });
        return routeId;
    }

    private async Task<HubClient> ConnectAsync(int[] roleIds)
    {
        var (_, client) = await CreateUserAsync(roleIds);
        var hub = new HubClient { Connection = BuildConnection(client.DefaultRequestHeaders.Authorization!.Parameter) };

        hub.Connection.On<string>(TestMethod, payload =>
        {
            hub.Received.Enqueue(payload);
            if (payload == Marker) hub.MarkerReceived.TrySetResult();
        });
        await hub.Connection.StartAsync();
        return hub;
    }

    private HubConnection BuildConnection(string? token) =>
        new HubConnectionBuilder()
            .WithUrl(new Uri(_fixture.Factory.Server.BaseAddress, "hubs/route-simulation"), options =>
            {
                options.HttpMessageHandlerFactory = _ => _fixture.Factory.Server.CreateHandler();
                options.Transports                = HttpTransportType.LongPolling;
                options.AccessTokenProvider       = () => Task.FromResult(token);
            })
            .Build();

    // Sends one message per route group, then a marker straight to the connection.
    // Messages to one connection arrive in order, so everything received before the marker is complete.
    private async Task<string[]> SendToGroupsAsync(HubClient hub, params int[] routeIds)
    {
        var hubContext = _fixture.Factory.Services.GetRequiredService<IHubContext<RouteSimulationHub>>();

        foreach (var routeId in routeIds)
            await hubContext.Clients.Group(RouteSimulationHub.GroupName(routeId))
                .SendAsync(TestMethod, RouteSimulationHub.GroupName(routeId));
        await hubContext.Clients.Client(hub.Connection.ConnectionId!).SendAsync(TestMethod, Marker);

        await hub.MarkerReceived.Task.WaitAsync(TimeSpan.FromSeconds(10));
        return hub.Received.ToArray();
    }
}
