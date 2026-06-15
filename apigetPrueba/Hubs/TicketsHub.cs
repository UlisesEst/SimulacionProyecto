using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ApiGatewayTickets.Hubs
{
    [Authorize]
    public class TicketsHub : Hub
    {
        // No necesitamos métodos aquí, el Gateway empuja los datos desde el Controller.
    }
}