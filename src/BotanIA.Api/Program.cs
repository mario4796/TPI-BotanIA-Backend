using BotanIA.Application.Climate;
using BotanIA.Application.Plants;
using BotanIA.Infrastructure;
using BotanIA.Infrastructure.Climate;
using BotanIA.Infrastructure.PlantAnalysis;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("BotanIA")
    ?? throw new InvalidOperationException("Falta ConnectionStrings:BotanIA.");
var openWeatherOptions = builder.Configuration
    .GetSection(OpenWeatherOptions.SectionName)
    .Get<OpenWeatherOptions>() ?? new OpenWeatherOptions();

builder.Services.AddControllers();
builder.Services.AddInfrastructure(
    connectionString,
    openWeatherOptions,
    Path.Combine(builder.Environment.ContentRootPath, "uploads", "plants"));
builder.Services.AddScoped<IWeatherService, WeatherService>();
builder.Services.AddScoped<IPlantService, PlantService>();
builder.Services.Configure<LmStudioOptions>(builder.Configuration.GetSection("LmStudio"));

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
