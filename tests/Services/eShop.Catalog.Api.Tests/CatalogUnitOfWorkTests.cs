using eShop.Catalog.Api.Abstractions;
using eShop.Catalog.Api.Data;
using eShop.Catalog.Api.Data.Repositories;
using eShop.Catalog.Api.Models;
using eShop.Catalog.Api.Tests.Support;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace eShop.Catalog.Api.Tests;

public class CatalogUnitOfWorkTests
{
    [Fact]
    public void Products_IsTheProductRepositoryContract()
    {
        using var scope = CreateScope(new InMemoryDocumentSession());

        var unitOfWork = scope.ServiceProvider.GetRequiredService<ICatalogUnitOfWork>();

        Assert.IsAssignableFrom<IProductRepository>(unitOfWork.Products);
    }

    [Fact]
    public async Task SaveChangesAsync_CommitsProductsCreate()
    {
        var memory = new InMemoryDocumentSession();
        using var scope = CreateScope(memory);
        var unitOfWork = scope.ServiceProvider.GetRequiredService<ICatalogUnitOfWork>();
        var product = new Product
        {
            Id = Guid.NewGuid(),
            Name = "Trail Bike",
            CostPrice = 10m,
            Description = "Desc",
            ImageFile = "file.png",
            Categories = ["bikes"]
        };

        unitOfWork.Products.Create(product);
        await unitOfWork.SaveChangesAsync();

        var stored = await memory.LoadAsync(product.Id);
        Assert.NotNull(stored);
        Assert.Equal(product.Name, stored.Name);
    }

    [Fact]
    public void Products_WhenReadTwice_ReturnsSameInstance()
    {
        using var scope = CreateScope(new InMemoryDocumentSession());
        var unitOfWork = scope.ServiceProvider.GetRequiredService<ICatalogUnitOfWork>();

        Assert.Same(unitOfWork.Products, unitOfWork.Products);
    }

    [Fact]
    public void Products_WhenSubstituteIsRegistered_ReturnsTheSubstitute()
    {
        var substitute = Substitute.For<IProductRepository>();
        using var scope = CreateScope(
            new InMemoryDocumentSession(),
            services => services.AddScoped(_ => substitute));

        var unitOfWork = scope.ServiceProvider.GetRequiredService<ICatalogUnitOfWork>();

        Assert.Same(substitute, unitOfWork.Products);
    }

    private static IServiceScope CreateScope(
        InMemoryDocumentSession memory,
        Action<IServiceCollection>? overrides = null)
    {
        var services = new ServiceCollection();
        services.AddScoped<IDocumentSession>(_ => memory.CreateSession());
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<ICatalogUnitOfWork, CatalogUnitOfWork>();
        overrides?.Invoke(services);
        return services.BuildServiceProvider().CreateScope();
    }
}
