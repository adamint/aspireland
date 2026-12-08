using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using MetroOps.Contracts;
using MetroOps.PassengerApi;
using MetroOps.PublicApi;
using MetroOps.ServiceDefaults;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace MetroOps.Runtime.Tests;

public sealed class PublicApiRouteTests
{
    [Fact]
    public async Task PassengerWorldRouteForwardsToInformationAndReturnsItsSnapshot()
    {
        var forwarded = 0;
        var expected = new WorldSnapshot(
            new WorldState
            {
                ScenarioId = "scenario-1",
                Generation = 3,
                Version = 8,
                Paused = true
            },
            new NetworkDefinition([], [], []),
            Stale: true,
            Warning: "Live projections are stale.");
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddHttpClient("domain")
            .ConfigurePrimaryHttpMessageHandler(() => new TestHandler((request, _) =>
            {
                forwarded++;
                Assert.Equal(HttpMethod.Get, request.Method);
                Assert.Equal("information", request.RequestUri?.Host);
                Assert.Equal("/world", request.RequestUri?.AbsolutePath);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(expected, options: Wire.Json)
                });
            }));
        builder.Services.AddSingleton<ServiceClients>();
        await using var app = builder.Build();
        PassengerRoutes.Map(app);
        await app.StartAsync();
        using var client = app.GetTestClient();

        using var response = await client.GetAsync("/api/world");
        var result = await response.Content.ReadFromJsonAsync<WorldSnapshot>(Wire.Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, forwarded);
        Assert.NotNull(result);
        Assert.Equal(
            JsonSerializer.Serialize(expected, Wire.Json),
            JsonSerializer.Serialize(result, Wire.Json));
    }

    [Fact]
    public async Task AnalyticsRouteForwardsToAnalyticsServiceAndReturnsItsResponse()
    {
        var forwarded = 0;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddHttpClient("domain")
            .ConfigurePrimaryHttpMessageHandler(() => new TestHandler((request, _) =>
            {
                forwarded++;
                Assert.Equal("analytics", request.RequestUri?.Host);
                Assert.Equal("/analytics", request.RequestUri?.AbsolutePath);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """{"source":"analytics","count":12}""",
                        Encoding.UTF8,
                        "application/json")
                });
            }));
        builder.Services.AddSingleton<ServiceClients>();
        await using var app = builder.Build();
        PublicApiRoutes.Map(app);
        await app.StartAsync();
        using var client = app.GetTestClient();

        using var response = await client.GetAsync("/api/analytics");
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, forwarded);
        Assert.Equal("analytics", result.GetProperty("source").GetString());
        Assert.Equal(12, result.GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task JourneysRouteForwardsRequestToPlannerAndReturnsItsResponse()
    {
        var forwarded = 0;
        var departureTime = new DateTimeOffset(2026, 1, 1, 12, 30, 0, TimeSpan.Zero);
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddHttpClient("domain")
            .ConfigurePrimaryHttpMessageHandler(() => new TestHandler(async (request, _) =>
            {
                forwarded++;
                Assert.Equal(HttpMethod.Post, request.Method);
                Assert.Equal("planner", request.RequestUri?.Host);
                Assert.Equal("/journeys", request.RequestUri?.AbsolutePath);

                var body = await request.Content!.ReadFromJsonAsync<JourneyRequest>();
                Assert.Equal(new JourneyRequest("Central Station", "Airport", true, departureTime), body);

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """{"scenarioId":"scenario-1","generation":1,"version":2,"asOf":"2026-01-01T12:30:00Z","request":{"origin":"Central Station","destination":"Airport","accessible":true,"departureTime":"2026-01-01T12:30:00+00:00"},"options":[]}""",
                        Encoding.UTF8,
                        "application/json")
                };
            }));
        builder.Services.AddSingleton<ServiceClients>();
        await using var app = builder.Build();
        PublicApiRoutes.Map(app);
        await app.StartAsync();
        using var client = app.GetTestClient();

        using var response = await client.PostAsJsonAsync(
            "/api/journeys",
            new JourneyRequest("Central Station", "Airport", true, departureTime));
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, forwarded);
        Assert.Equal("scenario-1", result.GetProperty("scenarioId").GetString());
        Assert.Equal("Airport", result.GetProperty("request").GetProperty("destination").GetString());
    }

    [Fact]
    public async Task StationArrivalsRouteEscapesStationIdAndReturnsItsResponse()
    {
        var forwarded = 0;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddHttpClient("domain")
            .ConfigurePrimaryHttpMessageHandler(() => new TestHandler((request, _) =>
            {
                forwarded++;
                Assert.Equal(HttpMethod.Get, request.Method);
                Assert.Equal("information", request.RequestUri?.Host);
                Assert.Equal("/stations/Central%20Station/arrivals", request.RequestUri?.AbsolutePath);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """{"stationId":"central","scenarioId":"scenario-1","generation":1,"asOf":"2026-01-01T12:30:00Z","updatedAt":"2026-01-01T12:30:00Z","stale":false,"arrivals":[],"restrictions":[]}""",
                        Encoding.UTF8,
                        "application/json")
                });
            }));
        builder.Services.AddSingleton<ServiceClients>();
        await using var app = builder.Build();
        PublicApiRoutes.Map(app);
        await app.StartAsync();
        using var client = app.GetTestClient();

        using var response = await client.GetAsync("/api/stations/Central%20Station/arrivals");
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, forwarded);
        Assert.Equal("central", result.GetProperty("stationId").GetString());
    }

    private sealed class TestHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }
}
