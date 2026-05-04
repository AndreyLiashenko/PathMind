using Microsoft.AspNetCore.Hosting;
using Microsoft.OpenApi.Models;
using PathMind.Core.Interfaces;
using PathMind.Graph;
using PathMind.Messaging;
using PathMind.Routing;
using PathMind.Simulation;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseUrls(builder.Configuration[WebHostDefaults.ServerUrlsKey] ?? "http://localhost:5001");

builder.Services.AddCors(options =>
{
    options.AddPolicy(
        "PathMindUi",
        policy => policy
            .WithOrigins("http://localhost:4200")
            .AllowAnyHeader()
            .AllowAnyMethod());
});

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "PathMind Simulation API",
        Version = "v1"
    });
});

builder.Services.AddSingleton(
    builder.Configuration.GetSection(KafkaOptions.SectionName).Get<KafkaOptions>() ?? new KafkaOptions());
builder.Services.AddSingleton<KafkaMessageBus>();
builder.Services.AddSingleton<IMessageBus>(serviceProvider => serviceProvider.GetRequiredService<KafkaMessageBus>());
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
builder.Services.AddSingleton<IRoadGraph>(serviceProvider => serviceProvider.GetRequiredService<JsonGraphCatalog>());
builder.Services.AddSingleton<IGraphCatalog>(serviceProvider => serviceProvider.GetRequiredService<JsonGraphCatalog>());
builder.Services.AddSingleton<IRoutingEngine, RoutingEngine>();
builder.Services.AddSingleton<ITrafficSimulationService, TrafficSimulationService>();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();
app.UseCors("PathMindUi");
app.MapControllers();

app.Run();
