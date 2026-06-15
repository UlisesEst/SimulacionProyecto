using GestorTickets.Contracts;
using GestorTickets.Models;
using MassTransit;
using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Driver;
using System.Net.Http.Json;

namespace GestorTickets.Consumers
{
    public class TicketProcesadoConsumer : IConsumer<TicketProcesadoPorOrquestadorEvento>
    {
        private readonly IMongoCollection<TicketDocument> _mongoCollection;
        private readonly IHttpClientFactory _httpClientFactory;

        public TicketProcesadoConsumer(IMongoCollection<TicketDocument> mongoCollection, IHttpClientFactory httpClientFactory)
        {
            _mongoCollection = mongoCollection;
            _httpClientFactory = httpClientFactory;
        }

        public async Task Consume(ConsumeContext<TicketProcesadoPorOrquestadorEvento> context)
        {
            var evento = context.Message;
            Console.WriteLine($"📥 [RabbitMQ Consumer] Respuesta del Orquestador recibida para Ticket: {evento.TicketId}");

            // 1. Extraer el documento actualizado de MongoDB
            var filtro = Builders<TicketDocument>.Filter.Eq(t => t.TicketId, evento.TicketId);
            var ticket = await _mongoCollection.Find(filtro).FirstOrDefaultAsync();

            if (ticket == null) return;

            // Convertimos el BsonDocument de MongoDB a un formato JSON legible de texto para mandarlo
            string jsonEstructurado = ticket.ResultadoLLM != null
                ? ticket.ResultadoLLM.ToJson(new JsonWriterSettings { OutputMode = JsonOutputMode.RelaxedExtendedJson })
                : "{}";

            // 2. Preparar el paquete para reenviar al ApiGateway
            var payloadNotificacion = new
            {
                TicketId = ticket.TicketId,
                UsuarioId = ticket.UsuarioId,
                Estado = evento.Estado, // FaltanCampos o TicketEstructurado
                Mensaje = evento.Estado == "FaltanCampos"
                    ? "El sistema requiere campos adicionales."
                    : "Tu reporte ha sido estructurado por la IA con éxito.",
                DatosJson = jsonEstructurado
            };

            // 3. Hacer el POST REST de regreso al ApiGateway
            var clienteHttp = _httpClientFactory.CreateClient("GatewayClient");
            await clienteHttp.PostAsJsonAsync("api/gateway/notificar-usuario", payloadNotificacion);
            Console.WriteLine($"🔗 [HTTP REST] Notificación enviada al ApiGateway para empuje por SignalR.");
        }
    }
}