using BuildingBlock.Core.Abstractions.Data;
using BuildingBlock.Core.Data;
using Microsoft.Extensions.DependencyInjection;

namespace BuildingBlock.Core.Extensions;

public static class RepositoryExtensions
{
    public static IServiceCollection AddGenericRepository(this IServiceCollection services)
    {
        services.AddScoped(typeof(IRepository<>), typeof(GenericRepository<>));
        return services;
    }
}
