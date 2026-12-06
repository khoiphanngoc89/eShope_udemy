using BuildingBlock.Core.Extensions;

namespace eShop.Catalog.Api.Tests.Support;

public static class TestMapper
{
    public static IMapper Create()
    {
        var services = new ServiceCollection();
        services.AddAppMapster(typeof(Program).Assembly);

        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IMapper>();
    }
}
