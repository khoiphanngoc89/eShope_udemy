using System.Text;
using BuildingBlock.Core.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace BuildingBlock.Core.Tests;

public class GlobalExceptionHandlerTests
{
    [Fact]
    public async Task UnexpectedError_IsLoggedWithTheException()
    {
        var logger = Substitute.For<ILogger<GlobalExceptionHandler>>();
        var context = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider()
        };
        var exception = new InvalidOperationException("boom");

        var handled = await new GlobalExceptionHandler(logger).TryHandleAsync(context, exception, CancellationToken.None);

        Assert.True(handled);
        var call = Assert.Single(logger.ReceivedCalls(), c => c.GetMethodInfo().Name == nameof(ILogger.Log));
        Assert.Equal(LogLevel.Error, call.GetArguments()[0]);
        Assert.Same(exception, call.GetArguments()[3]);
    }

    [Fact]
    public async Task SearchUnavailable_HidesTheReasonAndLogsIt()
    {
        var logger = Substitute.For<ILogger<GlobalExceptionHandler>>();
        var context = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider()
        };
        context.Response.Body = new MemoryStream();
        var exception = new SearchIndexUnavailableException("no such index [catalog-products] on node es-internal-1");

        await new GlobalExceptionHandler(logger).TryHandleAsync(context, exception, CancellationToken.None);

        var body = Encoding.UTF8.GetString(((MemoryStream)context.Response.Body).ToArray());
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
        Assert.Equal("{\"message\":\"Search index is unavailable\"}", body);
        var call = Assert.Single(logger.ReceivedCalls(), c => c.GetMethodInfo().Name == nameof(ILogger.Log));
        Assert.Same(exception, call.GetArguments()[3]);
    }
}
