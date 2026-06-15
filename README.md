#  Simulador de Tickets Industriales (PoC Arquitectura Distribuida)

Este repositorio contiene una Prueba de Concepto (PoC) de una arquitectura de microservicios orientada a eventos (**Event-Driven Choreography**) para el procesamiento de reportes de fallas automotrices. El sistema utiliza un pipeline asíncrono para transcribir audios y estructurar datos mediante IA, notificando al cliente en tiempo real.

---

##  Arquitectura del Sistema (Coreografía)

El sistema abandona el enfoque monolítico y el anti-patrón de "Cola Compartida" para implementar un pipeline de procesamiento basado en eventos. Los reportes viajan a través de múltiples microservicios especializados, funcionando como una línea de ensamblaje digital donde cada componente hace su trabajo y pasa la estafeta a través de **Exchanges y Colas dedicadas** en RabbitMQ.

###  Componentes del Pipeline

1. **WebApp (HTML/JS):** Cliente frontal que se comunica vía HTTP y WebSockets (SignalR). Envía archivos directamente a MinIO mediante URLs prefirmadas (Patrón Valet Key).
2. **ApiGateway (.NET C#):** El "Backend For Frontend". Maneja la autenticación (JWT), la generación de URLs seguras y actúa como puente de notificaciones Push hacia el cliente.
3. **Gestor de Tickets (.NET C#):** Microservicio enrutador inicial. Crea el documento inicial en MongoDB, publica el comando de trabajo en RabbitMQ (`TranscribirAudioComando`) y libera la conexión HTTP del usuario (`202 Accepted`).
4. **Worker STT (Python - Whisper):** Escucha de forma exclusiva la `cola_stt`. Extrae el archivo, simula la transcripción a texto, actualiza el documento en MongoDB y pasa la estafeta publicando un `AnalizarTextoComando`.
5. **Worker LLM (Python - Qwen 2.5):** Escucha de forma exclusiva la `cola_llm`. Analiza el texto para extraer entidades (Máquina, Línea) en formato JSON, actualiza la base de datos y emite el evento final de regreso al Gestor para disparar el SignalR.

###  Estrategia de Base de Datos (Documento Único Embebido)

Para optimizar el rendimiento y evitar consultas complejas (*Joins/$lookup*), se utiliza un modelo de **Documento Anidado** en MongoDB. El ticket no se fragmenta; un único documento JSON en la colección `tickets_temp` va mutando y enriqueciéndose conforme avanza por el pipeline.

---

##  Requisitos Previos

Antes de ejecutar el proyecto, asegúrate de tener instalado:
* **Docker Desktop** (Para levantar la infraestructura de RabbitMQ, MongoDB y MinIO).
* **.NET SDK 10 / 8** (Para compilar y correr el Gateway y el Gestor).
* **Python 3.10+** (Para ejecutar los workers de IA).

---

##  Guía de Ejecución Local

Para levantar el ecosistema completo, abre diferentes terminales y sigue este orden estricto:

### Paso 1: Levantar la Infraestructura (Docker)
En la raíz del proyecto, donde se encuentra el archivo `docker-compose.yml`:
```bash
docker-compose up -d
```

Paso 2: Instalar Dependencias de Python
Bash:
pip install pika pymongo

Paso 3: Iniciar los Workers de IA (Python)
Abre dos terminales separadas dentro de la carpeta src_python:

Terminal A (STT): python servicio_stt.py

Terminal B (LLM): python servicio_llm.py

Paso 4: Levantar el Backend (.NET) LEVANTAR CON VS EJCUTNADO EL BOTON HTTP:
Abre otras dos terminales para los servicios en C#:

Terminal C (Gestor): Ve a la carpeta del Gestor de Tickets y ejecuta dotnet run (Puerto 5001).

Terminal D (Gateway): Ve a la carpeta del ApiGateway y ejecuta dotnet run (Puerto 5000).

Paso 5: Probar el Flujo
Abre el archivo index.html de la carpeta src_web en tu navegador.

Haz clic en "Iniciar Sesión".

Sube un archivo de audio de prueba (.wav o .mp3).

Observa cómo los mensajes "saltan" entre terminales hasta devolver la notificación a la interfaz.

Procesamiento Asíncrono y Alta Concurrencia (Non-Blocking I/O)
La presente simulación utiliza un enfoque síncrono (pika con time.sleep) para fines de demostración local. Sin embargo, la arquitectura está diseñada para soportar procesamiento asíncrono de alto rendimiento al integrarse con APIs en la Nube:

Desencolado Múltiple: Utilizando librerías como aio-pika y configurando el prefetch_count, los microservicios pueden extraer lotes de mensajes simultáneamente.

Delegación sin Bloqueo: Al enviar peticiones a los modelos de Whisper o Qwen, el uso de await libera el hilo principal, permitiendo que el worker procese el siguiente ticket mientras espera la respuesta de la red.

Tolerancia a Picos de Carga: El sistema no se satura por picos de usuarios; el Gateway libera los navegadores instantáneamente y RabbitMQ retiene la carga de forma segura, respetando los límites de cuota (Rate Limiting) de los proveedores de IA externos sin pérdida de datos.

Compatibilidad Políglota: El motor de .NET (MassTransit) está configurado con UseRawJsonSerializer() para emitir JSON puro, eliminando los metadatos propietarios de C# y garantizando una comunicación fluida y nativa con Python.

