# FreeMediatR

A lightweight, zero-dependency mediator implementation for .NET that provides **Request/Response** and **Notification** (pub/sub) patterns — similar to MediatR but free, simple, and easy to embed.

## Features

- **Request/Response** (Commands & Queries) — `IRequest<TResponse>` / `IRequestHandler<TRequest, TResponse>`
- **Notifications** (Events) — `INotification` / `INotificationHandler<TNotification>` (multi-handler support)
- **Built-in DI integration** — one-liner registration with `services.AddFreeMediatR()`
- **Microsoft DI integration** — compatible with `Microsoft.Extensions.DependencyInjection`
- **Targets .NET 8+** (netstandard2.0 compatible core)
- **Free & open source** (MIT)

## Installation

```bash
dotnet add package FreeMediatR
```

Or via Package Manager:
```
Install-Package FreeMediatR
```

## Quick Start

### 1. Register in DI (Program.cs / Startup.cs)

```csharp
using FreeMediatR;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
services.AddFreeMediatR(typeof(Program).Assembly); // scans calling assembly
var provider = services.BuildServiceProvider();

var mediator = provider.GetRequiredService<IMediator>();
```

### 2. Create a Request & Handler

```csharp
// Request (Query or Command)
public record GetUserQuery(int Id) : IRequest<UserDto>;

public record UserDto(int Id, string Name, string Email);

// Handler
public class GetUserHandler : IRequestHandler<GetUserQuery, UserDto>
{
    public Task<UserDto> Handle(GetUserQuery request, CancellationToken ct)
    {
        // your logic here
        return Task.FromResult(new UserDto(request.Id, "Ali", "ali@example.com"));
    }
}
```

### 3. Send the Request

```csharp
var user = await mediator.Send(new GetUserQuery(42));
Console.WriteLine(user.Name); // Ali
```

### 4. Notifications (Fire-and-Forget)

```csharp
public record UserCreatedEvent(int UserId, string Email) : INotification;

public class SendWelcomeEmailHandler : INotificationHandler<UserCreatedEvent>
{
    public Task Handle(UserCreatedEvent notification, CancellationToken ct)
    {
        Console.WriteLine($"Sending welcome email to {notification.Email}");
        return Task.CompletedTask;
    }
}

public class LogUserCreatedHandler : INotificationHandler<UserCreatedEvent>
{
    public Task Handle(UserCreatedEvent notification, CancellationToken ct)
    {
        Console.WriteLine($"User {notification.UserId} created - logged");
        return Task.CompletedTask;
    }
}

// Both handlers run in parallel
await mediator.Publish(new UserCreatedEvent(42, "ali@example.com"));
```

## Pipeline Behaviors (Optional)

Add cross-cutting concerns (logging, validation, caching) via pipeline behaviors:

```csharp
public interface IPipelineBehavior<TRequest, TResponse>
{
    Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct);
}

public delegate Task<TResponse> RequestHandlerDelegate<TResponse>();
```

Register them with:

```csharp
services.AddTransient(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
```

And the Mediator will execute them in order.

## API Reference

| Type | Purpose |
|------|---------|
| `IRequest<TResponse>` | A request that returns a response |
| `IRequest` | A request returning `Unit` (void) |
| `IRequestHandler<TRequest, TResponse>` | Handles a request |
| `INotification` | A notification (event) |
| `INotificationHandler<TNotification>` | Handles a notification |
| `IMediator` | Main entry point: `Send`, `Publish` |
| `Mediator` | Default implementation |
| `Unit` | Empty struct for void responses |

## Migration from MediatR

| MediatR | SimpleMediator |
|---------|----------------|
| `IMediator` | `FreeMediatR.IMediator` |
| `IRequest<T>` | `FreeMediatR.IRequest<T>` |
| `IRequestHandler<T, R>` | `FreeMediatR.IRequestHandler<T, R>` |
| `INotification` | `FreeMediatR.INotification` |
| `INotificationHandler<T>` | `FreeMediatR.INotificationHandler<T>` |
| `services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(...))` | `services.AddFreeMediatR(assembly)` |

> **Tip:** Use `global using FreeMediatR;` to keep your code clean.

## Author

**Jaber Sajedi** - [GitHub](https://github.com/jaber-sajedi)

## License

MIT — free for commercial use.

## Contributing

PRs welcome! Open an issue or submit a pull request.

---

**FreeMediatR** — mediator pattern made free and simple.