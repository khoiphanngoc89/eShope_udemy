using System.Reflection;
using BuildingBlock.Core.Models;

namespace eShop.Catalog.Api.Tests;

public class ProductMappingTests
{
    private readonly IMapper _mapper = TestMapper.Create();

    [Fact]
    public void Map_CreateProductCommand_To_Product_CopiesBusinessFieldsAndSetsDefaultsWithDistinctIds()
    {
        var command = new CreateProductCommand(
            "Trail Bike",
            5,
            1299.50m,
            120.25m,
            340.75m,
            45.10m,
            "A sturdy trail bike",
            "trail-bike.png",
            ["bikes", "outdoor"]);

        var first = _mapper.Map<Product>(command);
        var second = _mapper.Map<Product>(command);

        AssertProductMatchesInput(
            first,
            command.Name,
            command.Amount,
            command.CostPrice,
            command.SewingCost,
            command.FabricCostAccessoriesCost,
            command.PackagingCost,
            command.Description,
            command.ImageFile,
            command.Categories);
        AssertNewProductSystemFields(first);
        AssertNewProductSystemFields(second);
        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void Map_ImportedProduct_To_Product_CopiesBusinessFieldsAndSetsDefaultsWithDistinctIds()
    {
        var imported = new ImportedProduct(
            "Road Bike",
            8,
            1899.00m,
            150.00m,
            410.50m,
            55.25m,
            "A lightweight road bike",
            "road-bike.png",
            ["bikes", "road"]);

        var first = _mapper.Map<Product>(imported);
        var second = _mapper.Map<Product>(imported);

        AssertProductMatchesInput(
            first,
            imported.Name,
            imported.Amount,
            imported.CostPrice,
            imported.SewingCost,
            imported.FabricCostAccessoriesCost,
            imported.PackagingCost,
            imported.Description,
            imported.ImageFile,
            imported.Categories);
        AssertNewProductSystemFields(first);
        AssertNewProductSystemFields(second);
        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void Map_UpdateProductCommand_Onto_ExistingProduct_UpdatesBusinessFieldsAndPreservesSystemFields()
    {
        var productId = Guid.NewGuid();
        var commandId = Guid.NewGuid();
        var createdAt = new DateTimeOffset(2026, 1, 10, 8, 30, 0, TimeSpan.Zero);
        var lastModified = new DateTimeOffset(2026, 2, 15, 14, 45, 0, TimeSpan.Zero);
        const string createdBy = "creator@eshop.test";
        const string lastModifiedBy = "editor@eshop.test";

        var existingProduct = new Product
        {
            Id = productId,
            Name = "Old Bike",
            Amount = 2,
            CostPrice = 500m,
            SewingCost = 50m,
            FabricCostAccessoriesCost = 100m,
            PackagingCost = 15m,
            Description = "Old description",
            ImageFile = "old.png",
            Categories = ["legacy"],
            IsActive = false,
            IsDeleted = true,
            CreatedAt = createdAt,
            LastModified = lastModified,
            CreatedBy = createdBy,
            LastModifiedBy = lastModifiedBy
        };

        var command = new UpdateProductCommand(
            commandId,
            "Updated Bike",
            12,
            2499.99m,
            210.40m,
            520.80m,
            62.35m,
            "Updated description",
            "updated.png",
            ["bikes", "featured"]);

        var mapped = _mapper.Map(command, existingProduct);

        Assert.Same(existingProduct, mapped);
        AssertProductMatchesInput(
            mapped,
            command.Name,
            command.Amount,
            command.CostPrice,
            command.SewingCost,
            command.FabricCostAccessoriesCost,
            command.PackagingCost,
            command.Description,
            command.ImageFile,
            command.Categories);
        Assert.Equal(productId, mapped.Id);
        Assert.False(mapped.IsActive);
        Assert.True(mapped.IsDeleted);
        Assert.Equal(createdAt, mapped.CreatedAt);
        Assert.Equal(lastModified, mapped.LastModified);
        Assert.Equal(createdBy, mapped.CreatedBy);
        Assert.Equal(lastModifiedBy, mapped.LastModifiedBy);
    }

    [Fact]
    public void Map_CreateProductRequest_To_CreateProductCommand_CopiesEveryMember()
    {
        var request = new CreateProductRequest("Bike", 3, 10m, 1m, 2m, 0.5m, "Trail", "bike.png", ["bikes"]);

        var command = TestMapper.Create().Map<CreateProductCommand>(request);

        Assert.Equivalent(request, command, strict: true);
    }

    [Fact]
    public void Map_UpdateProductRequest_To_UpdateProductCommand_CopiesEveryMember()
    {
        var request = new UpdateProductRequest(
            Guid.NewGuid(),
            "Gravel Bike",
            4,
            1599.75m,
            135.20m,
            380.60m,
            48.90m,
            "A versatile gravel bike",
            "gravel-bike.png",
            ["bikes", "gravel"]);

        var command = _mapper.Map<UpdateProductCommand>(request);

        Assert.Equal(request.Id, command.Id);
        Assert.Equal(request.Name, command.Name);
        Assert.Equal(request.Amount, command.Amount);
        Assert.Equal(request.CostPrice, command.CostPrice);
        Assert.Equal(request.SewingCost, command.SewingCost);
        Assert.Equal(request.FabricCostAccessoriesCost, command.FabricCostAccessoriesCost);
        Assert.Equal(request.PackagingCost, command.PackagingCost);
        Assert.Equal(request.Description, command.Description);
        Assert.Equal(request.ImageFile, command.ImageFile);
        Assert.Equal(request.Categories, command.Categories);
    }

    [Fact]
    public void Map_GetProductsRequest_To_GetProductsQuery_CopiesEveryNonDefaultMember()
    {
        var request = new GetProductsRequest(
            PageNumber: 3,
            PageSize: 25,
            Name: "Trail",
            CostPrice: 129.99m,
            SewingCost: 15.50m,
            FabricCostAccessoriesCost: 42.75m,
            PackagingCost: 8.25m,
            Category: "bikes",
            OrderBy: ProductOrderBy.Name,
            OrderDirection: OrderDirection.Asc);

        var query = _mapper.Map<GetProductsQuery>(request);

        AssertGetProductsQueryMatchesRequest(request, query);
    }

    [Fact]
    public void Map_DefaultGetProductsRequest_To_GetProductsQuery_CopiesEveryDefaultMember()
    {
        var request = new GetProductsRequest();

        var query = _mapper.Map<GetProductsQuery>(request);

        AssertGetProductsQueryMatchesRequest(request, query);
    }

    [Fact]
    public void Map_ProductInputs_To_Product_CopiesEveryDeclaredWritableProductPropertyByName()
    {
        var createCommand = new CreateProductCommand(
            "Trail Bike",
            5,
            1299.50m,
            120.25m,
            340.75m,
            45.10m,
            "A sturdy trail bike",
            "trail-bike.png",
            ["bikes", "outdoor"]);

        var importedProduct = new ImportedProduct(
            "Road Bike",
            8,
            1899.00m,
            150.00m,
            410.50m,
            55.25m,
            "A lightweight road bike",
            "road-bike.png",
            ["bikes", "road"]);

        var updateCommand = new UpdateProductCommand(
            Guid.NewGuid(),
            "Updated Bike",
            12,
            2499.99m,
            210.40m,
            520.80m,
            62.35m,
            "Updated description",
            "updated.png",
            ["bikes", "featured"]);

        AssertDeclaredWritableProductPropertiesMatch(createCommand, _mapper.Map<Product>(createCommand));
        AssertDeclaredWritableProductPropertiesMatch(importedProduct, _mapper.Map<Product>(importedProduct));
        AssertDeclaredWritableProductPropertiesMatch(updateCommand, _mapper.Map(updateCommand, new Product()));
    }

    private static void AssertGetProductsQueryMatchesRequest(GetProductsRequest request, GetProductsQuery query)
    {
        Assert.Equal(request.PageNumber, query.PageNumber);
        Assert.Equal(request.PageSize, query.PageSize);
        Assert.Equal(request.Name, query.Name);
        Assert.Equal(request.CostPrice, query.CostPrice);
        Assert.Equal(request.SewingCost, query.SewingCost);
        Assert.Equal(request.FabricCostAccessoriesCost, query.FabricCostAccessoriesCost);
        Assert.Equal(request.PackagingCost, query.PackagingCost);
        Assert.Equal(request.Category, query.Category);
        Assert.Equal(request.OrderBy, query.OrderBy);
        Assert.Equal(request.OrderDirection, query.OrderDirection);
    }

    private static void AssertDeclaredWritableProductPropertiesMatch(object source, Product destination)
    {
        var writableProperties = typeof(Product)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(property => property.CanWrite)
            .ToArray();

        Assert.NotEmpty(writableProperties);

        var sourceType = source.GetType();
        foreach (var property in writableProperties)
        {
            var sourceProperty = sourceType.GetProperty(property.Name, BindingFlags.Public | BindingFlags.Instance);
            Assert.NotNull(sourceProperty);
            Assert.Equal(sourceProperty.GetValue(source), property.GetValue(destination));
        }
    }

    private static void AssertProductMatchesInput(
        Product product,
        string name,
        int amount,
        decimal costPrice,
        decimal sewingCost,
        decimal fabricCostAccessoriesCost,
        decimal packagingCost,
        string description,
        string imageFile,
        List<string> categories)
    {
        Assert.Equal(name, product.Name);
        Assert.Equal(amount, product.Amount);
        Assert.Equal(costPrice, product.CostPrice);
        Assert.Equal(sewingCost, product.SewingCost);
        Assert.Equal(fabricCostAccessoriesCost, product.FabricCostAccessoriesCost);
        Assert.Equal(packagingCost, product.PackagingCost);
        Assert.Equal(description, product.Description);
        Assert.Equal(imageFile, product.ImageFile);
        Assert.Equal(categories, product.Categories);
    }

    private static void AssertNewProductSystemFields(Product product)
    {
        Assert.NotEqual(Guid.Empty, product.Id);
        Assert.True(product.IsActive);
        Assert.False(product.IsDeleted);
        Assert.Equal(default, product.CreatedAt);
        Assert.Equal(default, product.LastModified);
        Assert.Null(product.CreatedBy);
        Assert.Null(product.LastModifiedBy);
    }
}
