namespace eShop.Catalog.Api.Data;

public sealed class CatalogUnitOfWork(IDocumentSession session, IServiceProvider serviceProvider)
    : UnitOfWork(session, serviceProvider), ICatalogUnitOfWork
{
    public IProductRepository Products => GetRepository<IProductRepository>();
}
