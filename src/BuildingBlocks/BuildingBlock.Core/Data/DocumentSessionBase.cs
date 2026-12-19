using Marten;

namespace BuildingBlock.Core.Data;

public abstract class DocumentSessionBase(IDocumentSession session) : IDisposable, IAsyncDisposable
{
    private IDocumentSession? _session = session;

    protected IDocumentSession Session
    {
        get
        {
            ObjectDisposedException.ThrowIf(_session is null, this);
            return _session;
        }
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    public ValueTask DisposeAsync()
    {
        Dispose();
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            _session = null;
        }
    }
}
