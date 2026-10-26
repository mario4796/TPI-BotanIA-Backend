using BotanIA.Application.Auth;
using BotanIA.Application.Climate;
using BotanIA.Application.Plants;
using BotanIA.Application.Users;
using BotanIA.Infrastructure;
using BotanIA.Infrastructure.Climate;
using BotanIA.Infrastructure.PlantAnalysis;
using BotanIA.Application.Notifications;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Locations;
using BotanIA.Application.Nurseries;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("BotanIA")
    ?? throw new InvalidOperationException("Missing BotanIA ConnectionString.");

var openWeatherOptions = builder.Configuration
    .GetSection(OpenWeatherOptions.SectionName)
    .Get<OpenWeatherOptions>() ?? new OpenWeatherOptions();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "BotanIA API",
        Version = "v1",
        Description = "API para autenticación, gestión de plantas y consulta de información climática."
    });
    options.AddSecurityDefinition("botania.auth", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Cookie,
        Name = "botania.auth",
        Description = "Cookie HttpOnly creada por POST /api/accounts/login. Swagger UI la envía automáticamente después de un login exitoso."
    });

    var xmlDocumentation = Path.Combine(AppContext.BaseDirectory, "BotanIA.Api.xml");
    options.IncludeXmlComments(xmlDocumentation);
});
builder.Services.AddInfrastructure(
    connectionString,
    openWeatherOptions,
    Path.Combine(builder.Environment.ContentRootPath, "uploads", "plants"));
builder.Services.AddScoped<IWeatherService, WeatherService>();

builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IPlantClimateImpactService, PlantClimateImpactService>();
builder.Services.AddScoped<IPlantService, PlantService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<ILocationService, LocationService>();
builder.Services.AddScoped<INurseriesService, NurseriesService>();

builder.Services.Configure<LmStudioOptions>(builder.Configuration.GetSection("LmStudio"));
builder.Services.Configure<PlantNetOptions>(builder.Configuration.GetSection(PlantNetOptions.SectionName));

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

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "BotanIA API v1");
        options.DocumentTitle = "BotanIA API";
        options.DisplayRequestDuration();
    });
}

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}
app.UseCors("Angular");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program;
