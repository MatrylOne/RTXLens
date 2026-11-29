using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RTXLens.Service.Endpoints;
using RTXLens.Tests.Infrastructure;

namespace RTXLens.Tests.Service;

internal static class LinuxLocalRequestGuardTests
{
    public static async Task RunAsync(TestRunner runner)
    {
        await using var app = await StartAsync();
        var address = new Uri(app.Urls.Single());
        using var client = new HttpClient();

        await runner.RunAsync("Plain localhost GET is served", () =>
            ExpectAsync(HttpMethod.Get, address, client, "localhost", HttpStatusCode.OK));
        await runner.RunAsync("Plain localhost PUT is served", () =>
            ExpectAsync(HttpMethod.Put, address, client, "localhost", HttpStatusCode.NoContent));
        await runner.RunAsync("Loopback IPv4 and bracketed IPv6 hosts are served", async () =>
        {
            await ExpectAsync(HttpMethod.Get, address, client, "127.0.0.1", HttpStatusCode.OK);
            await ExpectAsync(HttpMethod.Get, address, client, "[::1]", HttpStatusCode.OK);
        });
        await runner.RunAsync("Requests carrying an Origin header are rejected", () =>
            ExpectAsync(HttpMethod.Get, address, client, "localhost", HttpStatusCode.Forbidden, ("Origin", "https://evil.example")));
        await runner.RunAsync("Requests with Sec-Fetch-Site are rejected", () =>
            ExpectAsync(HttpMethod.Get, address, client, "localhost", HttpStatusCode.Forbidden, ("Sec-Fetch-Site", "none")));
        await runner.RunAsync("Requests for a foreign Host are rejected", () =>
            ExpectAsync(HttpMethod.Get, address, client, "evil.example", HttpStatusCode.Forbidden));
        await runner.RunAsync("CORS preflight is rejected without an allow-origin header", async () =>
        {
            using var response = await SendAsync(HttpMethod.Options, address, client, "localhost",
                ("Origin", "https://evil.example"), ("Access-Control-Request-Method", "PUT"));
            TestAssert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            TestAssert.False(response.Headers.Contains("Access-Control-Allow-Origin"), "A rejected preflight must not grant the origin.");
        });
    }

    private static async Task<WebApplication> StartAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy.AllowAnyOrigin().WithMethods("GET", "POST", "PUT").AllowAnyHeader()));
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));

        var app = builder.Build();
        app.UseLocalClientGuard();
        app.UseCors().UseWebSockets();
        app.MapGet("/state", () => Results.Ok("ok"));
        app.MapPut("/state", () => Results.NoContent());
        await app.StartAsync();
        return app;
    }

    private static async Task ExpectAsync(HttpMethod method, Uri address, HttpClient client, string host, HttpStatusCode expected,
        params (string Name, string Value)[] headers)
    {
        using var response = await SendAsync(method, address, client, host, headers);
        TestAssert.Equal(expected, response.StatusCode);
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpMethod method, Uri address, HttpClient client, string host,
        params (string Name, string Value)[] headers)
    {
        using var request = new HttpRequestMessage(method, new Uri(address, "/state"));
        request.Headers.Host = $"{host}:{address.Port}";
        foreach (var (name, value) in headers)
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }

        return await client.SendAsync(request);
    }
}
