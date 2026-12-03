using eShop.Catalog.Api.Abstractions;
using eShop.Catalog.Api.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace eShop.Catalog.Api.Tests;

public class CatalogDataRegistrationTests
{
    [Fact]
    public void CatalogUnitOfWork_ResolvesEveryRepositoryFromServiceRegistrations()
    {
        using var factory = new CatalogApiFactory();
        using var scope = factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<ICatalogUnitOfWork>();

        var properties = typeof(ICatalogUnitOfWork).GetProperties();

        Assert.NotEmpty(properties);
        Assert.All(properties, property =>
        {
            var repository = property.GetValue(unitOfWork);
            Assert.NotNull(repository);
            Assert.Same(repository, property.GetValue(unitOfWork));
            Assert.Same(repository, scope.ServiceProvider.GetRequiredService(property.PropertyType));
        });
    }
}
