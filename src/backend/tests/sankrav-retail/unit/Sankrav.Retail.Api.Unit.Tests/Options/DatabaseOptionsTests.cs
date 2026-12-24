using System.ComponentModel.DataAnnotations;
using Sankrav.Retail.Infrastructure.Options;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Sankrav.Retail.Api.Unit.Tests.Options;

public class DatabaseOptionsTests
{
    private static DatabaseOptions PasswordOptions(string password = "s3cret") => new()
    {
        Host = "localhost",
        Port = 5432,
        Database = "sankrav_retail_dev",
        Username = "sankrav_retail",
        Password = password,
    };

    private static DatabaseOptions EntraOptions() => new()
    {
        Host = "sankrav-retail-pg-01.postgres.database.azure.com",
        Port = 5432,
        Database = "sankrav_retail_prod",
        Username = "id-app-prod",
        UseEntraAuth = true,
    };

    [Fact]
    public void ToConnectionString_WithPasswordAuth_IncludesThePassword()
    {
        var connectionString = new NpgsqlConnectionStringBuilder(PasswordOptions().ToConnectionString());

        Assert.Equal("localhost", connectionString.Host);
        Assert.Equal(5432, connectionString.Port);
        Assert.Equal("sankrav_retail_dev", connectionString.Database);
        Assert.Equal("sankrav_retail", connectionString.Username);
        Assert.Equal("s3cret", connectionString.Password);
        Assert.Equal(SslMode.Prefer, connectionString.SslMode);
    }

    [Fact]
    public void ToConnectionString_WithEntraAuth_OmitsThePasswordAndVerifiesTheServerCertificate()
    {
        var connectionString = new NpgsqlConnectionStringBuilder(EntraOptions().ToConnectionString());

        Assert.Null(connectionString.Password);
        Assert.Equal(SslMode.VerifyFull, connectionString.SslMode);
        Assert.Equal("id-app-prod", connectionString.Username);
    }

    [Fact]
    public void ToConnectionString_WithEntraAuth_IgnoresAnyConfiguredPassword()
    {
        var options = new DatabaseOptions
        {
            Host = "sankrav-retail-pg-01.postgres.database.azure.com",
            Database = "sankrav_retail_prod",
            Username = "id-app-prod",
            UseEntraAuth = true,
            Password = "left-over-from-the-password-era",
        };

        var connectionString = new NpgsqlConnectionStringBuilder(options.ToConnectionString());

        Assert.Null(connectionString.Password);
    }

    [Theory]
    [InlineData("pass;word")]
    [InlineData("pass=word")]
    [InlineData("pass'word")]
    public void ToConnectionString_EscapesPasswordsThatWouldCorruptInterpolation(string password)
    {
        var connectionString = new NpgsqlConnectionStringBuilder(PasswordOptions(password).ToConnectionString());

        Assert.Equal(password, connectionString.Password);
        Assert.Equal("sankrav_retail_dev", connectionString.Database);
    }

    [Fact]
    public void ToConnectionString_AppliesTheConfiguredPoolCeiling()
    {
        var options = new DatabaseOptions
        {
            Host = "localhost",
            Database = "sankrav_retail_dev",
            Username = "sankrav_retail",
            Password = "s3cret",
            MaxPoolSize = 15,
        };

        var connectionString = new NpgsqlConnectionStringBuilder(options.ToConnectionString());

        Assert.Equal(15, connectionString.MaxPoolSize);
    }

    [Fact]
    public void MaxPoolSize_DefaultsWellBelowNpgsqlsHundred()
    {
        var connectionString = new NpgsqlConnectionStringBuilder(PasswordOptions().ToConnectionString());

        Assert.Equal(12, connectionString.MaxPoolSize);
    }

    [Fact]
    public void MaxAutoPrepare_DefaultsToSixtyFour()
    {
        var connectionString = new NpgsqlConnectionStringBuilder(PasswordOptions().ToConnectionString());

        Assert.Equal(DatabaseOptions.DefaultMaxAutoPrepare, connectionString.MaxAutoPrepare);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(128)]
    public void ToConnectionString_AppliesConfiguredMaxAutoPrepare(int maxAutoPrepare)
    {
        var options = new DatabaseOptions
        {
            Host = "localhost",
            Database = "sankrav_retail_dev",
            Username = "sankrav_retail",
            Password = "s3cret",
            MaxAutoPrepare = maxAutoPrepare,
        };

        var connectionString = new NpgsqlConnectionStringBuilder(options.ToConnectionString());

        Assert.Equal(maxAutoPrepare, connectionString.MaxAutoPrepare);
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(500, true)]
    [InlineData(501, false)]
    public void MaxAutoPrepare_ValidatesConfiguredRange(int maxAutoPrepare, bool expectedValid)
    {
        var options = new DatabaseOptions
        {
            Host = "localhost",
            Database = "sankrav_retail_dev",
            Username = "sankrav_retail",
            Password = "s3cret",
            MaxAutoPrepare = maxAutoPrepare,
        };

        var results = new List<ValidationResult>();
        var valid = Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true);

        Assert.Equal(expectedValid, valid);
    }

    [Fact]
    public void Validator_AcceptsPasswordAuthWithAPassword()
    {
        var result = new DatabaseOptionsValidator()
            .Validate(Microsoft.Extensions.Options.Options.DefaultName, PasswordOptions());

        Assert.Same(ValidateOptionsResult.Success, result);
    }

    [Fact]
    public void Validator_AcceptsEntraAuthWithoutAPassword()
    {
        var result = new DatabaseOptionsValidator()
            .Validate(Microsoft.Extensions.Options.Options.DefaultName, EntraOptions());

        Assert.Same(ValidateOptionsResult.Success, result);
    }

    [Fact]
    public void Validator_RejectsPasswordAuthWithoutAPassword()
    {
        var options = new DatabaseOptions
        {
            Host = "localhost",
            Database = "sankrav_retail_dev",
            Username = "sankrav_retail",
        };

        var result = new DatabaseOptionsValidator()
            .Validate(Microsoft.Extensions.Options.Options.DefaultName, options);

        Assert.True(result.Failed);
        Assert.Contains(result.Failures, failure => failure.Contains("Database:Password", StringComparison.Ordinal));
    }

    [Fact]
    public void Validator_RejectsEntraAuthCarryingALeftoverPassword()
    {
        var options = new DatabaseOptions
        {
            Host = "sankrav-retail-pg-01.postgres.database.azure.com",
            Database = "sankrav_retail_prod",
            Username = "id-app-prod",
            UseEntraAuth = true,
            Password = "left-over-from-the-password-era",
        };

        var result = new DatabaseOptionsValidator()
            .Validate(Microsoft.Extensions.Options.Options.DefaultName, options);

        Assert.True(result.Failed);
        Assert.Contains(result.Failures, failure => failure.Contains("Database:UseEntraAuth", StringComparison.Ordinal));
    }
}
