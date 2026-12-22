using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;

namespace SoftwareThingies.AutoInjector.Attributes;

/// <summary>
/// Marks the service as auto-injectable by the DI container and will be registered with the given service type and implementation type by calling:
///
/// services.AddAutoInjectServices(typeof(Program).Assembly, etc.);
///
/// If no service type is given, the service type will be the same as the implementation type.
/// </summary>
/// <param name="ServiceLifetime">Transient, Scoped or Singleton. (Default: Transient)</param>
/// <param name="ServiceType">Service type</param>
/// <param name="ImplementationType">Implementation type</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
[SuppressMessage("ReSharper", "InconsistentNaming")]
public class AutoInjectAttribute(ServiceLifetime ServiceLifetime = ServiceLifetime.Transient, Type? ServiceType = null, Type? ImplementationType = null) : Attribute
{
    /// <summary>
    /// Identifiers of the applications/consumers this service is used by.
    /// If specified, the service is only registered when the same identifier is
    /// passed to <c>AddAutoInjectServices</c>.
    /// </summary>
    public string[] UsedBy { get; set; } = [];

    /// <summary>
    /// Service type
    /// </summary>
    public readonly Type? ServiceType = ServiceType;

    /// <summary>
    /// Implementation type.
    /// </summary>
    public readonly Type? ImplementationType = ImplementationType;

    /// <summary>
    /// Transient, Scoped or Singleton. (Default: Transient)
    /// </summary>
    public readonly ServiceLifetime ServiceLifetime = ServiceLifetime;

    public AutoInjectAttribute() : this(null, null) { }

    public AutoInjectAttribute(Type? serviceType) : this(ServiceLifetime.Transient, serviceType) { }
    public AutoInjectAttribute(Type? serviceType, Type? implementationType) : this(ServiceLifetime.Transient, serviceType, implementationType) { }
}
