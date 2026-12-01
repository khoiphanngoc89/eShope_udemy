using BuildingBlock.Core.Models;

namespace BuildingBlock.Core.Abstractions.Data;

public interface IUnitOfWork
{
    IRepository<T> Repository<T>() where T : BaseEntity;
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
