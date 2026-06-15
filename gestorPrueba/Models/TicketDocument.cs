using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace GestorTickets.Models
{
    // Ignorar campos que C# no conozca para evitar crasheos
    [BsonIgnoreExtraElements]
    public class TicketDocument
    {
        [BsonId]
        public string TicketId { get; set; }

        public string UsuarioId { get; set; }

        public string UidArchivo { get; set; }

        public string Estado { get; set; }

        // Agregamos la nueva propiedad que inyectó el STT
        public string? TextoTranscrito { get; set; }

        public BsonDocument? ResultadoLLM { get; set; }
    }
}