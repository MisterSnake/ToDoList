using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace TaskManager.IntegrationTests.Infrastructure;

/// <summary>
/// Endpoints that exist only in the test host. They go through the real pipeline (MediatR, behaviors and
/// exception handlers); only the route registration is test-specific.
/// </summary>
public static class TestEndpoints
{
    public const string ValidatedRoute = "/__test/validated";
    public const string JsonRoute = "/__test/json";
    public const string ThrowRoute = "/__test/throw";
    public const string ProtectedRoute = "/__test/protected";

    public const string ExceptionMessage = "Secret internal detail: db-password-123";

    public static void AddTestEndpoints(this IServiceCollection services, TestRequestRecorder recorder)
    {
        services.AddSingleton(recorder);
        services.AddMediatR(configuration => configuration.RegisterServicesFromAssemblyContaining<TestCommand>());
        services.AddScoped<IValidator<TestCommand>, TestCommandValidator>();
        services.AddSingleton<IStartupFilter, StartupFilter>();
    }

    private sealed class StartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            // The application pipeline runs first, so its error handling wraps these endpoints.
            next(app);
            app.UseRouting();
            // These routes are matched only here, so they need their own authorization step.
            app.UseAuthorization();
            app.UseEndpoints(Map);
        };

        private static void Map(IEndpointRouteBuilder endpoints)
        {
            // The API requires authentication by default, so the anonymous ones opt out like any other endpoint.
            endpoints.MapPost(ValidatedRoute, async (TestCommand command, ISender sender, CancellationToken ct) =>
                {
                    await sender.Send(command, ct);
                    return Results.NoContent();
                })
                .AllowAnonymous();
            endpoints.MapPost(JsonRoute, (TestBody body) => Results.Ok(body)).AllowAnonymous();
            endpoints.MapGet(ThrowRoute, IResult () => throw new InvalidOperationException(ExceptionMessage))
                .AllowAnonymous();

            // Deliberately says nothing about authorization.
            endpoints.MapGet(ProtectedRoute, () => Results.NoContent());
        }
    }
}

public sealed record TestBody(string? Value);

public sealed record TestCommand(string? Name, int Quantity) : IRequest;

public sealed class TestCommandValidator : AbstractValidator<TestCommand>
{
    public TestCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty();
        RuleFor(command => command.Quantity).GreaterThan(0);
    }
}

public sealed class TestCommandHandler(TestRequestRecorder recorder) : IRequestHandler<TestCommand>
{
    public Task Handle(TestCommand request, CancellationToken cancellationToken)
    {
        recorder.Record(request);
        return Task.CompletedTask;
    }
}

/// <summary>Records the commands that reached the handler.</summary>
public sealed class TestRequestRecorder
{
    private readonly List<TestCommand> _handled = [];

    public IReadOnlyList<TestCommand> Handled => _handled;

    public void Record(TestCommand command) => _handled.Add(command);
}
