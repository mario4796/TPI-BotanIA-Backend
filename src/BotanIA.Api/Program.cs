using BotanIA.Application.Auth;
using BotanIA.Application.Climate;
using BotanIA.Application.Plants;
using BotanIA.Infrastructure;
using BotanIA.Infrastructure.Climate;
using BotanIA.Infrastructure.PlantAnalysis;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("BotanIA")
    ?? throw new InvalidOperationException("Missing BotanIA ConnectionString.");

var openWeatherOptions = builder.Configuration
    .GetSection(OpenWeatherOptions.SectionName)
    .Get<OpenWeatherOptions>() ?? new OpenWeatherOptions();

builder.Services.AddControllers();
builder.Services.AddInfrastructure(
    connectionString,
    openWeatherOptions,
    Path.Combine(builder.Environment.ContentRootPath, "uploads", "plants"));
builder.Services.AddScoped<IWeatherService, WeatherService>();

builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IPlantClimateImpactService, PlantClimateImpactService>();
builder.Services.AddScoped<IPlantService, PlantService>();

builder.Services.Configure<LmStudioOptions>(builder.Configuration.GetSection("LmStudio"));

var jwtSettings = builder.Configuration.GetSection("JwtSettings");
var secretKey = jwtSettings["SecretKey"] ?? throw new InvalidOperationException("Missing JWT SecretKey configuration.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.IncludeErrorDetails = true;
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (context.Request.Cookies.TryGetValue("botania.auth", out var token))
                {
                    context.Token = token;
                }

                return Task.CompletedTask;
            }
        };
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings["Issuer"],
            ValidAudience = jwtSettings["Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey))
        };
    });

builder.Services.AddAuthorization();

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
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program;
