using System.Collections.Concurrent;
using System.Text.Json;
using BuildingBlock.Core.Exceptions;
using BuildingBlock.Core.Search;
using Confluent.Kafka;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace BuildingBlock.Core.Tests;

public class SearchIndexerHostedServiceTests
{
    [Fact]
    public async Task Consume_WhenStoreFailsOnce_RetriesSameMessageBeforeStoringOffsets()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        var run = await RunAsync(failuresBeforeSuccess: 1, Upsert(first), Upsert(second));

        Assert.Equal([first, second], run.Indexed);
        Assert.Equal([0L, 1L], run.StoredOffsets);
        Assert.False(run.Config.EnableAutoOffsetStore);
    }

    [Fact]
    public async Task Consume_WhenMessageIsNotJson_SkipsItAndContinues()
    {
        var next = Guid.NewGuid();

        var run = await RunAsync(failuresBeforeSuccess: 0, "not json", Upsert(next));

        Assert.Equal([next], run.Indexed);
        Assert.Equal([0L, 1L], run.StoredOffsets);
    }

    [Fact]
    public async Task Consume_ReportsMessageAgeInSecondsAsSyncLag()
    {
        var run = await RunAsync(failuresBeforeSuccess: 1, Upsert(Guid.NewGuid()));

        // Read while the store is still failing, so a stalled sync shows its lag.
        Assert.InRange(run.LagAtFirstAttempt, 120, 180);
    }

    private static string Upsert(Guid id) =>
        JsonSerializer.Serialize(new { op = "c", after = new { id, isActive = true, isDeleted = false } });

    private static async Task<Run> RunAsync(int failuresBeforeSuccess, params string[] messages)
    {
        var store = Substitute.For<ISearchStore<SampleDocument>>();
        var indexed = new ConcurrentQueue<Guid>();
        var failures = failuresBeforeSuccess;
        var metrics = new SearchMetrics("tests.search", "tests");
        long? lagAtFirstAttempt = null;
        var produced = new Timestamp(DateTime.UtcNow.AddSeconds(-120));
        store.UpsertAsync(Arg.Any<SampleDocument>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            lagAtFirstAttempt ??= metrics.SyncLagSeconds;
            if (failures-- > 0)
            {
                throw new SearchIndexUnavailableException();
            }

            indexed.Enqueue(call.Arg<SampleDocument>().Id);
            return Task.CompletedTask;
        });

        // A one-partition log: Consume reads at the current position and Seek moves it.
        var position = 0;
        var storedOffsets = new ConcurrentQueue<long>();
        var drained = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var consumer = Substitute.For<IConsumer<string, string>>();
        consumer.Consume(Arg.Any<CancellationToken>()).Returns(call =>
        {
            var token = call.Arg<CancellationToken>();
            if (position >= messages.Length)
            {
                drained.TrySetResult();
                token.WaitHandle.WaitOne();
                throw new OperationCanceledException(token);
            }

            var offset = position++;
            return new ConsumeResult<string, string>
            {
                Topic = "items",
                Partition = 0,
                Offset = offset,
                Message = new Message<string, string> { Value = messages[offset], Timestamp = produced }
            };
        });
        consumer.When(c => c.Seek(Arg.Any<TopicPartitionOffset>()))
            .Do(call => position = (int)call.Arg<TopicPartitionOffset>().Offset.Value);
        consumer.When(c => c.StoreOffset(Arg.Any<ConsumeResult<string, string>>()))
            .Do(call => storedOffsets.Enqueue(call.Arg<ConsumeResult<string, string>>().Offset.Value));

        var services = new ServiceCollection()
            .AddSingleton(store)
            .AddSingleton<ILogger<SearchIndexer<SampleDocument>>>(NullLogger<SearchIndexer<SampleDocument>>.Instance)
            .AddScoped<SearchIndexer<SampleDocument>>()
            .BuildServiceProvider();
        ConsumerConfig? config = null;
        using var hosted = new SearchIndexerHostedService<SampleDocument>(
            services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new KafkaOptions { BootstrapServers = "unused", GroupId = "tests", Topic = "items" }),
            NullLogger<SearchIndexerHostedService<SampleDocument>>.Instance,
            metrics,
            actual =>
            {
                config = actual;
                return consumer;
            });

        await hosted.StartAsync(CancellationToken.None);
        await drained.Task.WaitAsync(TimeSpan.FromSeconds(15));
        await hosted.StopAsync(CancellationToken.None);

        return new Run([.. indexed], [.. storedOffsets], config!, lagAtFirstAttempt ?? -1);
    }

    private sealed record Run(Guid[] Indexed, long[] StoredOffsets, ConsumerConfig Config, long LagAtFirstAttempt);

    public class SampleDocument : BaseEntity;
}
