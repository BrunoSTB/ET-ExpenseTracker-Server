using ExpenseTracker.API.Options;
using ExpenseTracker.UnitTests.TestHelpers;
using Microsoft.Extensions.Configuration;

namespace ExpenseTracker.UnitTests.API.Options;

public class RateLimitOptionsTests
{
    [Fact]
    public void Load_WithoutVariables_KeepsDefaults()
    {
        // Arrange
        var configuration = new ConfigurationBuilder().Build();
        var options = new RateLimitOptions();

        // Act
        options.Load(configuration);

        // Assert
        options.AuthPermitLimit.Should().Be(10);
        options.AuthWindow.Should().Be(TimeSpan.FromMinutes(1));
        options.GlobalPermitLimit.Should().Be(120);
        options.GlobalWindow.Should().Be(TimeSpan.FromMinutes(1));
        ModelValidation.Validate(options).Should().BeEmpty();
    }

    [Fact]
    public void Load_WithVariables_ReadsThem()
    {
        // Arrange
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimit:AuthPermitLimit"] = "5",
                ["RateLimit:AuthWindowSeconds"] = "30",
                ["RateLimit:GlobalPermitLimit"] = "200",
                ["RateLimit:GlobalWindowSeconds"] = "120"
            })
            .Build();
        var options = new RateLimitOptions();

        // Act
        options.Load(configuration);

        // Assert
        options.AuthPermitLimit.Should().Be(5);
        options.AuthWindowSeconds.Should().Be(30);
        options.GlobalPermitLimit.Should().Be(200);
        options.GlobalWindowSeconds.Should().Be(120);
    }

    [Theory]
    [InlineData("AuthPermitLimit", "abc")]
    [InlineData("AuthPermitLimit", "0")]
    [InlineData("AuthWindowSeconds", "-1")]
    [InlineData("AuthWindowSeconds", "86401")]
    [InlineData("GlobalPermitLimit", "")]
    [InlineData("GlobalWindowSeconds", "1.5")]
    public void Validate_WithInvalidValue_ReturnsErrorNamingVariable(string key, string value)
    {
        // Arrange
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["RateLimit:" + key] = value })
            .Build();
        var options = new RateLimitOptions();
        options.Load(configuration);

        // Act
        var results = ModelValidation.Validate(options);

        // Assert
        results.Should().ContainSingle()
            .Which.ErrorMessage.Should().Contain("RateLimit__" + key);
    }
}
