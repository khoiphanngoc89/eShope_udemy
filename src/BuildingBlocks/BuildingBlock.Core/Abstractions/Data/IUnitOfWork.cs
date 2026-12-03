namespace BuildingBlock.Core.Abstractions.Data;

public interface IUnitOfWork : IDisposable, IAsyncDisposable
{
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
