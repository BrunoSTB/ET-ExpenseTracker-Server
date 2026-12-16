using ExpenseTracker.API.Options;
using ExpenseTracker.UnitTests.TestHelpers;
using Microsoft.Extensions.Configuration;

namespace ExpenseTracker.UnitTests.API.Options;

public class DatabaseOptionsTests
{
    private const string ValidConnectionString = "Host=localhost;Database=ExpenseTracker;Username=app;Password=secret;";

    [Fact]
    public void Load_WithConnectionStringsSection_UsesIt()
    {
        // Arrange
        var configuration = BuildConfiguration(new() { ["ConnectionStrings:DefaultConnection"] = "Host=primary" });
        var options = new DatabaseOptions();

        // Act
        options.Load(configuration);

        // Assert
        options.ConnectionString.Should().Be("Host=primary");
    }

    [Fact]
    public void Load_WithNothingConfigured_LeavesConnectionStringEmpty()
    {
        // Arrange
        var configuration = BuildConfiguration(new());
        var options = new DatabaseOptions();

        // Act
        options.Load(configuration);

        // Assert
        options.ConnectionString.Should().BeEmpty();
    }

    [Fact]
    public void Load_WithMigrateOnStartupUnset_DefaultsToTrue()
    {
        // Arrange
        var configuration = BuildConfiguration(new());
        var options = new DatabaseOptions();

        // Act
        options.Load(configuration);

        // Assert
        options.MigrateOnStartup.Should().BeTrue();
    }

    [Theory]
    [InlineData("false", false)]
    [InlineData("true", true)]
    public void Load_WithMigrateOnStartupConfigured_UsesIt(string value, bool expected)
    {
        // Arrange
        var configuration = BuildConfiguration(new() { ["Database:MigrateOnStartup"] = value });
        var options = new DatabaseOptions();

        // Act
        options.Load(configuration);

        // Assert
        options.MigrateOnStartup.Should().Be(expected);
    }

    [Fact]
    public void Validate_WithValidConnectionString_ReturnsNoErrors()
    {
        // Arrange
        var options = new DatabaseOptions { ConnectionString = ValidConnectionString };

        // Act
        var results = ModelValidation.Validate(options);

        // Assert
        results.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_WithMissingConnectionString_ReturnsRequiredError(string connectionString)
    {
        // Arrange
        var options = new DatabaseOptions { ConnectionString = connectionString };

        // Act
        var results = ModelValidation.Validate(options);

        // Assert
        results.Should().ContainSingle().Which.ErrorMessage.Should().Contain("ConnectionStrings__DefaultConnection");
    }

    [Theory]
    [InlineData("not a connection string")]
    [InlineData("Unknown=value")]
    [InlineData("Database=ExpenseTracker;Username=app")]
    public void Validate_WithInvalidConnectionString_ReturnsErrorWithoutLeakingValue(string connectionString)
    {
        // Arrange
        var options = new DatabaseOptions { ConnectionString = connectionString };

        // Act
        var results = ModelValidation.Validate(options);

        // Assert
        var error = results.Should().ContainSingle().Which;
        error.MemberNames.Should().Equal(nameof(DatabaseOptions.ConnectionString));
        error.ErrorMessage.Should().NotContain(connectionString);
    }

    [Fact]
    public void Validate_WithExistingRootCertificate_ReturnsNoErrors()
    {
        // Arrange
        var certificatePath = Path.GetTempFileName();
        var options = new DatabaseOptions
        {
            ConnectionString = $"{ValidConnectionString}SSL Mode=VerifyFull;Root Certificate={certificatePath}"
        };

        // Act
        var results = ModelValidation.Validate(options);

        // Assert
        File.Delete(certificatePath);
        results.Should().BeEmpty();
    }

    [Fact]
    public void Validate_WithMissingRootCertificate_ReturnsErrorNamingThePath()
    {
        // Arrange
        var certificatePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.crt");
        var options = new DatabaseOptions
        {
            ConnectionString = $"{ValidConnectionString}SSL Mode=VerifyFull;Root Certificate={certificatePath}"
        };

        // Act
        var results = ModelValidation.Validate(options);

        // Assert
        var error = results.Should().ContainSingle().Which;
        error.MemberNames.Should().Equal(nameof(DatabaseOptions.ConnectionString));
        error.ErrorMessage.Should().Contain(certificatePath).And.NotContain("secret");
    }

    private static IConfiguration BuildConfiguration(Dictionary<string, string?> values)
    {
        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }
}
