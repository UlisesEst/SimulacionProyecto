import pika
import json
import time
from pymongo import MongoClient

print(" [Servicio STT - Whisper] Iniciando...")

mongo_client = MongoClient("mongodb://admin:secretpassword@localhost:27017/")
collection = mongo_client["TicketsDB"]["tickets_temp"]

connection = pika.BlockingConnection(pika.ConnectionParameters('localhost', credentials=pika.PlainCredentials('guest', 'guest')))
channel = connection.channel()

# Escucha comandos de C#
exchange_entrada = "GestorTickets.Contracts:TranscribirAudioComando"
# Envía comandos al LLM
exchange_salida = "GestorTickets.Contracts:AnalizarTextoComando"

channel.queue_declare(queue="cola_stt", durable=True)
channel.exchange_declare(exchange=exchange_entrada, exchange_type='fanout', durable=True)
channel.queue_bind(exchange=exchange_entrada, queue="cola_stt")

def procesar_audio(ch, method, properties, body):
    datos = json.loads(body)
    ticket_id = datos.get("ticketId") or datos.get("TicketId")
    archivo = datos.get("uidArchivo") or datos.get("UidArchivo")
    
    print(f"\n [STT] Recibido audio de Ticket: {ticket_id}")
    print(" Simulando modelo Whisper transcribiendo...")
    time.sleep(3) # Simula el tiempo de Whisper
    
    texto_simulado = "El motor principal se sobrecalentó y arrojó la alarma código 45."
    
    # 1. Actualizamos MongoDB: mismo documento, nuevo estado y el texto
    collection.update_one(
        {"_id": ticket_id}, 
        {"$set": {"Estado": "Analizando Texto", "TextoTranscrito": texto_simulado}}
    )
    print(" [MongoDB] Estado actualizado a 'Analizando Texto'.")
    
    # 2. Pasamos la estafeta al LLM
    mensaje_llm = {"TicketId": ticket_id, "TextoTranscrito": texto_simulado}
    channel.exchange_declare(exchange=exchange_salida, exchange_type='fanout', durable=True)
    channel.basic_publish(
        exchange=exchange_salida, routing_key='', body=json.dumps(mensaje_llm),
        properties=pika.BasicProperties(content_type='application/json')
    )
    print(" [RabbitMQ] Texto enviado a la cola del LLM.")
    ch.basic_ack(delivery_tag=method.delivery_tag)

channel.basic_consume(queue="cola_stt", on_message_callback=procesar_audio)
print(" Esperando audios...")
channel.start_consuming()