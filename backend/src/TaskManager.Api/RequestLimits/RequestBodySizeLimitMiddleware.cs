using Microsoft.AspNetCore.Http.Metadata;

namespace TaskManager.Api.RequestLimits;

/// <summary>
/// Rejects a body whose declared length is over the endpoint's <see cref="IRequestSizeLimitMetadata"/> before it
/// is read. This is not an endpoint filter, because filters run after the body has been bound. The server
/// enforces the same metadata while reading, which covers bodies that declare no length; this check also holds
/// under hosts that do not, such as the in-memory test server.
/// </summary>
public sealed class RequestBodySizeLimitMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        var limit = context.GetEndpoint()?.Metadata.GetMetadata<IRequestSizeLimitMetadata>()?.MaxRequestBodySize;

        if (context.Request.ContentLength > limit)
        {
            // The status code pages middleware adds the ProblemDetails body.
            context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            return Task.CompletedTask;
        }

        return next(context);
    }
}
