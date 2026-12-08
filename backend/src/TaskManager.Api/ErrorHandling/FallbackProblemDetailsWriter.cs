using System.Text.Json;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;

namespace TaskManager.Api.ErrorHandling;

/// <summary>
/// The framework writer declines when the request's Accept header excludes JSON, which would leave the error
/// response without a body. This writer keeps the contract by writing ProblemDetails regardless.
/// </summary>
internal sealed class FallbackProblemDetailsWriter(
    IOptions<ProblemDetailsOptions> problemOptions,
    IOptions<JsonOptions> jsonOptions)
    : IProblemDetailsWriter
{
    public bool CanWrite(ProblemDetailsContext context) => true;

    public async ValueTask WriteAsync(ProblemDetailsContext context)
    {
        problemOptions.Value.CustomizeProblemDetails?.Invoke(context);

        // Serialize by runtime type so that members of derived types, such as validation errors, are kept.
        await context.HttpContext.Response.WriteAsJsonAsync(
            context.ProblemDetails,
            context.ProblemDetails.GetType(),
            (JsonSerializerOptions)jsonOptions.Value.SerializerOptions,
            contentType: "application/problem+json",
            context.HttpContext.RequestAborted);
    }
}
