using System.Net;
using System.Security.Claims;
using ExpenseTracker.API.Helpers;
using Microsoft.AspNetCore.Http;

namespace ExpenseTracker.UnitTests.API.Helpers;

public class RateLimitPartitionsTests
{
    [Fact]
    public void ByClientIp_WithRemoteIp_ReturnsIpPartition()
    {
        // Arrange
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.10");

        // Act
        var partition = RateLimitPartitions.ByClientIp(context);

        // Assert
        partition.Should().Be("ip:203.0.113.10");
    }

    [Fact]
    public void ByClientIp_WithoutRemoteIp_ReturnsUnknownPartition()
    {
        // Arrange
        var context = new DefaultHttpContext();

        // Act
        var partition = RateLimitPartitions.ByClientIp(context);

        // Assert
        partition.Should().Be("ip:unknown");
    }

    [Fact]
    public void ByUserOrClientIp_WithAuthenticatedUser_ReturnsUserPartition()
    {
        // Arrange
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.10");
        context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "7")], "Bearer"));

        // Act
        var partition = RateLimitPartitions.ByUserOrClientIp(context);

        // Assert
        partition.Should().Be("user:7");
    }

    [Fact]
    public void ByUserOrClientIp_WithUnauthenticatedIdentity_ReturnsIpPartition()
    {
        // Arrange
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.10");
        context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "7")]));

        // Act
        var partition = RateLimitPartitions.ByUserOrClientIp(context);

        // Assert
        partition.Should().Be("ip:203.0.113.10");
    }
}
