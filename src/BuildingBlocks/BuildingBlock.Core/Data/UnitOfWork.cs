using BuildingBlock.Core.Abstractions.Data;
using Marten;
using Microsoft.Extensions.DependencyInjection;

namespace BuildingBlock.Core.Data;

public abstract class UnitOfWork(IDocumentSession session, IServiceProvider serviceProvider)
    : DocumentSessionBase(session), IUnitOfWork
{
    private IServiceProvider? _serviceProvider = serviceProvider;

    protected TRepository GetRepository<TRepository>() where TRepository : class
    {
        ObjectDisposedException.ThrowIf(_serviceProvider is null, this);
        return _serviceProvider.GetRequiredService<TRepository>();
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        Session.SaveChangesAsync(cancellationToken);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _serviceProvider = null;
        }

        base.Dispose(disposing);
    }
}
