using MediatR;

namespace BuildingBlock.Core.Abstractions.Cqrs;

public interface ICommand : ICommand<Unit>
{
}

public interface ICommand<out TResponse> : IRequest<TResponse>
{
}