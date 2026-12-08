using System.Net;
using System.Net.Http.Json;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

public class ApiFactoryTests(SqlServerContainerFixture sqlServer)
{
    [Fact]
    public async Task Api_boots_and_serves_the_test_endpoints()
    {
        await using var factory = new ApiFactory(sqlServer.ConnectionString);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            TestEndpoints.ValidatedRoute,
            new TestCommand("name", 1),
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        factory.Recorder.Handled.ShouldHaveSingleItem();
    }
}
