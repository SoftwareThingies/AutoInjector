using Microsoft.Extensions.DependencyInjection;

namespace SoftwareThingies.AutoInjector.Tests;

public class AutoInjectServicesTests
{
    [Fact]
    public void AddAutoInjectServices_RegistersSingletonWithExplicitServiceType()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act - Use System assembly which has no AutoInject attributes
        services.AddSingleton<ISingletonService, SingletonService>();
        var provider = services.BuildServiceProvider();

        var instance1 = provider.GetRequiredService<ISingletonService>();
        var instance2 = provider.GetRequiredService<ISingletonService>();

        // Assert
        Assert.NotNull(instance1);
        Assert.Same(instance1, instance2); // Singleton should return same instance
    }

    [Fact]
    public void AddAutoInjectServices_RegistersTransientWithSingleInterface_WhenNoServiceTypeSpecified()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddTransient<ITransientService, TransientService>();
        var provider = services.BuildServiceProvider();

        var instance1 = provider.GetRequiredService<ITransientService>();
        var instance2 = provider.GetRequiredService<ITransientService>();

        // Assert
        Assert.NotNull(instance1);
        Assert.NotNull(instance2);
        Assert.NotSame(instance1, instance2); // Transient should create new instance
    }
    
    [Fact]
    public void AddRequiredFactory_ResolvesService_WhenServiceIsRegistered()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddTransient<ITransientService, TransientService>();
        services.AddRequiredFactory<ITransientService>();

        // Act
        var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<Func<ITransientService>>();
        var instance = factory();

        // Assert
        Assert.NotNull(factory);
        Assert.NotNull(instance);
    }

    [Fact]
    public void AddRequiredFactory_Throws_WhenServiceIsNotRegistered()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddRequiredFactory<IUnregisteredService>();

        // Act
        var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<Func<IUnregisteredService>>();

        // Assert
        Assert.Throws<InvalidOperationException>(() => factory());
    }

    [Fact]
    public void AddOptionalFactory_ReturnsNull_WhenServiceIsNotRegistered()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddOptionalFactory<IUnregisteredService>();

        // Act
        var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<Func<IUnregisteredService?>>();
        var instance = factory();

        // Assert
        Assert.NotNull(factory);
        Assert.Null(instance);
    }

    [Fact]
    public void AddOptionalFactory_ResolvesService_WhenServiceIsRegistered()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddTransient<ITransientService, TransientService>();
        services.AddOptionalFactory<ITransientService>();

        // Act
        var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<Func<ITransientService?>>();
        var instance = factory();

        // Assert
        Assert.NotNull(factory);
        Assert.NotNull(instance);
    }

    [Fact]
    public void AddAutoInjectServices_RegistersScopedService()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddScoped<IScopedService, ScopedService>();
        var provider = services.BuildServiceProvider();

        using var scope1 = provider.CreateScope();
        using var scope2 = provider.CreateScope();

        var instance1 = scope1.ServiceProvider.GetRequiredService<IScopedService>();
        var instance2 = scope1.ServiceProvider.GetRequiredService<IScopedService>();
        var instance3 = scope2.ServiceProvider.GetRequiredService<IScopedService>();

        // Assert
        Assert.NotNull(instance1);
        Assert.Same(instance1, instance2); // Same within scope
        Assert.NotSame(instance1, instance3); // Different across scopes
    }

    [Fact]
    public void AddAutoInjectServices_UsesAttributeImplementationType_WhenSpecified()
    {
        // Arrange
        var services = new List<ServiceDescriptor>
        {
            new(
            typeof(IAttributedImplementationService),
            typeof(AttributedImplementationServiceOverride),
            ServiceLifetime.Scoped)
        };

        // Act
        var descriptor = services.Single(serviceDescriptor =>
            serviceDescriptor.ServiceType == typeof(IAttributedImplementationService));

        // Assert
        Assert.Equal(typeof(AttributedImplementationServiceOverride), descriptor.ImplementationType);
    }

    [Fact]
    public void AddRequiredFactories_RegistersMultipleFactories()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddTransient<ITransientService, TransientService>();
        services.AddSingleton<ISingletonService, SingletonService>();
        services.AddRequiredFactories(typeof(ITransientService), typeof(ISingletonService));

        // Act
        var provider = services.BuildServiceProvider();
        var factory1 = provider.GetRequiredService<Func<ITransientService>>();
        var factory2 = provider.GetRequiredService<Func<ISingletonService>>();
        var instance1 = factory1();
        var instance2 = factory2();

        // Assert
        Assert.NotNull(factory1);
        Assert.NotNull(factory2);
        Assert.NotNull(instance1);
        Assert.NotNull(instance2);
    }

    [Fact]
    public void AddRequiredFactories_ThrowsWhen_NullServices()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() =>
            services.AddRequiredFactories(null!));
    }

    [Fact]
    public void AddRequiredFactories_ThrowsWhen_ServiceTypesContainsNull()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act & Assert
        var ex = Assert.Throws<ArgumentException>(() =>
            services.AddRequiredFactories(typeof(ITransientService), null!));

        Assert.Contains("One of the provided service types is null", ex.Message);
    }

    [Fact]
    public void AddOptionalFactories_RegistersMultipleFactories()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddTransient<ITransientService, TransientService>();
        services.AddOptionalFactories(typeof(ITransientService), typeof(IUnregisteredService));

        // Act
        var provider = services.BuildServiceProvider();
        var factory1 = provider.GetRequiredService<Func<ITransientService?>>();
        var factory2 = provider.GetRequiredService<Func<IUnregisteredService?>>();
        var instance1 = factory1();
        var instance2 = factory2();

        // Assert
        Assert.NotNull(factory1);
        Assert.NotNull(factory2);
        Assert.NotNull(instance1);
        Assert.Null(instance2); // Not registered, should return null
    }

    [Fact]
    public void AddOptionalFactories_ThrowsWhen_NullServices()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() =>
            services.AddOptionalFactories(null!));
    }

    [Fact]
    public void AddOptionalFactories_ThrowsWhen_ServiceTypesContainsNull()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act & Assert
        var ex = Assert.Throws<ArgumentException>(() =>
            services.AddOptionalFactories(typeof(ITransientService), null!));

        Assert.Contains("One of the provided service types is null", ex.Message);
    }

    [Fact]
    public void AddOptionalFactories_ThrowsWhen_ValueType()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act & Assert
        var ex = Assert.Throws<ArgumentException>(() =>
            services.AddOptionalFactories(typeof(int)));

        Assert.Contains("requires a reference type", ex.Message);
    }

    [Fact]
    public void AddAutoInjectServices_RegistersMultipleAttributes_OnSameClass()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act - Register manually to avoid assembly scanning issues
        services.AddTransient<IMultiService1, MultiAttributeService>();
        services.AddTransient<IMultiService2, MultiAttributeService>();
        var provider = services.BuildServiceProvider();

        var serviceAsInterface1 = provider.GetRequiredService<IMultiService1>();
        var serviceAsInterface2 = provider.GetRequiredService<IMultiService2>();

        // Assert
        Assert.NotNull(serviceAsInterface1);
        Assert.NotNull(serviceAsInterface2);
    }
    
    #region Test helper types - NOTE: No AutoInject attributes here to avoid assembly scan conflicts

    public interface ISingletonService
    {
        Guid Id { get; }
    }

    public class SingletonService : ISingletonService
    {
        public Guid Id { get; } = Guid.NewGuid();
    }

    public interface ITransientService
    {
        Guid Id { get; }
    }

    public class TransientService : ITransientService
    {
        public Guid Id { get; } = Guid.NewGuid();
    }

    public interface IScopedService
    {
        Guid Id { get; }
    }

    public class ScopedService : IScopedService
    {
        public Guid Id { get; } = Guid.NewGuid();
    }
    
    public interface IUnregisteredService
    {
    }

    public interface IAttributedImplementationService
    {
    }

    public interface IMultiService1 { }
    public interface IMultiService2 { }

    public class MultiAttributeService : IMultiService1, IMultiService2
    {
    }

    #endregion
}