using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace FreeMediatR
{
    /// <summary>
    /// Marker interface for a request that returns a response.
    /// </summary>
    /// <typeparam name="TResponse">The type of the response.</typeparam>
    public interface IRequest<TResponse>
    {
    }

    /// <summary>
    /// Marker interface for a request that does not return a response (unit response).
    /// </summary>
    public interface IRequest : IRequest<Unit>
    {
    }

    /// <summary>
    /// Marker interface for a notification (fire-and-forget message with no response).
    /// </summary>
    public interface INotification
    {
    }

    /// <summary>
    /// Represents an empty response used by commands and notifications.
    /// </summary>
    public readonly struct Unit
    {
        public static readonly Unit Value = default;

        public override string ToString() => "Unit";
    }

    /// <summary>
    /// Handles a request and produces a response.
    /// </summary>
    /// <typeparam name="TRequest">The type of the request.</typeparam>
    /// <typeparam name="TResponse">The type of the response.</typeparam>
    public interface IRequestHandler<in TRequest, TResponse>
        where TRequest : IRequest<TResponse>
    {
        Task<TResponse> Handle(TRequest request, CancellationToken cancellationToken);
    }

    /// <summary>
    /// Handles a request that does not return a response.
    /// </summary>
    /// <typeparam name="TRequest">The type of the request.</typeparam>
    public interface IRequestHandler<in TRequest> : IRequestHandler<TRequest, Unit>
        where TRequest : IRequest
    {
    }

    /// <summary>
    /// Handles a notification.
    /// </summary>
    /// <typeparam name="TNotification">The type of the notification.</typeparam>
    public interface INotificationHandler<in TNotification>
        where TNotification : INotification
    {
        Task Handle(TNotification notification, CancellationToken cancellationToken);
    }

    /// <summary>
    /// Executes the next step in a request pipeline and returns a response.
    /// </summary>
    public delegate Task<TResponse> RequestHandlerDelegate<TResponse>();

    /// <summary>
    /// Wraps request handling with cross-cutting behavior.
    /// </summary>
    public interface IPipelineBehavior<in TRequest, TResponse>
        where TRequest : IRequest<TResponse>
    {
        Task<TResponse> Handle(
            TRequest request,
            RequestHandlerDelegate<TResponse> next,
            CancellationToken cancellationToken);
    }

    /// <summary>
    /// The mediator interface for sending requests and publishing notifications.
    /// </summary>
    public interface IMediator
    {
        Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default);

        Task Send(IRequest request, CancellationToken cancellationToken = default);

        Task Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default)
            where TNotification : INotification;

        Task Publish<TNotification>(IEnumerable<TNotification> notifications, CancellationToken cancellationToken = default)
            where TNotification : INotification;
    }
}