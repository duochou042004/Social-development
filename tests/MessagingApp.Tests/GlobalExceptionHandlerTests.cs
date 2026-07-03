using System.Text.Json;
using MessagingApp.Api.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MessagingApp.Tests;

public class GlobalExceptionHandlerTests
{
    private sealed class StubHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "MessagingApp.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static async Task<(int Status, JsonElement Body)> HandleAsync(string environmentName)
    {
        var handler = new GlobalExceptionHandler(
            new StubHostEnvironment { EnvironmentName = environmentName },
            NullLogger<GlobalExceptionHandler>.Instance);

        var ctx = new DefaultHttpContext();
        ctx.Request.Path = "/api/boom";
        ctx.Response.Body = new MemoryStream();

        var handled = await handler.TryHandleAsync(ctx, new InvalidOperationException("kaboom"), default);
        Assert.True(handled);

        ctx.Response.Body.Seek(0, SeekOrigin.Begin);
        using var reader = new StreamReader(ctx.Response.Body);
        var json = await reader.ReadToEndAsync();
        return (ctx.Response.StatusCode, JsonDocument.Parse(json).RootElement);
    }

    [Fact]
    public async Task Returns500ProblemDetails_WithTraceId()
    {
        var (status, body) = await HandleAsync(Environments.Production);

        Assert.Equal(500, status);
        Assert.Equal(500, body.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("title").GetString()));
        Assert.True(body.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task Production_DoesNotLeakExceptionMessage()
    {
        var (_, body) = await HandleAsync(Environments.Production);

        // No "detail" property, or an empty one — never the raw exception text.
        var hasDetail = body.TryGetProperty("detail", out var detail)
            && detail.ValueKind == JsonValueKind.String
            && !string.IsNullOrEmpty(detail.GetString());
        Assert.False(hasDetail);
    }

    [Fact]
    public async Task Development_IncludesExceptionMessageForDebugging()
    {
        var (_, body) = await HandleAsync(Environments.Development);

        Assert.Equal("kaboom", body.GetProperty("detail").GetString());
    }
}
