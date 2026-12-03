using BuildingBlock.Core.Abstractions.Data;
using BuildingBlock.Core.Data;
using BuildingBlock.Core.Models;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace BuildingBlock.Tests.Support;

public sealed class Widget : BaseEntity;

public sealed class Gadget : BaseEntity;

public interface IWidgetRepository : IRepository<Widget>;

public interface IGadgetRepository : IRepository<Gadget>;

public sealed class WidgetRepository(IDocumentSession session) : GenericRepository<Widget>(session), IWidgetRepository;

public sealed class GadgetRepository(IDocumentSession session) : GenericRepository<Gadget>(session), IGadgetRepository;

public interface ITestUnitOfWork : IUnitOfWork
{
    IWidgetRepository Widgets { get; }
    IGadgetRepository Gadgets { get; }
}

public sealed class TestUnitOfWork(IDocumentSession session, IServiceProvider serviceProvider)
    : UnitOfWork(session, serviceProvider), ITestUnitOfWork
{
    public IWidgetRepository Widgets => GetRepository<IWidgetRepository>();
    public IGadgetRepository Gadgets => GetRepository<IGadgetRepository>();
}

public static class TestDataAccess
{
    public static ServiceCollection CreateServices()
    {
        var services = new ServiceCollection();
        services.AddScoped<IDocumentSession>(_ => Substitute.For<IDocumentSession>());
        services.AddScoped<IWidgetRepository, WidgetRepository>();
        services.AddScoped<IGadgetRepository, GadgetRepository>();
        services.AddScoped<ITestUnitOfWork, TestUnitOfWork>();
        return services;
    }
}
