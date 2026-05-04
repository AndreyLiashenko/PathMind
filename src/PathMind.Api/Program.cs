using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Hosting;
using PathMind.Core.Interfaces;
using PathMind.FuzzyAdaptive;
using PathMind.Graph;
using PathMind.ML;
using PathMind.Messaging;
using PathMind.Persistence;
using PathMind.Routing;
using PathMind.Simulation;
using PathMind.Api.Services;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseUrls(builder.Configuration[WebHostDefaults.ServerUrlsKey] ?? "http://localhost:5000");

builder.Services.AddCors(options =>
{
    options.AddPolicy(
        "PathMindUi",
        policy => policy
            .WithOrigins("http://localhost:4200", "http://localhost:4201")
            .AllowAnyHeader()
            .AllowAnyMethod());
});

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste the JWT access token here."
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});
builder.Services.AddSingleton(builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions());
builder.Services.AddSingleton(
    builder.Configuration.GetSection(KafkaOptions.SectionName).Get<KafkaOptions>() ?? new KafkaOptions());
builder.Services.AddDbContext<PathMindDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("PathMind")));
builder.Services.AddSingleton<PasswordHashingService>();
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ISubscriptionService, SubscriptionService>();
var jwtOptions = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddSingleton<InMemoryMessageBus>();
builder.Services.AddSingleton<KafkaMessageBus>();
builder.Services.AddSingleton<IMessageLog>(serviceProvider => serviceProvider.GetRequiredService<InMemoryMessageBus>());
builder.Services.AddSingleton<IMessageBus>(serviceProvider => new FanOutMessageBus(
    serviceProvider.GetRequiredService<InMemoryMessageBus>(),
    serviceProvider.GetRequiredService<KafkaMessageBus>()));
builder.Services.AddSingleton(serviceProvider =>
{
    var configuration = serviceProvider.GetRequiredService<IConfiguration>();
    var environment = serviceProvider.GetRequiredService<IHostEnvironment>();
    var graphPath = configuration["Graphs:Path"] ?? Path.Combine("..", "..", "data", "graphs");
    return new GraphStorageOptions(Path.GetFullPath(Path.Combine(environment.ContentRootPath, graphPath)));
});
builder.Services.AddSingleton<JsonRoadGraphLoader>();
builder.Services.AddSingleton<JsonGraphCatalog>(serviceProvider =>
{
    var configuration = serviceProvider.GetRequiredService<IConfiguration>();
    var defaultGraph = configuration["Graphs:DefaultGraph"];
    var rootedGraphPath = serviceProvider.GetRequiredService<GraphStorageOptions>().RootPath;

    return new JsonGraphCatalog(rootedGraphPath, defaultGraph, serviceProvider.GetRequiredService<JsonRoadGraphLoader>());
});
builder.Services.AddSingleton<OsmGraphImportService>();
builder.Services.AddSingleton<IRoadGraph>(serviceProvider => serviceProvider.GetRequiredService<JsonGraphCatalog>());
builder.Services.AddSingleton<IGraphCatalog>(serviceProvider => serviceProvider.GetRequiredService<JsonGraphCatalog>());
builder.Services.AddSingleton<FuzzyInferenceEngine>();
builder.Services.AddSingleton<IAdaptiveEdgeWeightService, AdaptiveEdgeWeightService>();
builder.Services.AddSingleton(serviceProvider =>
{
    var configuration = serviceProvider.GetRequiredService<IConfiguration>();
    var environment = serviceProvider.GetRequiredService<IHostEnvironment>();
    var modelPath = configuration["ML:ModelPath"] ?? Path.Combine("..", "..", "models", "tgnn-edge-speed.onnx");
    var metadataPath = configuration["ML:MetadataPath"] ?? Path.Combine("..", "..", "models", "tgnn-edge-speed.metadata.json");

    return new MlModelOptions
    {
        ModelPath = Path.GetFullPath(Path.Combine(environment.ContentRootPath, modelPath)),
        MetadataPath = Path.GetFullPath(Path.Combine(environment.ContentRootPath, metadataPath))
    };
});
builder.Services.AddSingleton<IEdgeSpeedPredictionService, OnnxEdgeSpeedPredictionService>();
builder.Services.AddSingleton(serviceProvider =>
{
    var configuration = serviceProvider.GetRequiredService<IConfiguration>();
    var environment = serviceProvider.GetRequiredService<IHostEnvironment>();
    var modelPath = configuration["ML:NodeTgnn:ModelPath"] ?? Path.Combine("..", "..", "models", "irpin_tgnn_best.onnx");
    var metadataPath = configuration["ML:NodeTgnn:MetadataPath"] ?? Path.Combine("..", "..", "models", "irpin_tgnn_metadata.json");

    return new NodeTgnnModelOptions
    {
        ModelPath = Path.GetFullPath(Path.Combine(environment.ContentRootPath, modelPath)),
        MetadataPath = Path.GetFullPath(Path.Combine(environment.ContentRootPath, metadataPath))
    };
});
builder.Services.AddSingleton<INodeTgnnPredictionService, OnnxNodeTgnnPredictionService>();
builder.Services.AddSingleton<IRoutingEngine, RoutingEngine>();
builder.Services.AddSingleton<ITrafficSimulationService, TrafficSimulationService>();
builder.Services.AddHostedService<AdaptiveMessagingConsumerService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<PathMindDbContext>();
    await dbContext.Database.MigrateAsync();
    await PathMindDataSeeder.SeedAsync(dbContext);
}

app.UseSwagger();
app.UseSwaggerUI();

app.UseCors("PathMindUi");
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    service = "PathMind.Api",
    graph = app.Services.GetRequiredService<IGraphCatalog>().ActiveGraphName
}));

app.MapControllers();

app.Run();

public partial class Program;
