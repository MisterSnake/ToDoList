using Microsoft.AspNetCore.WebUtilities;

namespace TaskManager.Api.ErrorHandling;

/// <summary>The API error contract: every 4xx and 5xx response is an RFC 9457 ProblemDetails document.</summary>
public static class ErrorHandlingExtensions
{
    public static IServiceCollection AddErrorHandling(this IServiceCollection services)
    {
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var problem = context.ProblemDetails;
            problem.Status ??= context.HttpContext.Response.StatusCode;
            problem.Type ??= "about:blank";
            problem.Title ??= ReasonPhrases.GetReasonPhrase(problem.Status.Value);
            problem.Extensions["traceId"] = RequestTrace.IdOf(context.HttpContext);
        });

        // Registered after the framework writer, so it is used only when that one declines to write.
        services.AddSingleton<IProblemDetailsWriter, FallbackProblemDetailsWriter>();

        // Order matters: the first handler that accepts an exception wins.
        services.AddExceptionHandler<ValidationExceptionHandler>();
        services.AddExceptionHandler<BadHttpRequestExceptionHandler>();
        services.AddExceptionHandler<InvalidCredentialsExceptionHandler>();
        services.AddExceptionHandler<TaskNotFoundExceptionHandler>();
        services.AddExceptionHandler<TaskOwnerNotFoundExceptionHandler>();
        services.AddExceptionHandler<GlobalExceptionHandler>();

        return services;
    }

    public static IApplicationBuilder UseErrorHandling(this IApplicationBuilder app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages();

        return app;
    }
}
