using BuildingBlock.Core.Abstractions.Data;
using eShop.Catalog.Api.Abstractions;
using eShop.Catalog.Api.Data.Repositories;
using eShop.Catalog.Api.Models;
using eShop.Catalog.Api.Tests.Support;

namespace eShop.Catalog.Api.Tests;

public class ProductRepositoryTests
{
    [Fact]
    public void ProductRepository_ImplementsProductAndCommonContracts()
    {
        var repository = new ProductRepository(new InMemoryDocumentSession().CreateSession());

        Assert.IsAssignableFrom<IProductRepository>(repository);
        Assert.IsAssignableFrom<IRepository<Product>>(repository);
    }

    [Fact]
    public async Task Create_ThenSaveChanges_PersistsProduct()
    {
        var memory = new InMemoryDocumentSession();
        var session = memory.CreateSession();
        var repository = new ProductRepository(session);
        var product = new Product
        {
            Id = Guid.NewGuid(),
            Name = "Trail Bike",
            CostPrice = 10m,
            Description = "Desc",
            ImageFile = "file.png",
            Categories = ["bikes"]
        };

        repository.Create(product);
        await session.SaveChangesAsync();

        var stored = await memory.LoadAsync(product.Id);
        Assert.NotNull(stored);
        Assert.Equal(product.Name, stored.Name);
    }
}
