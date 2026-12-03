namespace eShop.Catalog.Api.Data.Repositories;

public sealed class ProductRepository(IDocumentSession session) : GenericRepository<Product>(session), IProductRepository;
