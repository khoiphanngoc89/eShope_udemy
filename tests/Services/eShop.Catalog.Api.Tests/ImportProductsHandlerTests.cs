namespace eShop.Catalog.Api.Tests;

public class ImportProductsHandlerTests
{
    private static readonly ImportedProduct[] Rows =
    [
        new("Trail Bike", 3, 10m, 1m, 2m, 0.5m, "Trail", "trail.png", ["bikes"]),
        new("Road Bike", 5, 20m, 3m, 4m, 1.5m, "Road", "road.png", ["bikes", "road"])
    ];

    [Theory]
    [InlineData(0, 6)]
    [InlineData(9, 9)]
    public async Task Handle_WhenCostPriceIsZero_UsesTheSumOfCostComponents(int costPrice, int expected)
    {
        var unitOfWork = new InMemoryDocumentSession().CreateUnitOfWork();
        var handler = new ImportProductsHandler(unitOfWork, TestMapper.Create());
        var row = new ImportedProduct("Dress", 1, costPrice, 1m, 2m, 3m, "", "", []);

        await handler.Handle(new ImportProductsCommand([row]), CancellationToken.None);

        Assert.Equal(expected, Assert.Single(unitOfWork.Products.FindAll().ToList()).CostPrice);
    }

    [Fact]
    public async Task Handle_StoresEveryRowAsAnActiveProduct()
    {
        var unitOfWork = new InMemoryDocumentSession().CreateUnitOfWork();
        var handler = new ImportProductsHandler(unitOfWork, TestMapper.Create());

        var result = await handler.Handle(new ImportProductsCommand(Rows), CancellationToken.None);

        Assert.Equal(Rows.Length, result.ImportedCount);
        var stored = unitOfWork.Products.FindAll().ToList();
        Assert.Equal(Rows.Length, stored.Count);
        Assert.Equal(Rows.Length, stored.Select(product => product.Id).Distinct().Count());
        Assert.All(Rows, row =>
        {
            var product = Assert.Single(stored, candidate => candidate.Name == row.Name);
            Assert.NotEqual(Guid.Empty, product.Id);
            Assert.Equal(row.Amount, product.Amount);
            Assert.Equal(row.CostPrice, product.CostPrice);
            Assert.Equal(row.SewingCost, product.SewingCost);
            Assert.Equal(row.FabricCostAccessoriesCost, product.FabricCostAccessoriesCost);
            Assert.Equal(row.PackagingCost, product.PackagingCost);
            Assert.Equal(row.Description, product.Description);
            Assert.Equal(row.ImageFile, product.ImageFile);
            Assert.Equal(row.Categories, product.Categories);
            Assert.True(product.IsActive);
            Assert.False(product.IsDeleted);
            Assert.NotEqual(DateTimeOffset.MinValue, product.CreatedAt);
            Assert.Equal(product.CreatedAt, product.LastModified);
        });
    }

    [Fact]
    public async Task Handle_SavesExactlyOnce()
    {
        var memory = new InMemoryDocumentSession();
        var session = memory.CreateSession();
        var handler = new ImportProductsHandler(memory.CreateUnitOfWork(session), TestMapper.Create());

        await handler.Handle(new ImportProductsCommand(Rows), CancellationToken.None);

        await session.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
