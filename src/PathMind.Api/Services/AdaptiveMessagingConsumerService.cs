using Confluent.Kafka;
using Confluent.Kafka.Admin;
using PathMind.Core.Interfaces;
using PathMind.Core.Models;
using PathMind.Core.Models.Messaging;
using PathMind.Messaging;

namespace PathMind.Api.Services;

public sealed class AdaptiveMessagingConsumerService : BackgroundService
{
    private readonly KafkaOptions _options;
    private readonly IAdaptiveEdgeWeightService _adaptiveEdgeWeightService;
    private readonly INodeTgnnPredictionService _nodeTgnnPredictionService;
    private readonly IGraphCatalog _graphCatalog;
    private readonly ILogger<AdaptiveMessagingConsumerService> _logger;

    public AdaptiveMessagingConsumerService(
        KafkaOptions options,
        IAdaptiveEdgeWeightService adaptiveEdgeWeightService,
        INodeTgnnPredictionService nodeTgnnPredictionService,
        IGraphCatalog graphCatalog,
        ILogger<AdaptiveMessagingConsumerService> logger)
    {
        _options = options;
        _adaptiveEdgeWeightService = adaptiveEdgeWeightService;
        _nodeTgnnPredictionService = nodeTgnnPredictionService;
        _graphCatalog = graphCatalog;
        _logger = logger;
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Kafka adaptive consumer is disabled.");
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
            GroupId = "pathmind-routing-adaptive-consumer",
            AutoOffsetReset = AutoOffsetReset.Latest,
            AllowAutoCreateTopics = true
        }).Build();

        consumer.Subscribe([
            MessageTopics.GraphLoaded,
            MessageTopics.TrafficUpdates,
            MessageTopics.FuzzyRules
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
                        ApplyGraphLoaded(payload);
                        break;
                    case MessageTopics.TrafficUpdates:
                        ApplyTrafficUpdates(payload);
                        break;
                    case MessageTopics.FuzzyRules:
                        ApplyFuzzyRules(payload);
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

    private void ApplyGraphLoaded(string payload)
    {
        if (!KafkaEnvelopeParser.TryDeserialize<GraphLoadedMessage>(payload, out var envelope) || envelope is null)
        {
            return;
        }

        try
        {
            _graphCatalog.LoadGraph(envelope.Payload.GraphName);
            _adaptiveEdgeWeightService.Reset();
            _nodeTgnnPredictionService.Reset();
        }
        catch (KeyNotFoundException exception)
        {
            _logger.LogWarning(exception, "Ignoring unknown graph '{GraphName}' from Kafka.", envelope.Payload.GraphName);
        }
    }

    private void ApplyTrafficUpdates(string payload)
    {
        if (!KafkaEnvelopeParser.TryDeserialize<TrafficObservationBatchMessage>(payload, out var envelope) || envelope is null)
        {
            return;
        }

        if (!MatchesActiveGraph(envelope.Payload.GraphName))
        {
            return;
        }

        _adaptiveEdgeWeightService.ApplyObservations(envelope.Payload.Observations);
        _nodeTgnnPredictionService.ApplyTrafficBatch(envelope.Payload);
    }

    private void ApplyFuzzyRules(string payload)
    {
        if (!KafkaEnvelopeParser.TryDeserialize<FuzzyRulesUpdatedMessage>(payload, out var envelope) || envelope is null)
        {
            return;
        }

        if (!MatchesActiveGraph(envelope.Payload.GraphName) || envelope.Payload.Rules.Count == 0)
        {
            return;
        }

        _adaptiveEdgeWeightService.ReplaceRules(new FuzzyRuleSet(
            envelope.Payload.GeneratedAtUtc,
            envelope.Payload.Rules
                .Select(rule => new FuzzyRule(rule.Center, rule.Sigma, rule.Alpha, rule.Weight))
                .ToArray(),
            envelope.Payload.FeatureWeights.ToArray()));
    }

    private bool MatchesActiveGraph(string graphName)
    {
        _graphCatalog.RefreshActiveGraph();
        return string.Equals(graphName, _graphCatalog.ActiveGraphName, StringComparison.OrdinalIgnoreCase);
    }
}
