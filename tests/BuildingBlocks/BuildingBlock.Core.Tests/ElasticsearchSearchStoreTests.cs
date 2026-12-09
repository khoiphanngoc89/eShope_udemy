using System.Text.Json;
using BuildingBlock.Core.Exceptions;
using BuildingBlock.Core.Search;

namespace BuildingBlock.Core.Tests;

public class ElasticsearchSearchStoreTests
{
    private const string EmptyPage =
        """{"took":1,"timed_out":false,"_shards":{"total":1,"successful":1,"skipped":0,"failed":0},"hits":{"total":{"value":0,"relation":"eq"},"hits":[]}}""";

    [Theory]
    [InlineData("Name", OrderDirection.Asc, "name.keyword", "asc")]
    [InlineData("CostPrice", OrderDirection.Desc, "costPrice", "desc")]
    [InlineData("CreatedAt", OrderDirection.Desc, "createdAt", "desc")]
    public async Task Search_SendsRequestedSortWithIdTieBreaker(
        string orderBy, OrderDirection direction, string expectedField, string expectedOrder)
    {
        await using var stub = await ElasticsearchStub.StartAsync(200, EmptyPage);

        await CreateStore(stub).SearchAsync(new SearchQuery { OrderBy = orderBy, OrderDirection = direction });

        using var request = JsonDocument.Parse(stub.LastRequestBody);
        Assert.True(request.RootElement.TryGetProperty("sort", out var sort), $"No sort in {stub.LastRequestBody}");
        var clauses = sort.EnumerateArray().Select(clause => clause.EnumerateObject().Single()).ToList();
        Assert.Equal([expectedField, "id.keyword"], clauses.Select(clause => clause.Name));
        Assert.Equal(expectedOrder, clauses[0].Value.GetProperty("order").GetString());
        Assert.Equal("asc", clauses[1].Value.GetProperty("order").GetString());
    }

    [Fact]
    public async Task Delete_WhenElasticsearchRejectsTheRequest_ThrowsSearchIndexUnavailable()
    {
        await using var stub = await ElasticsearchStub.StartAsync(403,
            """{"error":{"type":"cluster_block_exception","reason":"index is read-only"},"status":403}""");

        var exception = await Assert.ThrowsAsync<SearchIndexUnavailableException>(
            () => CreateStore(stub).DeleteAsync(Guid.NewGuid()));

        Assert.Equal("index is read-only", exception.Message);
    }

    [Theory]
    [InlineData("""{"_index":"items","_id":"1","_version":1,"result":"not_found","_shards":{"total":1,"successful":1,"failed":0},"_seq_no":1,"_primary_term":1}""")]
    [InlineData("""{"error":{"type":"index_not_found_exception","reason":"no such index [items]"},"status":404}""")]
    public async Task Delete_WhenThereIsNothingToDelete_Succeeds(string responseBody)
    {
        await using var stub = await ElasticsearchStub.StartAsync(404, responseBody);

        await CreateStore(stub).DeleteAsync(Guid.NewGuid());
    }

    [Fact]
    public async Task Upsert_VersionsTheDocumentByLastModified()
    {
        await using var stub = await ElasticsearchStub.StartAsync(200,
            """{"_index":"items","_id":"1","_version":1,"result":"created","_shards":{"total":1,"successful":1,"failed":0},"_seq_no":1,"_primary_term":1}""");
        var document = new SampleDocument { Id = Guid.NewGuid(), LastModified = DateTimeOffset.UtcNow };

        await CreateStore(stub).UpsertAsync(document);

        Assert.Contains($"version={document.LastModified.UtcTicks}", stub.LastRequestQuery);
        Assert.Contains("version_type=external_gte", stub.LastRequestQuery);
    }

    [Fact]
    public async Task Upsert_WhenTheIndexHoldsANewerVersion_KeepsItWithoutFailing()
    {
        await using var stub = await ElasticsearchStub.StartAsync(409,
            """{"error":{"type":"version_conflict_engine_exception","reason":"current version is higher"},"status":409}""");

        await CreateStore(stub).UpsertAsync(new SampleDocument { Id = Guid.NewGuid() });
    }

    private static ElasticsearchSearchStore<SampleDocument> CreateStore(ElasticsearchStub stub) =>
        new(new ElasticsearchOptions { Uri = stub.Uri }, "items");

    private sealed class SampleDocument : BaseEntity
    {
        public string Name { get; set; } = string.Empty;
    }
}
