using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using TaskManager.Api.RateLimiting;
using TaskManager.Application.Users.GetCurrent;
using TaskManager.Application.Users.Login;
using TaskManager.Application.Users.Register;

namespace TaskManager.Api.Endpoints;

public static class AuthEndpoints
{
    /// <summary>Far more than the largest valid request needs.</summary>
    private const long MaxRequestBodySize = 4 * 1024;

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/auth")
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBodySize))
            .RequireRateLimiting(AuthRateLimiting.PolicyName);

        // 202 with no body for new and existing emails alike: the response must not reveal which it was.
        group.MapPost("/register", async (RegisterUserCommand command, ISender sender, CancellationToken ct) =>
            {
                await sender.Send(command, ct);
                return Results.Accepted();
            })
            .AllowAnonymous();

        group.MapPost("/login", async (LoginQuery query, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(query, ct)))
            .AllowAnonymous();

        group.MapGet("/me", async (ClaimsPrincipal principal, ISender sender, CancellationToken ct) =>
            {
                var user = Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId)
                    ? await sender.Send(new GetCurrentUserQuery(userId), ct)
                    : null;

                // A valid token for an account that no longer exists identifies nobody.
                return user is null ? Results.Unauthorized() : Results.Ok(user);
            })
            .RequireAuthorization();

        return endpoints;
    }
}
