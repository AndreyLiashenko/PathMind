using PathMind.Core.Interfaces;
using PathMind.Messaging;
using PathMind.FuzzyTrainer.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSingleton(
    builder.Configuration.GetSection(KafkaOptions.SectionName).Get<KafkaOptions>() ?? new KafkaOptions());
builder.Services.AddSingleton<KafkaMessageBus>();
builder.Services.AddSingleton<IMessageBus>(serviceProvider => serviceProvider.GetRequiredService<KafkaMessageBus>());
builder.Services.AddHostedService<FuzzyRuleTrainerWorker>();

await builder.Build().RunAsync();
