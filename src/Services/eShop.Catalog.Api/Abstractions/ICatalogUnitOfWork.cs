using BuildingBlock.Core.Abstractions.Data;
using BuildingBlock.Core.Data;

namespace eShop.Catalog.Api.Abstractions;

public interface ICatalogUnitOfWork : IUnitOfWork
{
    IRepository<Product> Products { get; }
}
