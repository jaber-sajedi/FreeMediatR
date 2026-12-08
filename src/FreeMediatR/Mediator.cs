using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace FreeMediatR
{
    /// <summary>
    /// The default implementation of <see cref="IMediator"/>.
    /// Resolves handlers from the provided <see cref="IServiceProvider"/>.
    /// </summary>
    public class Mediator : IMediator
    {
        private readonly IServiceProvider _serviceProvider;

        public Mediator(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
        }

        public async Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
        {
            if (request is null) throw new ArgumentNullException(nameof(request));
            cancellationToken.ThrowIfCancellationRequested();

            var requestType = request.GetType();
            var handlerType = typeof(IRequestHandler<,>).MakeGenericType(requestType, typeof(TResponse));

            var handler = _serviceProvider.GetService(handlerType);
            if (handler is null)
            {
                throw new InvalidOperationException(
                    $"No handler registered for request type '{requestType.FullName}'. " +
                    $"Register an implementation of '{handlerType.FullName}'.");
            }

            var handleMethod = handlerType.GetMethod("Handle");
            if (handleMethod is null)
            {
                throw new InvalidOperationException($"Handle method not found on handler for '{requestType.FullName}'.");
            }

            RequestHandlerDelegate<TResponse> handlerDelegate = async () =>
            {
                try
                {
                    var result = handleMethod.Invoke(handler, new object[] { request, cancellationToken });
                    if (result is Task<TResponse> task)
                    {
                        return await task.ConfigureAwait(false);
                    }

                    throw new InvalidOperationException(
                        $"Handler for '{requestType.FullName}' did not return Task<{typeof(TResponse).FullName}>.");
                }
                catch (TargetInvocationException exception) when (exception.InnerException is not null)
                {
                    throw exception.InnerException;
                }
            };

            return await ExecutePipeline(request, handlerDelegate, cancellationToken).ConfigureAwait(false);
        }

        public async Task Send(IRequest request, CancellationToken cancellationToken = default)
        {
            await Send<Unit>(request, cancellationToken).ConfigureAwait(false);
        }

        public async Task Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default)
            where TNotification : INotification
        {
            if (notification is null) throw new ArgumentNullException(nameof(notification));
            cancellationToken.ThrowIfCancellationRequested();

            var notificationType = typeof(TNotification);
            var handlerType = typeof(INotificationHandler<>).MakeGenericType(notificationType);

            var handlers = GetHandlers(handlerType);
            var tasks = handlers.Select(h =>
            {
                var handleMethod = handlerType.GetMethod("Handle")!;
                var result = handleMethod.Invoke(h, new object[] { notification, cancellationToken });
                return (Task)result!;
            });

            await Task.WhenAll(tasks).ConfigureAwait(false);
        }

        public async Task Publish<TNotification>(IEnumerable<TNotification> notifications, CancellationToken cancellationToken = default)
            where TNotification : INotification
        {
            if (notifications is null) throw new ArgumentNullException(nameof(notifications));
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var n in notifications)
            {
                await Publish(n, cancellationToken).ConfigureAwait(false);
            }
        }

        private async Task<TResponse> ExecutePipeline<TResponse>(
            object request,
            RequestHandlerDelegate<TResponse> handler,
            CancellationToken cancellationToken)
        {
            var requestType = request.GetType();
            var behaviorType = typeof(IPipelineBehavior<,>).MakeGenericType(requestType, typeof(TResponse));
            var enumerableType = typeof(IEnumerable<>).MakeGenericType(behaviorType);

            var behaviors = (_serviceProvider.GetService(enumerableType) as IEnumerable<object>)?.ToArray()
                ?? Array.Empty<object>();

            RequestHandlerDelegate<TResponse> next = handler;
            for (var behaviorIndex = behaviors.Length - 1; behaviorIndex >= 0; behaviorIndex--)
            {
                var currentBehavior = behaviors[behaviorIndex];
                var previousNext = next;
                next = async () =>
                {
                    var handleMethod = behaviorType.GetMethod("Handle")!;
                    try
                    {
                        var result = handleMethod.Invoke(
                            currentBehavior,
                            new object[] { request, previousNext, cancellationToken });

                        if (result is Task<TResponse> task)
                        {
                            return await task.ConfigureAwait(false);
                        }

                        throw new InvalidOperationException(
                            $"Pipeline behavior '{currentBehavior.GetType().FullName}' did not return the expected task.");
                    }
                    catch (TargetInvocationException exception) when (exception.InnerException is not null)
                    {
                        throw exception.InnerException;
                    }
                };
            }

            return await next().ConfigureAwait(false);
        }

        private IEnumerable<object> GetHandlers(Type handlerType)
{
            // Try IServiceProvider.GetService for IEnumerable<T>
            var enumerableType = typeof(IEnumerable<>).MakeGenericType(handlerType);
            var service = _serviceProvider.GetService(enumerableType);
            if (service is IEnumerable<object> enumerable)
            {
                return enumerable;
            }

            // Fallback: try GetServices via reflection (Microsoft.Extensions.DependencyInjection)
            var getServicesMethod = _serviceProvider.GetType().GetMethod("GetServices");
            if (getServicesMethod is not null)
            {
                var generic = getServicesMethod.MakeGenericMethod(handlerType);
                var result = generic.Invoke(_serviceProvider, null);
                if (result is IEnumerable<object> list)
                {
                    return list;
                }
            }

            return Array.Empty<object>();
        }
    }
}