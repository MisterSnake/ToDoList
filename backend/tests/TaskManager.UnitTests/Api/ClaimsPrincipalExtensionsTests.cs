using System.Security.Claims;
using TaskManager.Api.Authentication;

namespace TaskManager.UnitTests.Api;

public class ClaimsPrincipalExtensionsTests
{
    [Fact]
    public void The_user_id_is_the_sub_claim()
    {
        var userId = Guid.NewGuid();

        Principal(new Claim("sub", userId.ToString())).GetUserId().ShouldBe(userId);
    }

    [Fact]
    public void A_missing_sub_claim_throws() =>
        Should.Throw<InvalidOperationException>(() => Principal().GetUserId());

    [Theory]
    [InlineData("")]
    [InlineData("not-a-guid")]
    public void A_malformed_sub_claim_throws(string value) =>
        Should.Throw<InvalidOperationException>(() => Principal(new Claim("sub", value)).GetUserId());

    private static ClaimsPrincipal Principal(params Claim[] claims) => new(new ClaimsIdentity(claims, "test"));
}
