using System.Net;
using System.Text;
using System.Text.Json;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

/// <summary>Covers the scenarios of the user-registration specification.</summary>
public sealed class RegisterEndpointTests : IAsyncDisposable
{
    private readonly string _connectionString;
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    private readonly string _email = TestData.UniqueEmail();
    private readonly string _displayName = TestData.DisplayName();
    private readonly string _password = TestData.Password();

    public RegisterEndpointTests(SqlServerContainerFixture sqlServer)
    {
        _connectionString = sqlServer.ConnectionString;
        _factory = new ApiFactory(_connectionString);
        _client = _factory.CreateClient();
    }

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_new_email_is_accepted_and_the_account_can_log_in()
    {
        var response = await _client.RegisterAsync(_email, _displayName, _password);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await StoredAsync(_email)).ShouldHaveSingleItem().DisplayName.ShouldBe(_displayName);
        (await _client.LoginAsync(_email, _password)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_existing_email_gets_the_same_response_and_changes_nothing(bool differentCaseAndSpaces)
    {
        var first = await _client.RegisterAsync(_email, _displayName, _password);
        var original = (await StoredAsync(_email)).ShouldHaveSingleItem();
        var repeatedEmail = differentCaseAndSpaces ? $"  {_email.ToUpperInvariant()} " : _email;

        var second = await _client.RegisterAsync(repeatedEmail, "Someone Else", TestData.Password());

        first.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        second.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await second.Content.ReadAsByteArrayAsync(CancellationToken))
            .ShouldBe(await first.Content.ReadAsByteArrayAsync(CancellationToken));
        HeadersOf(second).ShouldBe(HeadersOf(first));
        (await StoredAsync(_email)).ShouldHaveSingleItem().ShouldBe(original);
    }

    [Fact]
    public async Task Concurrent_registrations_of_one_email_are_both_accepted_and_create_one_account()
    {
        var responses = await Task.WhenAll(
            _client.RegisterAsync(_email, _displayName, _password),
            _client.RegisterAsync(_email, _displayName, _password));

        responses.ShouldAllBe(response => response.StatusCode == HttpStatusCode.Accepted);
        (await StoredAsync(_email)).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task The_email_is_stored_trimmed_with_a_normalized_form_that_can_log_in()
    {
        var typed = $" {_email.ToUpperInvariant()} ";

        await _client.RegisterAsync(typed, $"  {_displayName} ", _password);

        var stored = (await StoredAsync(_email)).ShouldHaveSingleItem();
        stored.Email.ShouldBe(typed.Trim());
        stored.DisplayName.ShouldBe(_displayName);
        (await _client.LoginAsync(_email, _password)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Display_names_do_not_need_to_be_unique()
    {
        var otherEmail = TestData.UniqueEmail();
        await _client.RegisterAsync(_email, _displayName, _password);

        var response = await _client.RegisterAsync(otherEmail, _displayName, _password);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await StoredAsync(otherEmail)).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Several_invalid_fields_return_400_with_an_entry_for_each_one()
    {
        var invalidEmail = $"not-an-email-{Guid.NewGuid():N}";

        var response = await _client.RegisterAsync(invalidEmail, "", "short");

        var problem = await response.ReadProblemAsync(HttpStatusCode.BadRequest);
        problem.ErrorFields().ShouldBe(["email", "displayName", "password"], ignoreOrder: true);
        (await StoredAsync(invalidEmail)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Omitted_fields_return_400_with_an_entry_for_each_one()
    {
        using var content = new StringContent("{}", Encoding.UTF8, "application/json");

        var response = await _client.PostAsync(AuthApi.RegisterRoute, content, CancellationToken);

        var problem = await response.ReadProblemAsync(HttpStatusCode.BadRequest);
        problem.ErrorFields().ShouldBe(["email", "displayName", "password"], ignoreOrder: true);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(129)]
    public async Task A_password_of_the_wrong_length_returns_400_and_creates_no_account(int length)
    {
        var response = await _client.RegisterAsync(_email, _displayName, new string('a', length));

        (await response.ReadProblemAsync(HttpStatusCode.BadRequest)).ErrorFields().ShouldBe(["password"]);
        (await StoredAsync(_email)).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_body_over_4_KB_returns_413_and_creates_no_account()
    {
        // Valid apart from its size, which a property that the API ignores makes up.
        var body = JsonSerializer.Serialize(new
        {
            email = _email,
            displayName = _displayName,
            password = _password,
            padding = new string('x', 4096),
        });
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        var response = await _client.PostAsync(AuthApi.RegisterRoute, content, CancellationToken);

        await response.ReadProblemAsync(HttpStatusCode.RequestEntityTooLarge);
        (await StoredAsync(_email)).ShouldBeEmpty();
    }

    // An unreadable body would get 400 if it were parsed before its size was checked.
    [Fact]
    public async Task An_oversized_body_is_rejected_before_it_is_parsed()
    {
        using var content = new StringContent(new string('x', 4097), Encoding.UTF8, "application/json");

        var response = await _client.PostAsync(AuthApi.RegisterRoute, content, CancellationToken);

        await response.ReadProblemAsync(HttpStatusCode.RequestEntityTooLarge);
    }

    [Fact]
    public async Task The_stored_credential_is_a_unique_argon2id_hash_without_the_password()
    {
        var otherEmail = TestData.UniqueEmail();

        await _client.RegisterAsync(_email, _displayName, _password);
        await _client.RegisterAsync(otherEmail, _displayName, _password);

        var hash = (await StoredAsync(_email)).ShouldHaveSingleItem().PasswordHash;
        hash.ShouldStartWith("$argon2id$v=19$m=19456,t=2,p=1$");
        hash.ShouldNotContain(_password);
        (await StoredAsync(otherEmail)).ShouldHaveSingleItem().PasswordHash.ShouldNotBe(hash);
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    private Task<StoredUser[]> StoredAsync(string email) => AuthApi.StoredUsersAsync(_connectionString, email);

    private static string[] HeadersOf(HttpResponseMessage response) =>
        response.Headers.Concat(response.Content.Headers)
            .Where(header => header.Key != "Date")
            .Select(header => $"{header.Key}: {string.Join(", ", header.Value)}")
            .Order()
            .ToArray();
}
