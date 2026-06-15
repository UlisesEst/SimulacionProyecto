namespace GestorTickets.Contracts
{
    // 1 Del Gestor al servicio de Transcripción (Whisper)
    public record TranscribirAudioComando(string TicketId, string UidArchivo);

    // 2 Del servicio de Transcripción al Orquestador LLM (Qwen)
    public record AnalizarTextoComando(string TicketId, string TextoTranscrito);

    // 3 Del Orquestador LLM de regreso al Gestor (Para el SignalR)
    public record TicketProcesadoPorOrquestadorEvento(string TicketId, string Estado);
}