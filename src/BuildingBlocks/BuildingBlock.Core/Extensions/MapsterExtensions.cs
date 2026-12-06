using System.Reflection;
using BuildingBlock.Core.Mapping;
using Mapster;
using MapsterMapper;
using Microsoft.Extensions.DependencyInjection;

namespace BuildingBlock.Core.Extensions;

public static class MapsterExtensions
{
    public static IServiceCollection AddAppMapster(this IServiceCollection services, params Assembly[] assemblies)
    {
        if (assemblies.Length == 0)
        {
            var entryAssembly = Assembly.GetEntryAssembly();
            var callingAssembly = Assembly.GetCallingAssembly();
            assemblies = new[] { entryAssembly, callingAssembly }
                .Where(assembly => assembly is not null)
                .Distinct()
                .Cast<Assembly>()
                .ToArray();
        }

        var registers = assemblies
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => typeof(IRegister).IsAssignableFrom(type)
                && type.IsClass
                && !type.IsAbstract
                && !type.ContainsGenericParameters)
            .Select(type => (IRegister)Activator.CreateInstance(type)!)
            .ToArray();

        var config = MapsterConfigFactory.Create(registers);
        services.AddSingleton(config);
        services.AddSingleton<IMapper>(new Mapper(config));
        return services;
    }
}
