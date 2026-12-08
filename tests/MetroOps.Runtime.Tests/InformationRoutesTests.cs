using System.Net;
using System.Text.Json;
using MetroOps.Information;
using MetroOps.ServiceDefaults;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace MetroOps.Runtime.Tests;

public sealed class InformationRoutesTests
{
    [Theory]
    [InlineData("/world", "Passenger information is awaiting its first consistent projection.")]
    [InlineData("/stations/airport/arrivals", "Arrival predictions are unavailable.")]
    public async Task RoutesReturnUnavailableUntilFirstProjection(string path, string expectedError)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddHttpClient();
        builder.Services.AddSingleton<ServiceClients>();
        builder.Services.AddSingleton<InformationProjection>();
        await using var app = builder.Build();
        InformationRoutes.Map(app);
        await app.StartAsync();
        using var client = app.GetTestClient();

        using var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(expectedError, body.RootElement.GetProperty("error").GetString());
    }
}
