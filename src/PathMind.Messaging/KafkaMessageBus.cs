using System.Text.Json;
using Confluent.Kafka;
using PathMind.Core.Interfaces;

namespace PathMind.Messaging;

public sealed class KafkaMessageBus : IMessageBus, IDisposable
{
    private readonly KafkaOptions _options;
    private readonly Lazy<IProducer<Null, string>> _producer;

    public KafkaMessageBus(KafkaOptions options)
    {
        _options = options;
        _producer = new Lazy<IProducer<Null, string>>(CreateProducer, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public async ValueTask PublishAsync<TMessage>(string topic, TMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_options.Enabled)
        {
            return;
        }

        var producer = _producer.Value;
        var payload = JsonSerializer.Serialize(new
        {
            topic,
            messageType = typeof(TMessage).Name,
            publishedAtUtc = DateTimeOffset.UtcNow,
            payload = message
        });

        await producer.ProduceAsync(
            topic,
            new Message<Null, string> { Value = payload },
            cancellationToken);
    }

    public void Dispose()
    {
        if (!_producer.IsValueCreated)
        {
            return;
        }

        _producer.Value.Flush(TimeSpan.FromSeconds(5));
        _producer.Value.Dispose();
    }

    private IProducer<Null, string> CreateProducer()
    {
        if (string.IsNullOrWhiteSpace(_options.BootstrapServers))
        {
            throw new InvalidOperationException("Kafka bootstrap servers must be configured when Kafka publishing is enabled.");
        }

        return new ProducerBuilder<Null, string>(new ProducerConfig
        {
            BootstrapServers = _options.BootstrapServers,
            ClientId = _options.ClientId,
            Acks = Acks.All
        }).Build();
    }
}
