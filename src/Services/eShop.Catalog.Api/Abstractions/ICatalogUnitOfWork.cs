using BuildingBlock.Core.Abstractions.Data;

namespace eShop.Catalog.Api.Abstractions;

public interface ICatalogUnitOfWork : IUnitOfWork
{
    IProductRepository Products { get; }
}
