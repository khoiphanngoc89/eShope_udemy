using System.Text;
using MediatR;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace eShop.Catalog.Api.Tests;

public class ErrorResponseTests
{
    private const string Secret = "Host=db.internal;Password=hunter2";

    [Theory]
    [InlineData("GET", "/products/7f1c1a52-0d1e-4a55-9a3b-0a6f4a1d2c11")]
    [InlineData("GET", "/products")]
    [InlineData("POST", "/products")]
    public async Task UnexpectedError_ReturnsGenericServerError(string method, string url)
    {
        await using var factory = new CatalogApiFactory();
        using var client = factory
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ISender>();
                services.AddSingleton<ISender>(new ThrowingSender(new InvalidOperationException(Secret)));
            }))
            .CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", CatalogApiFactory.CreateToken("Administrator"));
        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method == "POST")
        {
            request.Content = JsonContent.Create(new { name = "Helmet" });
        }

        var response = await client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.DoesNotContain("hunter2", body);
        Assert.Contains("An unexpected error occurred.", body);
    }

    [Fact]
    public async Task MalformedJson_ReturnsBadRequest()
    {
        await using var factory = new CatalogApiFactory();
        using var client = factory.CreateClient();
        using var content = new StringContent("{not json", Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/products", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private sealed class ThrowingSender(Exception exception) : ISender
    {
        public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            Task.FromException<TResponse>(exception);

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default)
            where TRequest : IRequest => Task.FromException(exception);

        public Task<object?> Send(object request, CancellationToken cancellationToken = default) =>
            Task.FromException<object?>(exception);

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw exception;

        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) =>
            throw exception;
    }
}
