using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PathMind.Core.Interfaces;
using PathMind.Core.Models.Messaging;
using PathMind.FuzzyAdaptive;
using PathMind.Messaging;

namespace PathMind.FuzzyTrainer.Worker;

public sealed class FuzzyRuleTrainerWorker : BackgroundService
{
    private readonly KafkaOptions _options;
    private readonly IMessageBus _messageBus;
    private readonly ILogger<FuzzyRuleTrainerWorker> _logger;
    private AdaptivePhaseSpaceClusterer _clusterer = new();
    private string? _activeGraphName;

    public FuzzyRuleTrainerWorker(
        KafkaOptions options,
        IMessageBus messageBus,
        ILogger<FuzzyRuleTrainerWorker> logger)
    {
        _options = options;
        _messageBus = messageBus;
        _logger = logger;
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Fuzzy trainer worker is disabled.");
            return Task.CompletedTask;
        }

        return Task.Run(() => ConsumeLoop(stoppingToken), stoppingToken);
    }

    private void ConsumeLoop(CancellationToken stoppingToken)
    {
        EnsureTopicsExist([
            MessageTopics.GraphLoaded,
            MessageTopics.TrafficUpdates,
            MessageTopics.FuzzyRules
        ]);

        using var consumer = new ConsumerBuilder<Ignore, string>(new ConsumerConfig
        {
            BootstrapServers = _options.BootstrapServers,
            GroupId = "pathmind-fuzzy-trainer",
            AutoOffsetReset = AutoOffsetReset.Latest,
            AllowAutoCreateTopics = true
        }).Build();

        consumer.Subscribe([
            MessageTopics.GraphLoaded,
            MessageTopics.TrafficUpdates
        ]);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                ConsumeResult<Ignore, string>? result;

                try
                {
                    result = consumer.Consume(stoppingToken);
                }
                catch (ConsumeException exception)
                {
                    _logger.LogWarning(exception, "Failed to consume Kafka message.");
                    continue;
                }

                if (result?.Message?.Value is not { Length: > 0 } payload)
                {
                    continue;
                }

                switch (result.Topic)
                {
                    case MessageTopics.GraphLoaded:
                        ResetForGraph(payload);
                        break;
                    case MessageTopics.TrafficUpdates:
                        ProcessTrafficUpdateAsync(payload, stoppingToken).GetAwaiter().GetResult();
                        break;
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            consumer.Close();
        }
    }

    private void EnsureTopicsExist(IReadOnlyList<string> topicNames)
    {
        using var adminClient = new AdminClientBuilder(new AdminClientConfig
        {
            BootstrapServers = _options.BootstrapServers
        }).Build();

        try
        {
            adminClient.CreateTopicsAsync(topicNames
                .Select(topicName => new TopicSpecification
                {
                    Name = topicName,
                    NumPartitions = 1,
                    ReplicationFactor = 1
                }))
                .GetAwaiter()
                .GetResult();
        }
        catch (CreateTopicsException exception) when (exception.Results.All(result => result.Error.Code == ErrorCode.TopicAlreadyExists))
        {
        }
    }

    private void ResetForGraph(string payload)
    {
        if (!KafkaEnvelopeParser.TryDeserialize<GraphLoadedMessage>(payload, out var envelope) || envelope is null)
        {
            return;
        }

        _activeGraphName = envelope.Payload.GraphName;
        _clusterer = new AdaptivePhaseSpaceClusterer();
    }

    private async Task ProcessTrafficUpdateAsync(string payload, CancellationToken cancellationToken)
    {
        if (!KafkaEnvelopeParser.TryDeserialize<TrafficObservationBatchMessage>(payload, out var envelope) || envelope is null)
        {
            return;
        }

        if (_activeGraphName is null)
        {
            _activeGraphName = envelope.Payload.GraphName;
        }

        if (!string.Equals(envelope.Payload.GraphName, _activeGraphName, StringComparison.OrdinalIgnoreCase)
            || envelope.Payload.Observations.Count == 0)
        {
            return;
        }

        _clusterer.UpdateBatch(envelope.Payload.Observations.Select(observation => observation.Features).ToArray());
        var rules = _clusterer.ExportRules();
        if (rules.Count == 0)
        {
            return;
        }

        await _messageBus.PublishAsync(
            MessageTopics.FuzzyRules,
            new FuzzyRulesUpdatedMessage(
                envelope.Payload.GraphName,
                envelope.Payload.TickCount,
                envelope.Payload.ElapsedSimulationSeconds,
                _clusterer.FeatureWeights.ToArray(),
                rules,
                DateTimeOffset.UtcNow),
            cancellationToken);
    }
}
