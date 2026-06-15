using Amazon.S3;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using ApiGatewayTickets.Hubs;

var builder = WebApplication.CreateBuilder(args);

// 1 configuracion de coors (Para que la WebApp local pueda conectarse)
builder.Services.AddCors(options => {
    options.AddPolicy("PermitirWeb", policy =>
        policy.SetIsOriginAllowed(_ => true)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials());
});

// 2 configuracion del JWT (Seguridad)
var claveSecreta = Encoding.UTF8.GetBytes("ClaveSuperSecretaParaDesarrolloArquitectura2026!");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opciones =>
    {
        opciones.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(claveSecreta),
            ValidateIssuer = false,
            ValidateAudience = false
        };

        // Extraer el token de la URL para SignalR
        opciones.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hub-tickets"))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            }
        };
    });

// 3 configuracion de minIO (SDK de Amazon S3)
builder.Services.AddSingleton<IAmazonS3>(sp =>
{
    var config = new AmazonS3Config
    {
        ServiceURL = "http://localhost:9000",
        ForcePathStyle = true,
        AuthenticationRegion = "us-east-1",
        UseHttp = true // <--- ¡ESTA LÍNEA APAGA EL FORZADO DE HTTPS! para que la web no bloque la subida 
    };
    return new AmazonS3Client("admin", "secretpassword", config);
});

// 4 cliente http hacia el gestor (Comunicación síncrona interna)
builder.Services.AddHttpClient("GestorClient", cliente =>
{
    // Cuando uses Docker network, será algo como "http://gestor_tickets:80/"
    cliente.BaseAddress = new Uri("http://localhost:5001/");
});

builder.Services.AddSignalR();
builder.Services.AddControllers();

var app = builder.Build();

app.UseCors("PermitirWeb");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHub<TicketsHub>("/hub-tickets");

app.Run("http://localhost:5000"); // Forzamos este puerto para que coincida con el HTML