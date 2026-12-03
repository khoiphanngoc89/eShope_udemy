using BuildingBlock.Tests.Support;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace BuildingBlock.Tests;

public class UnitOfWorkTests
{
    [Fact]
    public void RepositoryProperty_ReturnsTheScopesInstanceEveryTime()
    {
        using var provider = TestDataAccess.CreateServices().BuildServiceProvider();
        using var scope = provider.CreateScope();
        var unitOfWork = Resolve(scope);

        var first = unitOfWork.Widgets;

        Assert.Same(scope.ServiceProvider.GetRequiredService<IWidgetRepository>(), first);
        Assert.Same(first, unitOfWork.Widgets);
    }

    [Fact]
    public void SeparateScopes_ShareNeitherUnitOfWorkRepositoriesNorSession()
    {
        using var provider = TestDataAccess.CreateServices().BuildServiceProvider();
        using var firstScope = provider.CreateScope();
        using var secondScope = provider.CreateScope();

        Assert.NotSame(Resolve(firstScope), Resolve(secondScope));
        Assert.NotSame(Resolve(firstScope).Widgets, Resolve(secondScope).Widgets);
        Assert.NotSame(Session(firstScope), Session(secondScope));
    }

    [Fact]
    public void RepositoryProperty_WhenNotRegistered_NamesTheMissingContract()
    {
        var services = TestDataAccess.CreateServices();
        services.RemoveAll<IGadgetRepository>();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var unitOfWork = Resolve(scope);

        var exception = Assert.Throws<InvalidOperationException>(() => unitOfWork.Gadgets);

        Assert.Contains(nameof(IGadgetRepository), exception.Message);
    }

    [Fact]
    public async Task SaveChangesAsync_CommitsChangesFromEveryRepositoryOnce()
    {
        using var provider = TestDataAccess.CreateServices().BuildServiceProvider();
        using var scope = provider.CreateScope();
        var unitOfWork = Resolve(scope);
        var session = Session(scope);
        var widget = new Widget { Id = Guid.NewGuid() };
        var gadget = new Gadget { Id = Guid.NewGuid() };

        unitOfWork.Widgets.Create(widget);
        unitOfWork.Gadgets.Create(gadget);
        await unitOfWork.SaveChangesAsync();

        session.Received(1).Store(Arg.Is<Widget[]>(items => items.Single() == widget));
        session.Received(1).Store(Arg.Is<Gadget[]>(items => items.Single() == gadget));
        await session.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SaveChangesAsync_WhenNothingIsPending_Completes()
    {
        using var provider = TestDataAccess.CreateServices().BuildServiceProvider();
        using var scope = provider.CreateScope();

        await Resolve(scope).SaveChangesAsync();
    }

    [Fact]
    public async Task SaveChangesAsync_WhenCancelled_ReportsCancellation()
    {
        using var provider = TestDataAccess.CreateServices().BuildServiceProvider();
        using var scope = provider.CreateScope();
        var unitOfWork = Resolve(scope);
        var cancelled = new CancellationToken(canceled: true);
        Session(scope).SaveChangesAsync(cancelled).Returns(Task.FromCanceled(cancelled));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => unitOfWork.SaveChangesAsync(cancelled));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Members_AfterDisposal_ThrowObjectDisposed(bool disposeAsync)
    {
        using var provider = TestDataAccess.CreateServices().BuildServiceProvider();
        using var scope = provider.CreateScope();
        var unitOfWork = Resolve(scope);
        if (disposeAsync)
        {
            await unitOfWork.DisposeAsync();
        }
        else
        {
            unitOfWork.Dispose();
        }

        Assert.Throws<ObjectDisposedException>(() => unitOfWork.Widgets);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => unitOfWork.SaveChangesAsync());
    }

    [Fact]
    public async Task Dispose_WhenRepeated_DoesNotThrow()
    {
        using var provider = TestDataAccess.CreateServices().BuildServiceProvider();
        using var scope = provider.CreateScope();
        var unitOfWork = Resolve(scope);

        unitOfWork.Dispose();
        unitOfWork.Dispose();
        await unitOfWork.DisposeAsync();
    }

    [Fact]
    public async Task Dispose_WithPendingChanges_NeitherSavesNorDisposesTheSession()
    {
        using var provider = TestDataAccess.CreateServices().BuildServiceProvider();
        using var scope = provider.CreateScope();
        var unitOfWork = Resolve(scope);
        var session = Session(scope);
        unitOfWork.Widgets.Create(new Widget());

        unitOfWork.Dispose();
        await unitOfWork.DisposeAsync();

        await session.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        session.DidNotReceive().Dispose();
        await session.DidNotReceive().DisposeAsync();
    }

    [Fact]
    public void Dispose_LeavesProvidedRepositoriesUsable()
    {
        using var provider = TestDataAccess.CreateServices().BuildServiceProvider();
        using var scope = provider.CreateScope();
        var unitOfWork = Resolve(scope);
        var widgets = unitOfWork.Widgets;
        var widget = new Widget();

        unitOfWork.Dispose();
        widgets.Create(widget);

        Session(scope).Received(1).Store(Arg.Is<Widget[]>(items => items.Single() == widget));
    }

    [Fact]
    public void Dispose_WhenNoRepositoryWasUsed_CreatesNone()
    {
        var created = 0;
        var services = TestDataAccess.CreateServices();
        services.AddScoped<IWidgetRepository>(scoped =>
        {
            created++;
            return new WidgetRepository(scoped.GetRequiredService<IDocumentSession>());
        });
        using var provider = services.BuildServiceProvider();

        using (var scope = provider.CreateScope())
        {
            Resolve(scope).Dispose();
        }

        Assert.Equal(0, created);
    }

    [Fact]
    public async Task EndingTheScope_ReleasesTheSessionOnceWithoutError()
    {
        await using var provider = TestDataAccess.CreateServices().BuildServiceProvider();
        IDocumentSession session;
        ITestUnitOfWork unitOfWork;
        IWidgetRepository widgets;

        await using (var scope = provider.CreateAsyncScope())
        {
            session = Session(scope);
            unitOfWork = Resolve(scope);
            widgets = unitOfWork.Widgets;
            widgets.Create(new Widget());
            await unitOfWork.SaveChangesAsync();
        }

        Assert.Throws<ObjectDisposedException>(() => unitOfWork.Widgets);
        Assert.Throws<ObjectDisposedException>(() => widgets.FindAll());
        await session.Received(1).DisposeAsync();
        session.DidNotReceive().Dispose();
    }

    private static ITestUnitOfWork Resolve(IServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<ITestUnitOfWork>();

    private static IDocumentSession Session(IServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<IDocumentSession>();
}
