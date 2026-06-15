using GestorTickets.Consumers;
using MassTransit;
using MongoDB.Driver;

var builder = WebApplication.CreateBuilder(args);

// 1 CONFIGURACIÓN DE MONGODB (BD Temp)
builder.Services.AddSingleton<IMongoClient>(sp =>
    new MongoClient("mongodb://admin:secretpassword@localhost:27017"));

builder.Services.AddScoped(sp =>
{
    var cliente = sp.GetRequiredService<IMongoClient>();
    return cliente.GetDatabase("TicketsDB").GetCollection<GestorTickets.Models.TicketDocument>("tickets_temp");
});

// 2 CLIENTE HTTP PARA LLAMAR DE REGRESO AL APIGATEWAY
builder.Services.AddHttpClient("GatewayClient", cliente =>
{
    cliente.BaseAddress = new Uri("http://localhost:5000/"); // Puerto del ApiGateway
});

// 3 CONFIGURACIÓN DE MASSTRANSIT (RabbitMQ) + CONSUMER
builder.Services.AddMassTransit(x =>
{
    // Registramos el consumidor que escuchará cuando el micro de la LLM responda
    x.AddConsumer<TicketProcesadoConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host("localhost", "/", h => { h.Username("guest"); h.Password("guest"); });

        
        // Permite que Python lea y mande JSON limpio sin "sobres" de .NET
        cfg.UseRawJsonSerializer();

        cfg.ConfigureEndpoints(context);
    });
});

builder.Services.AddControllers();
var app = builder.Build();
app.MapControllers();

app.Run("http://localhost:5001"); // Corre en el puerto 5001