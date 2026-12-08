using System.Security.Cryptography;
using Bogus;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using TaskManager.Infrastructure.Security;
using TaskManager.UnitTests.Application.Users;

namespace TaskManager.UnitTests.Infrastructure;

public class JwtAccessTokenIssuerTests
{
    // Not a whole second, because a token only carries whole seconds.
    private static readonly DateTimeOffset Now = new DateTimeOffset(2026, 11, 28, 10, 15, 30, TimeSpan.Zero)
        .AddMilliseconds(750);

    private readonly JwtOptions _options = new()
    {
        SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        Issuer = "test-issuer",
        Audience = "test-audience",
    };

    private readonly Guid _userId = Guid.CreateVersion7();
    private readonly string _displayName = new Faker().Name.FullName();

    [Fact]
    public void The_token_identifies_the_user_with_the_sub_and_name_claims()
    {
        var token = Read(Issue().Value);

        token.Subject.ShouldBe(_userId.ToString());
        token.GetClaim("name").Value.ShouldBe(_displayName);
    }

    [Fact]
    public void The_token_carries_the_configured_issuer_and_audience()
    {
        var token = Read(Issue().Value);

        token.Issuer.ShouldBe("test-issuer");
        token.Audiences.ShouldBe(["test-audience"]);
    }

    [Fact]
    public void The_token_expires_60_minutes_after_issue_and_expiresAt_matches()
    {
        var issuedAt = new DateTimeOffset(2026, 11, 28, 10, 15, 30, TimeSpan.Zero);

        var accessToken = Issue();

        var token = Read(accessToken.Value);
        token.IssuedAt.ShouldBe(issuedAt.UtcDateTime);
        token.ValidTo.ShouldBe(issuedAt.AddMinutes(60).UtcDateTime);
        accessToken.ExpiresAt.ShouldBe(issuedAt.AddMinutes(60));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_token_is_signed_with_HS256_and_the_configured_key(bool sameKey)
    {
        var key = sameKey ? Convert.FromBase64String(_options.SigningKey) : RandomNumberGenerator.GetBytes(32);

        var token = Issue().Value;
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            IssuerSigningKey = new SymmetricSecurityKey(key),
            ValidIssuer = _options.Issuer,
            ValidAudience = _options.Audience,
            ValidateLifetime = false,
        });

        Read(token).Alg.ShouldBe("HS256");
        result.IsValid.ShouldBe(sameKey);
    }

    private TaskManager.Application.Abstractions.Security.AccessToken Issue() =>
        new JwtAccessTokenIssuer(Options.Create(_options), new FixedTimeProvider(Now))
            .Issue(_userId, _displayName);

    private static JsonWebToken Read(string token) => new JsonWebTokenHandler().ReadJsonWebToken(token);
}
