using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SoftwareThingies.AutoInjector.Attributes;
using SoftwareThingies.AutoInjector.Extensions;

namespace SoftwareThingies.AutoInjector.Tests;

public class AutoInjectOptionsTests
{
        [Fact]
    public void AddAutoInjectOptions_RegistersAndBindsImplementationOptions()
    {
        // Arrange
        var inMemorySettings = new Dictionary<string, string?>
        {
            // Section name comes from attribute SectionName = "MyOptionsSection"
            ["MyOptionsSection:Name"] = "TestName",
            ["MyOptionsSection:Value"] = "42"
        };

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(inMemorySettings)
            .Build();

        var services = new ServiceCollection();

        // Act
        services.AddAutoInjectOptions(configuration, NullLogger.Instance, typeof(AppOptions).Assembly);
        var provider = services.BuildServiceProvider();

        var optionsViaImplementation = provider.GetRequiredService<IOptions<AppOptions>>();

        // Assert
        Assert.NotNull(optionsViaImplementation.Value);
        Assert.Equal("TestName", optionsViaImplementation.Value.Name);
        Assert.Equal(42, optionsViaImplementation.Value.Value);
    }

    [Fact]
    public void AddAutoInjectOptions_UsesTypeNameAsFallbackSectionName_WhenSectionNameEmpty()
    {
        // Arrange
        var inMemorySettings = new Dictionary<string, string?>
        {
            // Section name falls back to options type name: "FallbackOptions"
            ["FallbackOptions:Flag"] = "true"
        };

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(inMemorySettings)
            .Build();

        var services = new ServiceCollection();

        // Act
        services.AddAutoInjectOptions(configuration, NullLogger.Instance, typeof(FallbackOptions).Assembly);
        var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<FallbackOptions>>();

        // Assert
        Assert.True(options.Value.Flag);
    }

    [Fact]
    public void AddAutoInjectOptions_ValidatesOptions_WhenValidationFails()
    {
        // Arrange
        var inMemorySettings = new Dictionary<string, string?>
        {
            ["ValidatedOptions:RequiredField"] = "" // Empty value should fail Required validation
        };

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(inMemorySettings)
            .Build();

        var services = new ServiceCollection();
        services.AddAutoInjectOptions(configuration, NullLogger.Instance, typeof(ValidatedOptions).Assembly);

        // Act
        var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<ValidatedOptions>>();

        // Assert
        var ex = Assert.Throws<OptionsValidationException>(() => options.Value);
        Assert.Contains("One or more properties from the app settings", ex.Message);
    }

    [Fact]
    public void AddAutoInjectOptions_WorksWithDefaultLogger_WhenLoggerIsNull()
    {
        // Arrange
        var inMemorySettings = new Dictionary<string, string?>
        {
            ["MyOptionsSection:Name"] = "TestName",
            ["MyOptionsSection:Value"] = "42"
        };

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(inMemorySettings)
            .Build();

        var services = new ServiceCollection();

        // Act - Pass null logger, it should create a default one
        services.AddAutoInjectOptions(configuration, null, typeof(AppOptions).Assembly);
        var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<AppOptions>>();

        // Assert
        Assert.NotNull(options.Value);
        Assert.Equal("TestName", options.Value.Name);
    }

    [Fact]
    public void AreAppSettingsValid_ReturnsFalse_WhenOptionsIsNull()
    {
        // Arrange
        AppOptions? nullOptions = null;
        var logger = NullLogger.Instance;

        // Act
        var result = AppSettingsOptionsValidationExtension.AreAppSettingsValid(nullOptions, logger);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public void AreAppSettingsValid_ReturnsTrue_WhenOptionsIsValid()
    {
        // Arrange
        var validOptions = new ValidatedOptions { RequiredField = "Valid" };
        var logger = NullLogger.Instance;

        // Act
        var result = AppSettingsOptionsValidationExtension.AreAppSettingsValid(validOptions, logger);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public void AreAppSettingsValid_ReturnsFalse_WhenValidationFails()
    {
        // Arrange
        var invalidOptions = new ValidatedOptions { RequiredField = "" }; // Required field is empty
        var logger = NullLogger.Instance;

        // Act
        var result = AppSettingsOptionsValidationExtension.AreAppSettingsValid(invalidOptions, logger);

        // Assert
        Assert.False(result);
    }


    #region Test helper types

    public interface IAppOptions
    {
        string Name { get; set; }
        int Value { get; set; }
    }

    [AutoInjectOption(SectionName = "MyOptionsSection")]
    public class AppOptions : IAppOptions
    {
        public string Name { get; set; } = string.Empty;
        public int Value { get; set; }
    }

    // SectionName left empty -> should fall back to serviceType.Name ("FallbackOptions")
    [AutoInjectOption]
    public class FallbackOptions
    {
        public bool Flag { get; set; }
    }

    [AutoInjectOption(SectionName = "ValidatedOptions")]
    public class ValidatedOptions
    {
        [Required] public string RequiredField { get; set; } = string.Empty;
    }

    #endregion
}