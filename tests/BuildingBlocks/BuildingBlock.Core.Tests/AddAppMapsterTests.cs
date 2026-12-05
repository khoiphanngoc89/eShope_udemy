using BuildingBlock.Core.Mapping;
using Mapster;
using MapsterMapper;

namespace BuildingBlock.Core.Tests;

public class AddAppMapsterTests
{
    [Fact]
    public void AddAppMapster_registers_configuration_and_mapper_as_singletons()
    {
        var services = new ServiceCollection();

        services.AddAppMapster(typeof(AddAppMapsterTests).Assembly);

        using var provider = services.BuildServiceProvider();
        Assert.IsType<TypeAdapterConfig>(provider.GetRequiredService<TypeAdapterConfig>());
        Assert.IsType<Mapper>(provider.GetRequiredService<IMapper>());
        Assert.Same(provider.GetRequiredService<TypeAdapterConfig>(), provider.GetRequiredService<TypeAdapterConfig>());
        Assert.Same(provider.GetRequiredService<IMapper>(), provider.GetRequiredService<IMapper>());
    }

    [Fact]
    public void AddAppMapster_applies_concrete_registers_found_in_the_assembly()
    {
        var services = new ServiceCollection();
        services.AddAppMapster(typeof(AddAppMapsterTests).Assembly);

        using var provider = services.BuildServiceProvider();
        var mapper = provider.GetRequiredService<IMapper>();
        var result = mapper.Map<RegisteredDestination>(new RegisteredSource { Input = "mapped by register" });

        Assert.Equal("mapped by register", result.Output);
    }

    [Fact]
    public void Mapper_copies_matching_members_without_a_declared_rule()
    {
        var services = new ServiceCollection();
        services.AddAppMapster(typeof(AddAppMapsterTests).Assembly);

        using var provider = services.BuildServiceProvider();
        var result = provider.GetRequiredService<IMapper>().Map<ConventionDestination>(
            new ConventionSource { Value = "copied by name" });

        Assert.Equal("copied by name", result.Value);
    }

    [Fact]
    public void Create_throws_when_a_destination_member_has_no_source_or_rule()
    {
        var exception = Assert.ThrowsAny<Exception>(() => MapsterConfigFactory.Create(
            [new BrokenRegister<BrokenSource>()]));

        Assert.Contains(nameof(BrokenSource), exception.ToString());
        Assert.Contains(nameof(BrokenDestination), exception.ToString());
        Assert.Contains(nameof(BrokenDestination.Unmapped), exception.ToString());
    }

    [Fact]
    public void Create_throws_when_two_registers_declare_the_same_pair()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => MapsterConfigFactory.Create(
        [
            new FirstDuplicateRegister<DuplicateSource>(),
            new SecondDuplicateRegister<DuplicateSource>()
        ]));

        Assert.Contains(nameof(DuplicateSource), exception.Message);
        Assert.Contains(nameof(DuplicateDestination), exception.Message);
        Assert.Contains(nameof(FirstDuplicateRegister<DuplicateSource>), exception.Message);
        Assert.Contains(nameof(SecondDuplicateRegister<DuplicateSource>), exception.Message);
    }

    [Fact]
    public void AddAppMapster_does_not_modify_global_mapping_rules()
    {
        var globalRules = TypeAdapterConfig.GlobalSettings.RuleMap;
        Assert.DoesNotContain(globalRules.Keys, key => key.Source == typeof(RegisteredSource) && key.Destination == typeof(RegisteredDestination));

        var services = new ServiceCollection();
        services.AddAppMapster(typeof(AddAppMapsterTests).Assembly);

        Assert.DoesNotContain(TypeAdapterConfig.GlobalSettings.RuleMap.Keys, key => key.Source == typeof(RegisteredSource) && key.Destination == typeof(RegisteredDestination));
    }

    public sealed class RegisteredSource
    {
        public string Input { get; set; } = string.Empty;
    }

    public sealed class RegisteredDestination
    {
        public string Output { get; set; } = string.Empty;
    }

    public sealed class RegisteredMappingRegister : IRegister
    {
        public void Register(TypeAdapterConfig config) => config
            .NewConfig<RegisteredSource, RegisteredDestination>()
            .Map(destination => destination.Output, source => source.Input);
    }

    public sealed class ConventionSource
    {
        public string Value { get; set; } = string.Empty;
    }

    public sealed class ConventionDestination
    {
        public string Value { get; set; } = string.Empty;
    }

    public sealed class BrokenSource { }

    public sealed class BrokenDestination
    {
        public string Unmapped { get; set; } = string.Empty;
    }

    public sealed class BrokenRegister<TSource> : IRegister
    {
        public void Register(TypeAdapterConfig config) => config.NewConfig<TSource, BrokenDestination>();
    }

    public readonly struct DuplicateSource { }

    public readonly struct DuplicateDestination { }

    public sealed class FirstDuplicateRegister<TSource> : IRegister
    {
        public void Register(TypeAdapterConfig config) => config.NewConfig<TSource, DuplicateDestination>();
    }

    public sealed class SecondDuplicateRegister<TSource> : IRegister
    {
        public void Register(TypeAdapterConfig config) => config.NewConfig<TSource, DuplicateDestination>();
    }
}


