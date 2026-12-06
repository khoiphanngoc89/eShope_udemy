using Mapster;

namespace BuildingBlock.Core.Mapping;

internal static class MapsterConfigFactory
{
    internal static TypeAdapterConfig Create(IEnumerable<IRegister> registers)
    {
        var registerList = registers.ToArray();
        var declaredPairs = new Dictionary<Mapster.Models.TypeTuple, Type>();

        foreach (var register in registerList)
        {
            var registerConfig = new TypeAdapterConfig();
            register.Register(registerConfig);

            foreach (var pair in registerConfig.RuleMap.Keys)
            {
                if (declaredPairs.TryGetValue(pair, out var previousRegisterType))
                {
                    throw new InvalidOperationException(
                        $"Mapping pair '{pair.Source.FullName}' to '{pair.Destination.FullName}' is declared by both " +
                        $"registers '{previousRegisterType.FullName}' and '{register.GetType().FullName}'.");
                }

                declaredPairs.Add(pair, register.GetType());
            }
        }

        var config = new TypeAdapterConfig
        {
            RequireDestinationMemberSource = true
        };

        foreach (var register in registerList)
        {
            register.Register(config);
        }

        config.Compile();
        return config;
    }
}


