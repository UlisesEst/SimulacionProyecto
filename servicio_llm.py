import pika
import json
import time
from pymongo import MongoClient

print(" [Servicio LLM - Qwen 2.5] Iniciando...")

mongo_client = MongoClient("mongodb://admin:secretpassword@localhost:27017/")
collection = mongo_client["TicketsDB"]["tickets_temp"]

connection = pika.BlockingConnection(pika.ConnectionParameters('localhost', credentials=pika.PlainCredentials('guest', 'guest')))
channel = connection.channel()

# Escucha comandos del STT
exchange_entrada = "GestorTickets.Contracts:AnalizarTextoComando"
# Envía el aviso final de regreso a C#
exchange_salida = "GestorTickets.Contracts:TicketProcesadoPorOrquestadorEvento"

channel.queue_declare(queue="cola_llm", durable=True)
channel.exchange_declare(exchange=exchange_entrada, exchange_type='fanout', durable=True)
channel.queue_bind(exchange=exchange_entrada, queue="cola_llm")

def procesar_texto(ch, method, properties, body):
    datos = json.loads(body)
    ticket_id = datos.get("ticketId") or datos.get("TicketId")
    texto = datos.get("textoTranscrito") or datos.get("TextoTranscrito")
    
    print(f"\n[LLM] Recibido texto de Ticket: {ticket_id}")
    print(f" Texto a analizar: '{texto}'")
    print(" Simulando modelo Qwen 2.5 estructurando JSON...")
    time.sleep(3) # Simula el tiempo del LLM
    
    estado_ia = "FaltanCampos"
    resultado_llm = {"camposRequeridos": ["Maquina", "LineaProduccion"]}
    
    # 1. Actualizamos MongoDB con el resultado final
    collection.update_one(
        {"_id": ticket_id}, 
        {"$set": {"Estado": estado_ia, "ResultadoLLM": resultado_llm}}
    )
    print(" [MongoDB] Ticket actualizado con JSON estructurado.")
    
    # 2. Avisamos al Gestor (C#) para que dispare el SignalR
    respuesta_csharp = {"TicketId": ticket_id, "Estado": estado_ia}
    channel.exchange_declare(exchange=exchange_salida, exchange_type='fanout', durable=True)
    channel.basic_publish(
        exchange=exchange_salida, routing_key='', body=json.dumps(respuesta_csharp),
        properties=pika.BasicProperties(content_type='application/json')
    )
    print(" [RabbitMQ] Evento final enviado de regreso al Gestor.")
    ch.basic_ack(delivery_tag=method.delivery_tag)

channel.basic_consume(queue="cola_llm", on_message_callback=procesar_texto)
print(" Esperando textos...")
channel.start_consuming()