using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BackendApi.DTOs.Geo;
using BackendApi.Entities.Auth;
using BackendApi.Entities;
using BackendApi.Entities.Geo;
using BackendApi.Entities.Team;
using BackendApi.Entities.Transit;
using BackendApi.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BackendApi.Tests;

// Every test keeps the client (and token) it logged in with, changes the database, then repeats the request:
// the old token must behave as if it had been issued after the change.
public sealed class TokenClaimsRefreshTests : ApiTestBase
{
    private const string Boundary      = "POLYGON((29 41, 29.1 41, 29.1 41.1, 29 41.1, 29 41))";
    private const string OtherBoundary = "POLYGON((31 41, 31.1 41, 31.1 41.1, 31 41.1, 31 41))";
    private const string InsidePoint   = "POINT(29.05 41.05)";

    private readonly FakeGeoServerHandler _geoServer;

    public TokenClaimsRefreshTests(ApiFixture fixture) : base(fixture)
        => _geoServer = fixture.Factory.Services.GetRequiredService<FakeGeoServerHandler>();

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _geoServer.Reset();
    }

    private static object Shape(string type, string name) => type switch
    {
        "point"      => new { name, color = "#ff0000", wktGeometry = "POINT(29 41)" },
        "line"       => new { name, color = "#ff0000", wktGeometry = "LINESTRING(29 41, 29.1 41.1)" },
        "polygon"    => new { name, color = "#ff0000", wktGeometry = "POLYGON((29 41, 29.1 41, 29.1 41.1, 29 41))" },
        "annotation" => new { noteText = name, wktGeometry = "POINT(29 41)" },
        _            => throw new ArgumentOutOfRangeException(nameof(type))
    };

    private static object Poi(string wkt) => new { name = "Test POI", workingHours = "09-18", wktGeometry = wkt, categoryId = 2 };

    private static async Task<int> ReadIdAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("id").GetInt32();
    }

    private static async Task<List<int>> ListIdsAsync(HttpClient client, string url)
    {
        var json = await client.GetFromJsonAsync<JsonElement>(url);
        return json.EnumerateArray().Select(e => e.GetProperty("id").GetInt32()).ToList();
    }

    //  Admin removed

    [Theory]
    [InlineData("point")]
    [InlineData("line")]
    [InlineData("polygon")]
    [InlineData("annotation")]
    public async Task AdminRoleRemoved_ListNoLongerShowsOthersRecords(string type)
    {
        var (_, owner)          = await CreateUserAsync([Roles.Intern]);
        var (adminId, admin)    = await CreateUserAsync([Roles.Admin, Roles.Intern]);
        var (_, untouchedAdmin) = await CreateUserAsync([Roles.Admin]);
        var id = await ReadIdAsync(await owner.PostAsJsonAsync($"/api/{type}", Shape(type, "Kayıt")));
        Assert.Contains(id, await ListIdsAsync(admin, $"/api/{type}"));

        await RemoveRoleAsync(adminId, Roles.Admin);

        Assert.DoesNotContain(id, await ListIdsAsync(admin, $"/api/{type}"));
        Assert.Contains(id, await ListIdsAsync(untouchedAdmin, $"/api/{type}"));
    }

    [Fact]
    public async Task AdminRoleRemoved_CannotReadOthersShapeById()
    {
        var (_, owner)       = await CreateUserAsync([Roles.Intern]);
        var (adminId, admin) = await CreateUserAsync([Roles.Admin, Roles.Intern]);
        var id = await ReadIdAsync(await owner.PostAsJsonAsync("/api/point", Shape("point", "Kayıt")));
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/point/{id}")).StatusCode);

        await RemoveRoleAsync(adminId, Roles.Admin);

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/point/{id}")).StatusCode);
    }

    // The demoted admin keeps an operator role, so only ownership can reject the call.
    [Theory]
    [InlineData("point",      "DELETE")]
    [InlineData("line",       "DELETE")]
    [InlineData("polygon",    "DELETE")]
    [InlineData("annotation", "DELETE")]
    [InlineData("poi",        "PUT")]
    [InlineData("poi",        "DELETE")]
    [InlineData("stop",       "PUT")]
    [InlineData("stop",       "DELETE")]
    public async Task AdminRoleRemoved_CannotChangeOthersRecord(string type, string method)
    {
        var operatorRole     = type switch { "poi" => Roles.PoiOperator, "stop" => Roles.TransitOperator, _ => Roles.Intern };
        var (_, owner)       = await CreateUserAsync([operatorRole]);
        var (adminId, admin) = await CreateUserAsync([Roles.Admin, operatorRole]);
        var routeId          = type == "stop" ? await CreateRouteAsync() : 0;

        object Body(string name) => type switch
        {
            "poi"  => new { name, workingHours = "09-18", wktGeometry = "POINT(29 41)", categoryId = 2 },
            "stop" => new { name, wktGeometry = "POINT(29 41)", transitRouteId = routeId },
            _      => Shape(type, name)
        };
        var url = type switch { "poi" => "/api/poi", "stop" => "/api/transit-stop", _ => $"/api/{type}" };
        var id  = await ReadIdAsync(await owner.PostAsJsonAsync(url, Body("İlk ad")));

        await RemoveRoleAsync(adminId, Roles.Admin);

        var request = new HttpRequestMessage(new HttpMethod(method), $"{url}/{id}");
        if (method == "PUT") request.Content = JsonContent.Create(Body("Yeni ad"));
        var response = await admin.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await WithDbAsync(async db =>
        {
            IQueryable<BaseEntity> set = type switch
            {
                "point"      => db.Points,
                "line"       => db.Lines,
                "polygon"    => db.Polygons,
                "annotation" => db.Annotations,
                "poi"        => db.Pois,
                _            => db.TransitStops
            };
            Assert.False((await set.SingleAsync(e => e.Id == id)).IsDeleted);
            if (type == "poi")  Assert.Equal("İlk ad", (await db.Pois.SingleAsync(p => p.Id == id)).Name);
            if (type == "stop") Assert.Equal("İlk ad", (await db.TransitStops.SingleAsync(s => s.Id == id)).Name);
        });
    }

    [Theory]
    [InlineData("wfs?typeName=tbl_point")]
    [InlineData("wms?typeName=tbl_point&bbox=0,0,1,1&width=10&height=10")]
    public async Task AdminRoleRemoved_GeoServerProxyFiltersToOwnRecords(string query)
    {
        var (adminId, admin) = await CreateUserAsync([Roles.Admin], ["heatmap_view"]);
        (await admin.GetAsync($"/api/proxy/geoserver/{query}")).EnsureSuccessStatusCode();
        Assert.DoesNotContain("UserId", _geoServer.LastCqlFilter);

        await RemoveRoleAsync(adminId, Roles.Admin);

        (await admin.GetAsync($"/api/proxy/geoserver/{query}")).EnsureSuccessStatusCode();
        Assert.Equal($"\"UserId\"={adminId} AND \"IsDeleted\"=false", _geoServer.LastCqlFilter);
    }

    [Fact]
    public async Task AdminRoleRemoved_BoundaryExemptionIsGone()
    {
        var (adminId, admin) = await CreateUserAsync([Roles.Admin, Roles.PoiOperator]);
        var otherBoundaryId  = await CreateBoundaryAsync(admin, OtherBoundary);
        await WithDbAsync(async db =>
        {
            db.UserGeoPermissions.Add(new UserGeoPermission { UserId = adminId, GeoPermissionId = otherBoundaryId });
            await db.SaveChangesAsync();
        });
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync("/api/poi", Poi(InsidePoint))).StatusCode);

        await RemoveRoleAsync(adminId, Roles.Admin);

        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync("/api/poi", Poi(InsidePoint))).StatusCode);
    }

    [Fact]
    public async Task AdminRoleRemoved_AdminEndpointGets403()
    {
        var (adminId, admin) = await CreateUserAsync([Roles.Admin]);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/admin/users")).StatusCode);

        await RemoveRoleAsync(adminId, Roles.Admin);

        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/admin/users")).StatusCode);
    }

    //  Other roles, permissions and team

    // The user keeps poi_create directly; only the removed role's boundary covered the point.
    [Fact]
    public async Task RoleWithOnlyCoveringBoundaryRemoved_CreateInsideIsRejected()
    {
        var (_, admin)       = await CreateUserAsync([Roles.Admin]);
        var boundaryId       = await CreateBoundaryAsync(admin, Boundary);
        var otherBoundaryId  = await CreateBoundaryAsync(admin, OtherBoundary);
        (await admin.PostAsync($"/api/geo-permission/role/{Roles.PoiOperator}/{boundaryId}", null)).EnsureSuccessStatusCode();
        var (userId, client) = await CreateUserAsync([Roles.PoiOperator], ["poi_create"]);
        (await admin.PostAsync($"/api/geo-permission/user/{userId}/{otherBoundaryId}", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/poi", Poi(InsidePoint))).StatusCode);

        await RemoveRoleAsync(userId, Roles.PoiOperator);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/poi", Poi(InsidePoint))).StatusCode);
    }

    [Fact]
    public async Task RoleRemoved_EndpointFromThatRoleGets403()
    {
        var (userId, client) = await CreateUserAsync([Roles.BasicUser]);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/poi")).StatusCode);

        await RemoveRoleAsync(userId, Roles.BasicUser);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/poi")).StatusCode);
    }

    // RolePermissions is seed data and survives the per-test reset, so the revoked row is put back.
    [Fact]
    public async Task PermissionRevokedFromRole_EndpointGets403()
    {
        var (_, client) = await CreateUserAsync([Roles.BasicUser]);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/poi")).StatusCode);

        var poiReadId = 0;
        await WithDbAsync(async db =>
        {
            var rolePermission = await db.RolePermissions
                .SingleAsync(rp => rp.RoleId == Roles.BasicUser && rp.Permission.Name == "poi_read");
            poiReadId = rolePermission.PermissionId;
            db.RolePermissions.Remove(rolePermission);
            await db.SaveChangesAsync();
        });
        try
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/poi")).StatusCode);
        }
        finally
        {
            await WithDbAsync(async db =>
            {
                db.RolePermissions.Add(new RolePermission { RoleId = Roles.BasicUser, PermissionId = poiReadId });
                await db.SaveChangesAsync();
            });
        }
    }

    [Fact]
    public async Task TeamChanged_TeamViewShowsNewTeam()
    {
        var teamA = await CreateTeamAsync("A");
        var teamB = await CreateTeamAsync("B");
        var (_, memberA)      = await CreateUserAsync([Roles.Intern], teamId: teamA);
        var (_, memberB)      = await CreateUserAsync([Roles.Intern], teamId: teamB);
        var (moverId, mover)  = await CreateUserAsync([Roles.Intern], teamId: teamA);
        var pointA = await ReadIdAsync(await memberA.PostAsJsonAsync("/api/point", Shape("point", "A")));
        var pointB = await ReadIdAsync(await memberB.PostAsJsonAsync("/api/point", Shape("point", "B")));
        Assert.Contains(pointA, await ListIdsAsync(mover, "/api/point?viewMode=team"));

        await WithDbAsync(async db =>
        {
            (await db.Users.SingleAsync(u => u.Id == moverId)).TeamId = teamB;
            await db.SaveChangesAsync();
        });

        var ids = await ListIdsAsync(mover, "/api/point?viewMode=team");
        Assert.Contains(pointB, ids);
        Assert.DoesNotContain(pointA, ids);
    }

    //  Helpers

    private Task RemoveRoleAsync(int userId, int roleId) => WithDbAsync(async db =>
    {
        db.UserRoles.Remove(await db.UserRoles.SingleAsync(ur => ur.UserId == userId && ur.RoleId == roleId));
        await db.SaveChangesAsync();
    });

    private static async Task<int> CreateBoundaryAsync(HttpClient admin, string wkt)
    {
        var response = await admin.PostAsJsonAsync("/api/geo-permission", new { name = "Test sınırı", wktGeometry = wkt });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GeoPermissionResponseDto>())!.Id;
    }

    private async Task<int> CreateRouteAsync()
    {
        var routeId = 0;
        await WithDbAsync(async db =>
        {
            var route = new TransitRoute { Name = "Hat 1", Color = "#ff0000" };
            db.TransitRoutes.Add(route);
            await db.SaveChangesAsync();
            routeId = route.Id;
        });
        return routeId;
    }

    private async Task<int> CreateTeamAsync(string name)
    {
        var id = 0;
        await WithDbAsync(async db =>
        {
            var team = new Team { Name = name };
            db.Teams.Add(team);
            await db.SaveChangesAsync();
            id = team.Id;
        });
        return id;
    }
}
