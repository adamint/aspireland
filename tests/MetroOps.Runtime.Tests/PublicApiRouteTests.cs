using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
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
    public async Task AnalyticsRouteForwardsToAnalyticsServiceAndReturnsItsResponse()
    {
        var forwarded = 0;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddHttpClient("domain")
            .ConfigurePrimaryHttpMessageHandler(() => new AnalyticsHandler((request, _) =>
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

    private sealed class AnalyticsHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }
}
