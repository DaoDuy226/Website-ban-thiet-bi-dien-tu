using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ElectronicsStore.Api.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ElectronicsStore.Api.Tests;

[ApiController]
[Route("test-errors")]
public sealed class ErrorProbeController : ControllerBase
{
    public sealed class Address
    {
        [Required(ErrorMessage = "Thiếu số điện thoại.")]
        public string? Phone { get; set; }
    }

    public sealed class Body
    {
        public int Quantity { get; set; }
        public Address ShippingAddress { get; set; } = new();
    }

    [HttpGet("crash")]
    public IActionResult Crash() => throw new InvalidOperationException("chi-tiet-bi-mat");

    [HttpPost("body")]
    public IActionResult Post(Body request) => Ok(request);
}

public sealed class ApiErrorResponseTests
{
    private const string Origin = "http://localhost:5173";

    private static async Task<(WebApplication App, HttpClient Client)> StartAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Cors:AllowedOrigins:0"] = Origin });
        builder.Services.AddFrontendCors(builder.Configuration);
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(ErrorProbeController).Assembly)
            .AddValidationProblemResponse();
        builder.Services.AddApiErrorHandling();

        var app = builder.Build();
        app.UseApiErrorHandling();
        app.UseCors(ServiceCollectionExtensions.FrontendCorsPolicy);
        app.MapControllers();
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        var client = new HttpClient { BaseAddress = new Uri(address) };
        client.DefaultRequestHeaders.Add("Origin", Origin);
        return (app, client);
    }

    private static async Task<JsonElement> ReadProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        // Thiếu header CORS thì trình duyệt không cho front-end đọc nội dung lỗi
        Assert.Equal(Origin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(code, problem.GetProperty("code").GetString());
        Assert.Equal((int)status, problem.GetProperty("status").GetInt32());
        Assert.Equal(problem.GetProperty("detail").GetString(), problem.GetProperty("message").GetString());
        return problem;
    }

    [Fact]
    public async Task UnhandledExceptionReturnsProblemWithoutDetails()
    {
        var (app, client) = await StartAsync();
        await using var _ = app;
        using var response = await client.GetAsync("/test-errors/crash");
        await ReadProblemAsync(response, HttpStatusCode.InternalServerError, "INTERNAL_ERROR");
        Assert.DoesNotContain("chi-tiet-bi-mat", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task UnknownPathWrongMethodAndWrongContentTypeReturnProblem()
    {
        var (app, client) = await StartAsync();
        await using var _ = app;

        using var notFound = await client.GetAsync("/khong-co");
        await ReadProblemAsync(notFound, HttpStatusCode.NotFound, "NOT_FOUND");
        using var wrongMethod = await client.DeleteAsync("/test-errors/crash");
        await ReadProblemAsync(wrongMethod, HttpStatusCode.MethodNotAllowed, "METHOD_NOT_ALLOWED");
        using var wrongType = await client.PostAsync("/test-errors/body", new StringContent("x", Encoding.UTF8, "text/plain"));
        await ReadProblemAsync(wrongType, HttpStatusCode.UnsupportedMediaType, "UNSUPPORTED_MEDIA_TYPE");
    }

    [Theory]
    [InlineData("{\"quantity\":\"abc\"}", "quantity")]
    [InlineData("{ hong", "")]
    [InlineData("", "")]
    public async Task UnreadableJsonDoesNotLeakDotNetDetails(string json, string field)
    {
        var (app, client) = await StartAsync();
        await using var _ = app;
        using var response = await client.PostAsync("/test-errors/body", new StringContent(json, Encoding.UTF8, "application/json"));
        var problem = await ReadProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_ERROR");

        var error = Assert.Single(problem.GetProperty("errors").EnumerateObject());
        Assert.Equal(field, error.Name);
        Assert.Equal("Dữ liệu gửi lên không đúng định dạng.", Assert.Single(error.Value.EnumerateArray()).GetString());
    }

    [Fact]
    public async Task NestedFieldNamesAreCamelCase()
    {
        var (app, client) = await StartAsync();
        await using var _ = app;
        using var response = await client.PostAsJsonAsync("/test-errors/body", new { quantity = 1, shippingAddress = new { } });
        var problem = await ReadProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        Assert.Equal("shippingAddress.phone", Assert.Single(problem.GetProperty("errors").EnumerateObject()).Name);
    }
}
