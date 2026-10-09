using BotanIA.Infrastructure;
using BotanIA.Infrastructure.PlantAnalysis;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("BotanIA")
    ?? throw new InvalidOperationException("Falta ConnectionStrings:BotanIA.");

builder.Services.AddControllers();
builder.Services.Configure<LmStudioOptions>(builder.Configuration.GetSection("LmStudio"));
builder.Services.AddInfrastructure(connectionString);
builder.Services.AddCors(options =>
{
    options.AddPolicy("Angular", policy =>
        policy.WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [])
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials());
});

var app = builder.Build();

app.UseHttpsRedirection();
app.UseCors("Angular");
app.MapControllers();

app.Run();

public partial class Program;
