using BuildingBlock.Tests.Support;
using Marten;
using NSubstitute;

namespace BuildingBlock.Tests;

public class RepositoryDisposalTests
{
    private static readonly Dictionary<string, Func<WidgetRepository, Task>> Operations = new()
    {
        ["GetByIdAsync"] = repository => repository.GetByIdAsync(Guid.NewGuid()),
        ["FindAll"] = repository => Task.FromResult(repository.FindAll()),
        ["FindByCondition"] = repository => Task.FromResult(repository.FindByCondition(widget => widget.IsActive)),
        ["Create"] = repository => Run(() => repository.Create(new Widget())),
        ["Update"] = repository => Run(() => repository.Update(new Widget())),
        ["Delete"] = repository => Run(() => repository.Delete(new Widget()))
    };

    public static TheoryData<string, bool> DisposedOperations()
    {
        var data = new TheoryData<string, bool>();
        foreach (var operation in new[] { "GetByIdAsync", "FindAll", "FindByCondition", "Create", "Update", "Delete" })
        {
            data.Add(operation, false);
            data.Add(operation, true);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(DisposedOperations))]
    public async Task Operation_AfterDisposal_ThrowsObjectDisposed(string operation, bool disposeAsync)
    {
        var repository = new WidgetRepository(Substitute.For<IDocumentSession>());
        if (disposeAsync)
        {
            await repository.DisposeAsync();
        }
        else
        {
            repository.Dispose();
        }

        await Assert.ThrowsAsync<ObjectDisposedException>(() => Operations[operation](repository));
    }

    [Fact]
    public void Writes_AfterDisposal_LeaveTheEntityUnchanged()
    {
        var repository = new WidgetRepository(Substitute.For<IDocumentSession>());
        var createdAt = new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var widget = new Widget { CreatedAt = createdAt, LastModified = createdAt };
        repository.Dispose();

        Assert.Throws<ObjectDisposedException>(() => repository.Create(widget));
        Assert.Throws<ObjectDisposedException>(() => repository.Update(widget));
        Assert.Throws<ObjectDisposedException>(() => repository.Delete(widget));

        Assert.Equal(createdAt, widget.CreatedAt);
        Assert.Equal(createdAt, widget.LastModified);
        Assert.False(widget.IsDeleted);
    }

    [Fact]
    public async Task Dispose_WhenRepeated_DoesNotThrow()
    {
        var repository = new WidgetRepository(Substitute.For<IDocumentSession>());

        repository.Dispose();
        repository.Dispose();
        await repository.DisposeAsync();
        await repository.DisposeAsync();
    }

    [Fact]
    public async Task Dispose_LeavesTheSharedSessionUsable()
    {
        var session = Substitute.For<IDocumentSession>();
        var first = new WidgetRepository(session);
        var second = new WidgetRepository(session);
        var widget = new Widget();

        first.Dispose();
        await first.DisposeAsync();
        second.Create(widget);

        session.DidNotReceive().Dispose();
        await session.DidNotReceive().DisposeAsync();
        session.Received(1).Store(Arg.Is<Widget[]>(items => items.Single() == widget));
    }

    private static Task Run(Action action)
    {
        action();
        return Task.CompletedTask;
    }
}
