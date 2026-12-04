using BackendApi.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace BackendApi.Hubs;

[Authorize]
public sealed class RouteSimulationHub : Hub
{
    private readonly IAuthorizationService _authorizationService;
    private readonly AppDbContext          _context;

    public RouteSimulationHub(IAuthorizationService authorizationService, AppDbContext context)
    {
        _authorizationService = authorizationService;
        _context              = context;
    }

    public static string GroupName(int routeId) => $"route-{routeId}";

    public async Task JoinRoute(int routeId)
    {
        // Checked per call against the DB: an open connection keeps the claims it connected with.
        var authorization = await _authorizationService.AuthorizeAsync(Context.User!, "transit_stop_read");
        if (!authorization.Succeeded)
            throw new HubException("Bu güzergahı görüntüleme yetkiniz yok.");

        var routeExists = await _context.TransitRoutes.AnyAsync(r => r.Id == routeId && !r.IsDeleted);
        if (!routeExists)
            throw new HubException("Güzergah bulunamadı.");

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(routeId));
    }

    public Task LeaveRoute(int routeId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(routeId));
}
