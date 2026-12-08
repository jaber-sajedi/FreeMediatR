using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace FreeMediatR
{
    /// <summary>
    /// Extension methods for registering the mediator and handlers in an <see cref="IServiceCollection"/>.
    /// </summary>
    public static class MediatorServiceCollectionExtensions
    {
        /// <summary>
        /// Adds the mediator and automatically registers all <see cref="IRequestHandler{TRequest,TResponse}"/>
        /// and <see cref="INotificationHandler{TNotification}"/> implementations found in the calling assembly.
        /// </summary>
        /// <param name="services">The service collection.</param>
        /// <param name="assemblies">Assemblies to scan for handlers.</param>
        public static IServiceCollection AddFreeMediatR(
            this IServiceCollection services, params Assembly[] assemblies)
        {
            if (services is null) throw new ArgumentNullException(nameof(services));
            assemblies = assemblies.Length > 0 ? assemblies : new[] { Assembly.GetCallingAssembly() };

            services.AddSingleton<IMediator, Mediator>();

            foreach (var assembly in assemblies)
            {
                RegisterHandlers(services, assembly);
            }

            return services;
        }

        /// <summary>
        /// Backward-compatible alias for <see cref="AddFreeMediatR"/>.
        /// </summary>
        [Obsolete("Use AddFreeMediatR instead.")]
        public static IServiceCollection AddSimpleMediator(
            this IServiceCollection services, params Assembly[] assemblies)
        {
            return services.AddFreeMediatR(assemblies);
        }

        private static void RegisterHandlers(IServiceCollection services, Assembly assembly)
        {
            var handlerTypes = assembly.GetTypes()
                .Where(t => !t.IsAbstract && !t.IsInterface)
                .Where(t => t.GetInterfaces().Any(i =>
                    i.IsGenericType &&
                    (i.GetGenericTypeDefinition() == typeof(IRequestHandler<,>) ||
                     i.GetGenericTypeDefinition() == typeof(IRequestHandler<>) ||
                     i.GetGenericTypeDefinition() == typeof(INotificationHandler<>))))
                .ToList();

            foreach (var handlerType in handlerTypes)
            {
                foreach (var interfaceType in handlerType.GetInterfaces())
                {
                    if (!interfaceType.IsGenericType) continue;

                    var definition = interfaceType.GetGenericTypeDefinition();
                    if (definition == typeof(IRequestHandler<,>))
                    {
                        services.AddTransient(interfaceType, handlerType);
                    }
                    else if (definition == typeof(INotificationHandler<>))
                    {
                        services.AddTransient(interfaceType, handlerType);
                    }
                }
            }
        }
    }
}