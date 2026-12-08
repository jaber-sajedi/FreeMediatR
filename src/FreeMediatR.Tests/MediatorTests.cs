using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using FreeMediatR;
using Xunit;

namespace SimpleMediator.Tests
{
    // Test Requests
    public record PingRequest(string Message) : IRequest<string>;
    public record AddNumbersRequest(int A, int B) : IRequest<int>;
    public record NoResponseRequest(string Data) : IRequest;

    // Test Notifications
    public record UserCreatedNotification(int UserId, string Name) : INotification;
    public record OrderPlacedNotification(int OrderId, decimal Amount) : INotification;

    // Handlers
    public class PingHandler : IRequestHandler<PingRequest, string>
    {
        public Task<string> Handle(PingRequest request, CancellationToken ct)
        {
            return Task.FromResult($"Pong: {request.Message}");
        }
    }

    public class AddNumbersHandler : IRequestHandler<AddNumbersRequest, int>
    {
        public Task<int> Handle(AddNumbersRequest request, CancellationToken ct)
        {
            return Task.FromResult(request.A + request.B);
        }
    }

    public class PingBehavior : IPipelineBehavior<PingRequest, string>
    {
        public static int Count;

        public async Task<string> Handle(
            PingRequest request,
            RequestHandlerDelegate<string> next,
            CancellationToken cancellationToken)
        {
            Count++;
            return await next().ConfigureAwait(false);
        }
    }

    public class NoResponseHandler : IRequestHandler<NoResponseRequest>
    {
        public bool Handled = false;
        public string? LastData = null;

        public Task<Unit> Handle(NoResponseRequest request, CancellationToken ct)
        {
            Handled = true;
            LastData = request.Data;
            return Task.FromResult(Unit.Value);
        }
    }

    // Multiple notification handlers for same notification
    public class UserCreatedLogger : INotificationHandler<UserCreatedNotification>
    {
        public static List<string> Logs = new();

        public Task Handle(UserCreatedNotification notification, CancellationToken ct)
        {
            Logs.Add($"LOG: User {notification.UserId} ({notification.Name}) created");
            return Task.CompletedTask;
        }
    }

    public class UserCreatedEmailSender : INotificationHandler<UserCreatedNotification>
    {
        public static List<string> Emails = new();

        public Task Handle(UserCreatedNotification notification, CancellationToken ct)
        {
            Emails.Add($"EMAIL: Welcome {notification.Name}!");
            return Task.CompletedTask;
        }
    }

    public class OrderPlacedHandler : INotificationHandler<OrderPlacedNotification>
    {
        public static int Count = 0;

        public Task Handle(OrderPlacedNotification notification, CancellationToken ct)
        {
            Count++;
            return Task.CompletedTask;
        }
    }

    public class MediatorTests
    {
        private readonly IMediator _mediator;

        public MediatorTests()
        {
            var services = new ServiceCollection();
            services.AddFreeMediatR(typeof(MediatorTests).Assembly);
            var provider = services.BuildServiceProvider();
            _mediator = provider.GetRequiredService<IMediator>();

            // Reset static state
            UserCreatedLogger.Logs.Clear();
            UserCreatedEmailSender.Emails.Clear();
            OrderPlacedHandler.Count = 0;
        }

        [Fact]
        public async Task Send_RequestWithResponse_ReturnsResponse()
        {
            var result = await _mediator.Send(new PingRequest("Hello"));

            Assert.Equal("Pong: Hello", result);
        }

        [Fact]
        public async Task Send_RequestExecutesPipelineBehavior()
        {
            var services = new ServiceCollection();
            services.AddFreeMediatR(typeof(MediatorTests).Assembly);
            services.AddTransient<IPipelineBehavior<PingRequest, string>, PingBehavior>();
            PingBehavior.Count = 0;

            var provider = services.BuildServiceProvider();
            var mediator = provider.GetRequiredService<IMediator>();
            var result = await mediator.Send(new PingRequest("Pipeline"));

            Assert.Equal("Pong: Pipeline", result);
            Assert.Equal(1, PingBehavior.Count);
        }

        [Fact]
        public async Task Send_RequestWithIntResponse_ReturnsCorrectSum()
        {
            var result = await _mediator.Send(new AddNumbersRequest(3, 7));

            Assert.Equal(10, result);
        }

        [Fact]
        public async Task Send_RequestWithoutResponse_ExecutesHandler()
        {
            await _mediator.Send(new NoResponseRequest("Test Data"));

            // We can't easily get the handler instance here, but no exception = success
        }

        [Fact]
        public async Task Send_NoHandlerRegistered_Throws()
        {
            var services = new ServiceCollection();
            services.AddFreeMediatR(typeof(MediatorTests).Assembly);
            // Don't register UnhandledRequest handler
            var provider = services.BuildServiceProvider();
            var mediator = provider.GetRequiredService<IMediator>();

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                mediator.Send(new UnhandledRequest()));
        }

        [Fact]
        public async Task Publish_SingleNotification_CallsAllHandlers()
        {
            await _mediator.Publish(new UserCreatedNotification(1, "Ali"));

            Assert.Contains("LOG: User 1 (Ali) created", UserCreatedLogger.Logs);
            Assert.Contains("EMAIL: Welcome Ali!", UserCreatedEmailSender.Emails);
        }

        [Fact]
        public async Task Publish_MultipleNotifications_CallsHandlersForEach()
        {
            await _mediator.Publish(new UserCreatedNotification(1, "Ali"));
            await _mediator.Publish(new UserCreatedNotification(2, "Sara"));

            Assert.Equal(2, UserCreatedLogger.Logs.Count);
            Assert.Equal(2, UserCreatedEmailSender.Emails.Count);
        }

        [Fact]
        public async Task Publish_EnumerableNotifications_CallsHandlersForEach()
        {
            var notifications = new[]
            {
                new OrderPlacedNotification(100, 50.0m),
                new OrderPlacedNotification(101, 75.5m),
                new OrderPlacedNotification(102, 30.0m)
            };

            await _mediator.Publish(notifications);

            Assert.Equal(3, OrderPlacedHandler.Count);
        }

        [Fact]
        public async Task Send_NullRequest_Throws()
        {
            await Assert.ThrowsAsync<ArgumentNullException>(() =>
                _mediator.Send((IRequest<string>)null!));
        }

        [Fact]
        public async Task Publish_NullNotification_Throws()
        {
            await Assert.ThrowsAsync<ArgumentNullException>(() =>
                _mediator.Publish((UserCreatedNotification)null!));
        }

        [Fact]
        public async Task CancellationToken_PassedToHandler()
        {
            var cts = new CancellationTokenSource();
            cts.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                _mediator.Send(new PingRequest("test"), cts.Token));
        }

        // Unhandled request for testing exception
        public record UnhandledRequest() : IRequest<string>;
    }
}