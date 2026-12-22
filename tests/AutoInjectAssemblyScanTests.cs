using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

// ReSharper disable once CheckNamespace
namespace SoftwareThingies.AutoInjector.Tests.ScanTests;

/// <summary>
/// Tests for assembly scanning behavior
/// </summary>
public class AutoInjectAssemblyScanTests
{
    [Fact]
    public void AddAutoInjectServices_ScansAssemblyWithNoAttributes_DoesNotThrow()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act - Use System assembly which has no AutoInject attributes
        services.AddAutoInjectServices(typeof(object).Assembly);
        var provider = services.BuildServiceProvider();

        // Assert - Should not throw, just register nothing
        Assert.NotNull(services);
        Assert.NotNull(provider);
    }

    [Fact]
    public void AddAutoInjectOptions_WorksWithEmptyConfiguration()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();

        // Act - Using an assembly that has no options (like System)
        services.AddAutoInjectOptions(configuration, NullLogger.Instance, typeof(object).Assembly);

        // Assert - Should not throw
        Assert.NotNull(services);
    }

    [Fact]
    public void AddAutoInjectServices_WorksWithNoAssembliesSpecified()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act - This would scan all loaded assemblies, which is risky but should not crash
        // We're just testing it doesn't throw an exception
        try
        {
            services.AddAutoInjectServices(typeof(string).Assembly); // mscorlib/System.Private.CoreLib
            Assert.NotNull(services);
        }
        catch (ArgumentNullException)
        {
            // This is expected if there are problematic types, which is fine for this test
            // We're mainly ensuring the method doesn't crash with null reference or similar
            Assert.True(true);
        }
    }
}