using Amazon.S3;
using Amazon.S3.Model;
using ApiGatewayTickets.Hubs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;

namespace ApiGatewayTickets.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize] // Protegido por JWT
    public class GatewayController : ControllerBase
    {
        private readonly IAmazonS3 _s3Client;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IHubContext<TicketsHub> _hubContext;

        public GatewayController(IAmazonS3 s3Client, IHttpClientFactory httpClientFactory, IHubContext<TicketsHub> hubContext)
        {
            _s3Client = s3Client;
            _httpClientFactory = httpClientFactory;
            _hubContext = hubContext;
        }

        [HttpGet("obtener-url-subida")]
        public IActionResult ObtenerUrlMinio()
        {
            var uid = Guid.NewGuid().ToString("N");
            var nombreArchivo = $"ticket_audio_{uid}.wav";

            var request = new GetPreSignedUrlRequest
            {
                BucketName = "audios-stt",
                Key = nombreArchivo,
                Verb = HttpVerb.PUT,
                Expires = DateTime.UtcNow.AddMinutes(5)
            };

            // 1 Generar la URL
            var urlGenerada = _s3Client.GetPreSignedURL(request);

            // 2 Forzamos HTTP quitando la 's' si Amazon la puso por terquedad
            urlGenerada = urlGenerada.Replace("https://", "http://");

            return Ok(new
            {
                urlPreFirmada = urlGenerada,
                uidArchivo = nombreArchivo
            });
        }

        public record IniciarProcesoWebRequest(string UidArchivo);

        // 1 Este reemplaza al anterior  Llama al Gestor de verdad
        [HttpPost("iniciar-procesamiento")]
        public async Task<IActionResult> IniciarProcesamiento([FromBody] IniciarProcesoWebRequest request)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var ticketId = $"TKT-{new Random().Next(1000, 9999)}";

            var clienteGestor = _httpClientFactory.CreateClient("GestorClient");
            var payload = new { UsuarioId = userId, UidArchivo = request.UidArchivo, TicketId = ticketId };

            // Llamada HTTP REST al Gestor (Paso 1)
            var respuestaGestor = await clienteGestor.PostAsJsonAsync("api/tickets/iniciar", payload);

            if (!respuestaGestor.IsSuccessStatusCode)
                return StatusCode(500, "Error crítico: El Gestor de tickets no está disponible.");

            // Retornamos el 202 Previsto liberando el navegador inmediatamente (Paso 2)
            return Accepted(new
            {
                mensaje = "Audio recibido y encolado. Liberando red.",
                ticketId = ticketId
            });
        }

        public record NotificacionInternaRequest(string TicketId, string UsuarioId, string Estado, string Mensaje, string DatosJson);

        // 2. NUEVO ENDPOINT: El Gestor llama aquí desde su Consumer para disparar el SignalR (Paso 3)
        [HttpPost("notificar-usuario")]
        [AllowAnonymous] // Interno entre microservicios
        public async Task<IActionResult> NotificarUsuario([FromBody] NotificacionInternaRequest peticion)
        {
            // se localiza el WebSocket del usuario y empujamos la alerta en tiempo real
            await _hubContext.Clients.User(peticion.UsuarioId).SendAsync(
                "RecibirNotificacionTicket",
                peticion.TicketId,
                peticion.Estado,
                peticion.Mensaje,
                peticion.DatosJson
            );

            return Ok();
        }
    }
}