using BuildingBlock.Core.Abstractions.Data;
using BuildingBlock.Core.Models;
using Marten;

namespace BuildingBlock.Core.Data;

public abstract class GenericRepository<T>(IDocumentSession session) : RepositoryQueryBase<T>(session), IRepository<T>
    where T : BaseEntity
{
    public void Create(T entity) => Store(entity, now => entity.CreatedAt = now);

    public void Update(T entity) => Store(entity);

    public void Delete(T entity) => Store(entity, _ => entity.IsDeleted = true);

    private void Store(T entity, Action<DateTimeOffset>? change = null)
    {
        var documentSession = Session; // throws once disposed, before the entity is touched
        var now = DateTimeOffset.UtcNow;
        change?.Invoke(now);
        entity.LastModified = now;
        T[] entities = [entity];
        documentSession.Store(entities);
    }
}
