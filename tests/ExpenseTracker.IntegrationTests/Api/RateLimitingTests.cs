using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ExpenseTracker.Domain.Models;
using ExpenseTracker.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace ExpenseTracker.IntegrationTests.Api;

public class RateLimitingTests : IAsyncDisposable
{
    private const int AuthPermitLimit = 3;
    private const int AuthWindowSeconds = 60;
    private const int GlobalPermitLimit = 6;
    private const string ProblemJson = "application/problem+json";
    private const string ClientIp = "203.0.113.10";
    private const string OtherClientIp = "203.0.113.20";

    private readonly CustomWebApplicationFactory _factory = new(new Dictionary<string, string>
    {
        ["RateLimit:AuthPermitLimit"] = AuthPermitLimit.ToString(),
        ["RateLimit:AuthWindowSeconds"] = AuthWindowSeconds.ToString(),
        ["RateLimit:GlobalPermitLimit"] = GlobalPermitLimit.ToString(),
        ["RateLimit:GlobalWindowSeconds"] = "60"
    });
    private readonly HttpClient _client;

    public RateLimitingTests()
    {
        _client = _factory.CreateApiClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Login_BeyondAuthPermitLimit_ReturnsTooManyRequestsProblem()
    {
        // Arrange
        var allowed = await SendTimes(AuthPermitLimit, () => Login(ClientIp));

        // Act
        var response = await Send(Login(ClientIp));

        // Assert
        allowed.Should().AllSatisfy(status => status.Should().Be(HttpStatusCode.Unauthorized));
        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        response.Content.Headers.ContentType!.MediaType.Should().Be(ProblemJson);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);
        problem!.Status.Should().Be(429);
        problem.Title.Should().Be("Too many requests.");
    }

    [Fact]
    public async Task Login_WhenRejected_SetsRetryAfterWithinWindow()
    {
        // Arrange
        await SendTimes(AuthPermitLimit, () => Login(ClientIp));

        // Act
        var response = await Send(Login(ClientIp));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter!.Delta.Should().NotBeNull();
        response.Headers.RetryAfter.Delta!.Value.TotalSeconds.Should().BeInRange(1, AuthWindowSeconds);
    }

    [Fact]
    public async Task Login_FromAnotherClientIp_IsNotLimited()
    {
        // Arrange
        await SendTimes(AuthPermitLimit + 1, () => Login(ClientIp));

        // Act
        var response = await Send(Login(OtherClientIp));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_WithSpoofedLeftmostForwardedFor_IsStillLimited()
    {
        // Arrange
        var attempt = 0;
        await SendTimes(AuthPermitLimit, () => Login($"198.51.100.{++attempt}, {ClientIp}"));

        // Act
        var response = await Send(Login($"198.51.100.200, {ClientIp}"));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Register_AfterLoginLimitReached_ReturnsTooManyRequests()
    {
        // Arrange
        await SendTimes(AuthPermitLimit, () => Login(ClientIp));

        // Act
        var response = await Send(Register(ClientIp));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Preferences_BeyondAuthPermitLimit_IsNotLimited()
    {
        // Arrange
        var token = TokenFor(1);

        // Act
        var statuses = await SendTimes(GlobalPermitLimit, () => Preferences(ClientIp, token));

        // Assert
        statuses.Should().AllSatisfy(status => status.Should().Be(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Preferences_BeyondGlobalPermitLimit_ReturnsTooManyRequestsProblem()
    {
        // Arrange
        var token = TokenFor(1);
        await SendTimes(GlobalPermitLimit, () => Preferences(ClientIp, token));

        // Act
        var response = await Send(Preferences(ClientIp, token));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        response.Content.Headers.ContentType!.MediaType.Should().Be(ProblemJson);
        response.Headers.RetryAfter!.Delta.Should().NotBeNull();
    }

    [Fact]
    public async Task Preferences_FromOtherUserOnSameIp_IsNotLimited()
    {
        // Arrange
        await SendTimes(GlobalPermitLimit, () => Preferences(ClientIp, TokenFor(1)));

        // Act
        var response = await Send(Preferences(ClientIp, TokenFor(2)));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Preferences_FromSameUserOnAnotherIp_IsStillLimited()
    {
        // Arrange
        var token = TokenFor(1);
        await SendTimes(GlobalPermitLimit, () => Preferences(ClientIp, token));

        // Act
        var response = await Send(Preferences(OtherClientIp, token));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Preferences_WithoutToken_IsLimitedByClientIp()
    {
        // Arrange
        await SendTimes(GlobalPermitLimit, () => Preferences(ClientIp, token: null));

        // Act
        var limited = await Send(Preferences(ClientIp, token: null));
        var otherIp = await Send(Preferences(OtherClientIp, token: null));

        // Assert
        limited.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        otherIp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private string TokenFor(long userId)
    {
        return TestTokens.For(_factory, new User("user" + userId) { Id = userId });
    }

    private static HttpRequestMessage Login(string forwardedFor)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/User/Login")
        {
            Content = JsonContent.Create(new { username = "bruno", password = "wrong-password" })
        };
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        return request;
    }

    private static HttpRequestMessage Register(string forwardedFor)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/User/Register")
        {
            Content = JsonContent.Create(new { username = "bruno", password = "a-password", email = "bruno@example.com" })
        };
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        return request;
    }

    private static HttpRequestMessage Preferences(string forwardedFor, string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/User/Preferences");
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        if (token != null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        return request;
    }

    private async Task<HttpResponseMessage> Send(HttpRequestMessage request)
    {
        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<List<HttpStatusCode>> SendTimes(int count, Func<HttpRequestMessage> createRequest)
    {
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < count; i++)
        {
            using var response = await Send(createRequest());
            statuses.Add(response.StatusCode);
        }
        return statuses;
    }
}
