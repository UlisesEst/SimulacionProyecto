using GestorTickets.Contracts;
using GestorTickets.Models;
using MassTransit;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace GestorTickets.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class TicketsController : ControllerBase
    {
        private readonly IMongoCollection<TicketDocument> _mongoCollection;
        private readonly IPublishEndpoint _publishEndpoint;

        public TicketsController(IMongoCollection<TicketDocument> mongoCollection, IPublishEndpoint publishEndpoint)
        {
            _mongoCollection = mongoCollection;
            _publishEndpoint = publishEndpoint;
        }

        public record PeticionGateway(string UsuarioId, string UidArchivo, string TicketId);

        [HttpPost("iniciar")]
        public async Task<IActionResult> IniciarTicket([FromBody] PeticionGateway peticion)
        {
            // 1. Guardar estado inicial en MongoDB
            var nuevoTicket = new TicketDocument
            {
                TicketId = peticion.TicketId,
                UsuarioId = peticion.UsuarioId,
                UidArchivo = peticion.UidArchivo,
                Estado = "Procesando"
            };
            await _mongoCollection.InsertOneAsync(nuevoTicket);
            Console.WriteLine($"🔹 [MongoDB] Ticket {peticion.TicketId} guardado con estado 'Procesando'.");

            // 2 Publicar comando en RabbitMQ 
            await _publishEndpoint.Publish(new TranscribirAudioComando(
                peticion.TicketId,
                peticion.UidArchivo
            ));
            Console.WriteLine($"🚀 [RabbitMQ] Comando de transcripción enviado para el archivo {peticion.UidArchivo}.");

            // Responder OK al Gateway para que este libere al cliente con el 202
            return Ok();
        }
    }
}