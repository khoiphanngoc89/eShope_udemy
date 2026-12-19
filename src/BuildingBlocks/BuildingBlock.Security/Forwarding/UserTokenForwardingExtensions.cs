using Microsoft.Extensions.DependencyInjection;

namespace BuildingBlock.Security.Forwarding;

public static class UserTokenForwardingExtensions
{
    public static IHttpClientBuilder AddUserTokenForwarding(this IHttpClientBuilder builder)
    {
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddTransient<ForwardUserTokenHandler>();
        return builder.AddHttpMessageHandler<ForwardUserTokenHandler>();
    }
}
