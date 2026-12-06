using System.Linq.Expressions;
using BuildingBlock.Core.Models;

namespace BuildingBlock.Core.Abstractions.Data;

public interface IRepositoryQueryBase<T> : IDisposable, IAsyncDisposable where T : BaseEntity
{
    Task<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    IQueryable<T> FindAll();
    IQueryable<T> FindByCondition(Expression<Func<T, bool>> condition);
}
