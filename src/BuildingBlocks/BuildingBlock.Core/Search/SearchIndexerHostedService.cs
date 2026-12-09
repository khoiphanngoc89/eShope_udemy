using System.Text.Json;
using BuildingBlock.Core.Models;
using Confluent.Kafka;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BuildingBlock.Core.Search;

public sealed class SearchIndexerHostedService<T>(
    IServiceScopeFactory scopeFactory,
    IOptions<KafkaOptions> options,
    ILogger<SearchIndexerHostedService<T>> logger,
    SearchMetrics metrics,
    Func<ConsumerConfig, IConsumer<string, string>>? consumerFactory = null) : BackgroundService where T : BaseEntity
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var kafka = options.Value;
        if (string.IsNullOrWhiteSpace(kafka.BootstrapServers))
        {
            return;
        }

        var config = new ConsumerConfig
        {
            BootstrapServers = kafka.BootstrapServers,
            GroupId = kafka.GroupId,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = true,
            // Offsets are stored by hand, so only applied messages are committed.
            EnableAutoOffsetStore = false
        };

        using var consumer = consumerFactory?.Invoke(config)
            ?? new ConsumerBuilder<string, string>(config).Build();
        consumer.Subscribe(kafka.Topic);
        logger.LogInformation("Search indexer subscribed to {Topic}", kafka.Topic);

        while (!stoppingToken.IsCancellationRequested)
        {
            ConsumeResult<string, string>? result = null;
            try
            {
                result = consumer.Consume(stoppingToken);
                if (result?.Message?.Value is null)
                {
                    continue;
                }

                // Set before applying, so retries of a failing message keep raising it.
                RecordLag(result.Message.Timestamp);

                await using var scope = scopeFactory.CreateAsyncScope();
                var indexer = scope.ServiceProvider.GetRequiredService<SearchIndexer<T>>();
                try
                {
                    await indexer.ApplyAsync(result.Message.Value, result.Topic, stoppingToken);
                }
                catch (JsonException)
                {
                    // Already logged by the indexer. Retrying can never succeed, so move past it.
                    logger.LogWarning("Skipping malformed message at {Offset}", result.TopicPartitionOffset);
                }

                consumer.StoreOffset(result);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Search sync consumer failed\n{StackTrace}", ex.ToString());
                Rewind(consumer, result);
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
        }
    }

    private void RecordLag(Timestamp produced)
    {
        if (produced.Type != TimestampType.NotAvailable)
        {
            metrics.SyncLagSeconds = Math.Max(0, (long)(DateTime.UtcNow - produced.UtcDateTime).TotalSeconds);
        }
    }

    private void Rewind(IConsumer<string, string> consumer, ConsumeResult<string, string>? failed)
    {
        if (failed is null)
        {
            return;
        }

        try
        {
            consumer.Seek(failed.TopicPartitionOffset);
        }
        catch (KafkaException ex)
        {
            // The partition was revoked. Its offset was not stored, so the next owner re-reads it.
            logger.LogWarning(ex, "Could not rewind to {Offset}", failed.TopicPartitionOffset);
        }
    }
}
