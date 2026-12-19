using BuildingBlock.Core.Exceptions;
using BuildingBlock.Core.Models;
using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.QueryDsl;

namespace BuildingBlock.Core.Search;

public sealed class ElasticsearchSearchStore<T> : ISearchStore<T> where T : BaseEntity
{
    private const string UnavailableMessage = "Search index is unavailable";

    private readonly ElasticsearchClient _client;
    private readonly string _indexName;

    public ElasticsearchSearchStore(ElasticsearchOptions options, string indexName)
    {
        _client = new ElasticsearchClient(new ElasticsearchClientSettings(new Uri(options.Uri)));
        _indexName = indexName;
    }

    public async Task<PaginatedResult<T>> SearchAsync(SearchQuery query, CancellationToken cancellationToken = default)
    {
        try
        {
            var filters = new List<Elastic.Clients.Elasticsearch.QueryDsl.Query>
            {
                Term("isActive", true),
                Term("isDeleted", false)
            };
            if (!string.IsNullOrWhiteSpace(query.ContainsField) && !string.IsNullOrWhiteSpace(query.ContainsValue))
            {
                filters.Add(ContainsQuery(query.ContainsField, query.ContainsValue));
            }

            foreach (var (field, value) in query.ExactMatches)
            {
                AddExact(filters, Camel(field), value);
            }

            if (!string.IsNullOrWhiteSpace(query.CollectionContainsField) &&
                !string.IsNullOrWhiteSpace(query.CollectionContainsValue))
            {
                filters.Add(Term(Camel(query.CollectionContainsField), query.CollectionContainsValue.Trim().ToLowerInvariant()));
            }

            var response = await _client.SearchAsync<T>(new SearchRequest(_indexName)
            {
                From = (query.PageNumber - 1) * query.PageSize,
                Size = query.PageSize,
                Query = new BoolQuery { Filter = filters },
                Sort =
                [
                    Sort(query.OrderBy, query.OrderDirection),
                    Sort(nameof(BaseEntity.Id), OrderDirection.Asc)
                ]
            }, cancellationToken);

            if (!response.IsValidResponse)
            {
                var type = response.ElasticsearchServerError?.Error.Type;
                var reason = response.ElasticsearchServerError?.Error.Reason;
                if (IsMissingIndex(type, reason))
                {
                    return new PaginatedResult<T>(
                        query.PageNumber,
                        query.PageSize,
                        0,
                        [],
                        query.OrderBy,
                        query.OrderDirection);
                }

                throw new SearchIndexUnavailableException(reason ?? UnavailableMessage);
            }

            return new PaginatedResult<T>(
                query.PageNumber,
                query.PageSize,
                (int)response.Total,
                response.Documents.ToList(),
                query.OrderBy,
                query.OrderDirection);
        }
        catch (SearchIndexUnavailableException)
        {
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (IsTransportFailure(ex))
        {
            throw new SearchIndexUnavailableException(UnavailableMessage, ex);
        }
    }

    public async Task<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _client.GetAsync<T>(id, g => g.Index(_indexName), cancellationToken);
            if (!response.IsValidResponse)
            {
                var type = response.ElasticsearchServerError?.Error.Type;
                var reason = response.ElasticsearchServerError?.Error.Reason;
                if (IsMissingIndex(type, reason) || response.ApiCallDetails.HttpStatusCode == 404)
                {
                    return null;
                }

                throw new SearchIndexUnavailableException(reason ?? UnavailableMessage);
            }

            var document = response.Source;
            return document is { IsActive: true, IsDeleted: false } ? document : null;
        }
        catch (SearchIndexUnavailableException)
        {
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (IsTransportFailure(ex))
        {
            throw new SearchIndexUnavailableException(UnavailableMessage, ex);
        }
    }

    public async Task UpsertAsync(T document, CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new IndexRequest<T>(document, _indexName, document.Id)
            {
                Version = document.LastModified.UtcTicks,
                VersionType = VersionType.ExternalGte
            };
            var response = await _client.IndexAsync(request, cancellationToken);
            if (!response.IsValidResponse && response.ApiCallDetails.HttpStatusCode != 409)
            {
                throw new SearchIndexUnavailableException(response.ElasticsearchServerError?.Error.Reason ?? UnavailableMessage);
            }
        }
        catch (SearchIndexUnavailableException)
        {
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (IsTransportFailure(ex))
        {
            throw new SearchIndexUnavailableException(UnavailableMessage, ex);
        }
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _client.DeleteAsync(new DeleteRequest(_indexName, id), cancellationToken);
            if (!response.IsValidResponse && response.ApiCallDetails.HttpStatusCode != 404)
            {
                throw new SearchIndexUnavailableException(response.ElasticsearchServerError?.Error.Reason ?? UnavailableMessage);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (IsTransportFailure(ex))
        {
            throw new SearchIndexUnavailableException(UnavailableMessage, ex);
        }
    }

    private static bool IsTransportFailure(Exception ex) =>
        ex is Elastic.Transport.TransportException or HttpRequestException or TimeoutException or OperationCanceledException;

    internal static WildcardQuery ContainsQuery(string field, string value) => new()
    {
        Field = $"{Camel(field)}.keyword",
        Value = $"*{value.Trim()}*",
        CaseInsensitive = true
    };

    internal static bool IsMissingIndex(string? type, string? reason) =>
        string.Equals(type, "index_not_found_exception", StringComparison.OrdinalIgnoreCase)
        || (!string.IsNullOrWhiteSpace(reason)
            && reason.Contains("no such index", StringComparison.OrdinalIgnoreCase));

    private static void AddExact(List<Elastic.Clients.Elasticsearch.QueryDsl.Query> filters, string field, object? value)
    {
        if (value is null)
        {
            return;
        }

        filters.Add(value is decimal exact ? Term(field, (double)exact) : Term(field, value));
    }

    private static SortOptions Sort(string property, OrderDirection direction)
    {
        var type = typeof(T).GetProperty(property)?.PropertyType;
        var field = type == typeof(string) || type == typeof(Guid) ? $"{Camel(property)}.keyword" : Camel(property);
        var order = direction == OrderDirection.Asc ? SortOrder.Asc : SortOrder.Desc;
        return new SortOptions { Field = new FieldSort { Field = field, Order = order } };
    }

    private static TermQuery Term(string field, object value) => new()
    {
        Field = field,
        Value = FieldValue.FromValue(value)
    };

    private static string Camel(string name) =>
        string.IsNullOrEmpty(name) ? name : char.ToLowerInvariant(name[0]) + name[1..];
}
