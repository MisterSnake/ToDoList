using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace TaskManager.Api.Authentication;

public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// The id of the authenticated user. Every token this API issues has one, so a missing or malformed claim
    /// throws instead of letting a request continue without a known user.
    /// </summary>
    public static Guid GetUserId(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId)
            ? userId
            : throw new InvalidOperationException("The access token has no valid subject claim.");
}
