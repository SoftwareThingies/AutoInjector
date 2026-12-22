using System.Reflection;
using System.Reflection.Emit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace SoftwareThingies.AutoInjector.Tests;

public class AutoInjectUsedByTests
{
    [Fact]
    public void AddAutoInjectServices_RegistersUnrestrictedServices_AndSkipsRestrictedServicesWithoutSelector()
    {
        var assembly = CreateAssembly(
            (typeof(IUnrestrictedUsedByService), Array.Empty<string>()),
            (typeof(IRestrictedUsedByService), ["ConsumerA"]));
        var services = new ServiceCollection();

        services.AddAutoInjectServices(assembly);

        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(IUnrestrictedUsedByService));
        Assert.DoesNotContain(services, descriptor => descriptor.ServiceType == typeof(IRestrictedUsedByService));
    }

    [Fact]
    public void AddAutoInjectServices_RegistersRestrictedService_WhenSelectorMatches()
    {
        var assembly = CreateAssembly(
            (typeof(IRestrictedUsedByService), ["ConsumerA", "ConsumerB"]));
        var services = new ServiceCollection();

        services.AddAutoInjectServices("ConsumerB", assembly);

        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(IRestrictedUsedByService));
    }

    [Fact]
    public void AddAutoInjectServices_IgnoresCase_WhenMatchingUsedBy()
    {
        var assembly = CreateAssembly(
            (typeof(IRestrictedUsedByService), new[] { "ConsumerA" }));
        var services = new ServiceCollection();

        services.AddAutoInjectServices("consumera", assembly);

        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(IRestrictedUsedByService));
    }

    [Fact]
    public void AddAutoInjectServices_SkipsRestrictedService_WhenSelectorDoesNotMatch()
    {
        var assembly = CreateAssembly(
            (typeof(IRestrictedUsedByService), ["ConsumerA"]));
        var services = new ServiceCollection();

        services.AddAutoInjectServices("OtherConsumer", assembly);

        Assert.DoesNotContain(services, descriptor => descriptor.ServiceType == typeof(IRestrictedUsedByService));
    }

    [Fact]
    public void AddAutoInjectOptions_RegistersUnrestrictedOptions_AndSkipsRestrictedOptionsWithoutSelector()
    {
        var assembly = CreateOptionsAssembly(new[] { "ConsumerA" });
        var optionsType = assembly.DefinedTypes.Single().AsType();
        var services = new ServiceCollection();

        services.AddAutoInjectOptions(new ConfigurationBuilder().Build(), NullLogger.Instance, (string?)null, assembly);

        Assert.DoesNotContain(services, descriptor => IsOptionsFor(descriptor, optionsType));
    }

    [Fact]
    public void AddAutoInjectOptions_RegistersRestrictedOptions_WhenSelectorMatchesIgnoringCase()
    {
        var assembly = CreateOptionsAssembly(new[] { "ConsumerA" });
        var optionsType = assembly.DefinedTypes.Single().AsType();
        var services = new ServiceCollection();

        services.AddAutoInjectOptions(new ConfigurationBuilder().Build(), null, "consumera", assembly);

        Assert.Contains(services, descriptor => IsOptionsFor(descriptor, optionsType));
    }

    public interface IUnrestrictedUsedByService;
    public interface IRestrictedUsedByService;

    private static Assembly CreateAssembly(params (Type ServiceType, string[] UsedBy)[] registrations)
    {
        var assemblyName = new AssemblyName($"AutoInjectorUsedByTests.{Guid.NewGuid():N}");
        var assembly = AssemblyBuilder.DefineDynamicAssembly(assemblyName, AssemblyBuilderAccess.Run);
        var module = assembly.DefineDynamicModule(assemblyName.Name!);
        var attributeConstructor = typeof(AutoInjectAttribute).GetConstructor(
            [typeof(ServiceLifetime), typeof(Type), typeof(Type)])!;
        var usedByProperty = typeof(AutoInjectAttribute).GetProperty(nameof(AutoInjectAttribute.UsedBy))!;

        for (var i = 0; i < registrations.Length; i++)
        {
            var registration = registrations[i];
            var typeBuilder = module.DefineType(
                $"UsedByImplementation{i}",
                TypeAttributes.Public | TypeAttributes.Class);
            typeBuilder.AddInterfaceImplementation(registration.ServiceType);
            typeBuilder.DefineDefaultConstructor(MethodAttributes.Public);

            var attribute = new CustomAttributeBuilder(
                attributeConstructor,
                [ServiceLifetime.Transient, registration.ServiceType, null!],
                [usedByProperty],
                [registration.UsedBy]);
            typeBuilder.SetCustomAttribute(attribute);
            typeBuilder.CreateType();
        }

        return assembly;
    }

    private static Assembly CreateOptionsAssembly(string[] usedBy)
    {
        var assemblyName = new AssemblyName($"AutoInjectorUsedByOptionsTests.{Guid.NewGuid():N}");
        var assembly = AssemblyBuilder.DefineDynamicAssembly(assemblyName, AssemblyBuilderAccess.Run);
        var module = assembly.DefineDynamicModule(assemblyName.Name!);
        var typeBuilder = module.DefineType("UsedByOptions", TypeAttributes.Public | TypeAttributes.Class);
        typeBuilder.DefineDefaultConstructor(MethodAttributes.Public);

        var attributeType = typeof(AutoInjectOptionAttribute);
        var attributeConstructor = attributeType.GetConstructor(Type.EmptyTypes)!;
        var usedByProperty = attributeType.GetProperty(nameof(AutoInjectOptionAttribute.UsedBy))!;
        typeBuilder.SetCustomAttribute(new CustomAttributeBuilder(
            attributeConstructor,
            [],
            [usedByProperty],
            [usedBy]));
        typeBuilder.CreateType();

        return assembly;
    }

    private static bool IsOptionsFor(ServiceDescriptor descriptor, Type optionsType)
        => descriptor.ServiceType.IsGenericType &&
           descriptor.ServiceType.GetGenericTypeDefinition() == typeof(IConfigureOptions<>) &&
           descriptor.ServiceType.GetGenericArguments()[0] == optionsType;
}
