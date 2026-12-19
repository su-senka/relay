using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace Relay.Core.Common.Messaging;

public static class MessagingServiceCollectionExtensions
{
    public static IServiceCollection AddMessaging(this IServiceCollection services, Assembly assembly)
    {
        services.AddScoped<IMediator, Mediator>();

        var handlerTypes = assembly.GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false, IsGenericTypeDefinition: false });

        foreach (var type in handlerTypes)
        {
            foreach (var contract in type.GetInterfaces().Where(i => i.IsGenericType))
            {
                var definition = contract.GetGenericTypeDefinition();

                if (definition == typeof(IRequestHandler<,>))
                {
                    services.AddTransient(contract, type);
                }
                else if (definition == typeof(IRequestHandler<>))
                {
                    var requestType = contract.GetGenericArguments()[0];
                    services.AddTransient(contract, type);
                    services.AddTransient(
                        typeof(IRequestHandler<,>).MakeGenericType(requestType, typeof(Nothing)),
                        typeof(VoidRequestHandler<>).MakeGenericType(requestType));
                }
            }
        }

        return services;
    }
}
