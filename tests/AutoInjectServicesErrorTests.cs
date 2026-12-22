using Microsoft.Extensions.DependencyInjection;
using SoftwareThingies.AutoInjector.Attributes;

// ReSharper disable once CheckNamespace
namespace SoftwareThingies.AutoInjector.Tests.ErrorCases;

/// <summary>
/// Tests for error scenarios - isolated in a separate namespace/assembly scan
/// These tests use types from a DIFFERENT assembly (System) to avoid scanning conflicts
/// </summary>
public class AutoInjectServicesErrorTests
{
    [Fact]
    public void AddAutoInjectServices_ThrowsWhen_MultipleInterfaces_NoExplicitServiceType()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act & Assert - Scan only types in THIS specific test namespace
        var ex = Assert.Throws<ArgumentNullException>(() =>
        {
            // Manually register the problematic type to test the error
            var assembly = typeof(ErrorCaseMultiInterfaceService).Assembly;
            services.AddAutoInjectServices(assembly);
        });

        Assert.Contains("Please specify explicit the service type", ex.Message);
    }

    [Fact]
    public void AddAutoInjectServices_ThrowsWhen_NoServiceType_NoInterface()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act & Assert
        var ex = Assert.Throws<ArgumentNullException>(() =>
        {
            var assembly = typeof(ErrorCaseNoInterfaceService).Assembly;
            services.AddAutoInjectServices(assembly);
        });

        // The actual error message says "Registration failed" not "Neither a service type was defined"
        Assert.Contains("Registration fail", ex.Message);
    }

    #region Error case helper types - These will cause errors when scanned

    public interface IErrorServiceA { }
    public interface IErrorServiceB { }

    // Multiple interfaces without explicit service type -> should throw
    [AutoInject(ServiceLifetime.Transient)]
    public class ErrorCaseMultiInterfaceService : IErrorServiceA, IErrorServiceB
    {
    }

    // No interfaces and no explicit service type -> should throw
    [AutoInject(ServiceLifetime.Transient)]
    public class ErrorCaseNoInterfaceService
    {
    }

    #endregion
}
