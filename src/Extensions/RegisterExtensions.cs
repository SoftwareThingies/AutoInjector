using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SoftwareThingies.AutoInjector.Attributes;
using SoftwareThingies.AutoInjector.Helper;

namespace SoftwareThingies.AutoInjector.Extensions;

public static class ServicesExtensions
{
    /// <summary>
    /// Registers all services marked with the AutoInject attribute based on the given assemblies.
    /// </summary>
    /// <param name="services"></param>
    /// <param name="assemblies"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentNullException"></exception>
    public static IServiceCollection AddAutoInjectServices(this IServiceCollection services, params Assembly[] assemblies)
        => AddAutoInjectServices(services, null, assemblies);

    /// <summary>
    /// Registers all services marked with the AutoInject attribute that are
    /// either not restricted or explicitly used by the given consumer.
    /// </summary>
    /// <param name="services"></param>
    /// <param name="usedBy">Consumer identifier used to select restricted services.</param>
    /// <param name="assemblies"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentNullException"></exception>
    public static IServiceCollection AddAutoInjectServices(this IServiceCollection services, string? usedBy,
        params Assembly[] assemblies)
    {
        var filteredAssemblies = GetFilteredAssemblies<AutoInjectAttribute>(assemblies);

        foreach (var assembly in filteredAssemblies)
        foreach (var attribute in assembly.Attributes)
        {
            if (attribute.UsedBy.Length != 0 &&
                (usedBy is null || !attribute.UsedBy.Contains(usedBy, StringComparer.OrdinalIgnoreCase)))
                continue;

            RegisterServiceWithLifetime(services, attribute, assembly);
        }

        return services;
    }

    private static void RegisterServiceWithLifetime<TAttribute>(IServiceCollection services, AutoInjectAttribute attribute,
        FilteredAssembly<TAttribute> assembly)
    {
        if (attribute.ServiceType == null && assembly.ServiceTypes.Count > 1)
            throw new ArgumentNullException(
                $"Registration failed for implementation type {assembly.ImplementationType}. Please specify explicit the service type or reduce the number of implemented interface to 1");

        var serviceType = attribute.ServiceType ?? assembly.ServiceTypes.FirstOrDefault();

        if (serviceType == null)
        {
            throw new ArgumentNullException(
                $"Registration failed for implementation type {assembly.ImplementationType}. Neither a service type was defined nor a specific interface was used by the implementation");
        }

        var implementationType = attribute.ImplementationType ?? assembly.ImplementationType;

        switch (attribute.ServiceLifetime)
        {
            case ServiceLifetime.Scoped:
                services.AddScoped(serviceType, implementationType);
                break;
            case ServiceLifetime.Singleton:
                services.AddSingleton(serviceType, implementationType);
                break;
            case ServiceLifetime.Transient:
            default:
                services.AddTransient(serviceType, implementationType);
                break;
        }
    }

    private static IList<FilteredAssembly<TAttribute>> GetFilteredAssemblies<TAttribute>(params Assembly[] assemblies)
    {
        var selectedAssemblies = GetAssembliesToScan(assemblies);

        List<FilteredAssembly<TAttribute>> list = [];

        foreach (Assembly a in selectedAssemblies)
        foreach (TypeInfo type in a.DefinedTypes)
        {
            if (type.GetCustomAttributes(typeof(TAttribute), false).Length != 0)
                list.Add(new FilteredAssembly<TAttribute>
                {
                    ImplementationType = type.AsType(),
                    Attributes = type.GetCustomAttributes(typeof(TAttribute), false).Cast<TAttribute>(),
                    ServiceTypes = GetServiceTypes(type).ToList() // Convert to list so we can enumerate repeatedly
                });
        }

        return list;
    }


    /// <summary>
    /// Registers all options marked with the AutoInjectOptions attribute based on the given assemblies.
    /// </summary>
    /// <param name="services"></param>
    /// <param name="configuration"></param>
    /// <param name="logger"></param>
    /// <param name="assemblies"></param>
    /// <returns></returns>
    public static IServiceCollection AddAutoInjectOptions(
        this IServiceCollection services,
        IConfiguration configuration,
        ILogger? logger = null,
        params Assembly[] assemblies)
        => AddAutoInjectOptions(services, configuration, logger, null, assemblies);

    /// <summary>
    /// Registers options marked with AutoInjectOptionAttribute that are either
    /// not restricted or explicitly used by the given consumer.
    /// </summary>
    public static IServiceCollection AddAutoInjectOptions(
        this IServiceCollection services,
        IConfiguration configuration,
        ILogger? logger,
        string? usedBy,
        params Assembly[] assemblies)
    {
        var filteredAssemblies = GetFilteredAssemblies<AutoInjectOptionAttribute>(assemblies);

        logger ??= LoggerFactory.Create(b => b.AddConsole()).CreateLogger("OptionsLogger");

        foreach (var assembly in filteredAssemblies)
        {
            var optionAttribute = assembly.Attributes.First();
            if (optionAttribute.UsedBy.Length != 0 &&
                (usedBy is null || !optionAttribute.UsedBy.Contains(usedBy, StringComparer.OrdinalIgnoreCase)))
                continue;

            var implementationType = assembly.ImplementationType;

            // Register for each serviceType as an IOption<T>
            foreach (var serviceTpye in assembly.ServiceTypes)
                RegisterOption(services, configuration, logger, serviceTpye, implementationType);

            // Optional: Register `IOption<ImplementationType>` if not already in ServiceTypes
            if (!assembly.ServiceTypes.Contains(implementationType))
                RegisterOption(services, configuration, logger, implementationType, implementationType);
        }

        return services;
    }
    
    /// <summary>
    /// Registers a typed factory Func&lt;TService&gt; that resolves TService from the container when invoked.
    /// This lets you avoid injecting IServiceProvider into your services.
    /// </summary>
    public static IServiceCollection AddRequiredFactory<TService>(this IServiceCollection services)
        where TService : notnull
    {
        services.AddTransient<Func<TService>>(sp => () => sp.GetRequiredService<TService>());
        return services;
    }

    /// <summary>
    /// Registers typed factories Func&lt;T&gt; for multiple service types.
    /// Each factory resolves its service via GetRequiredService when invoked.
    /// </summary>
    public static IServiceCollection AddRequiredFactories(this IServiceCollection services, params Type[] serviceTypes)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(serviceTypes);

        foreach (var serviceType in serviceTypes)
        {
            if (serviceType is null)
                throw new ArgumentException("One of the provided service types is null.", nameof(serviceTypes));

            var method = typeof(ServicesExtensions)
                .GetMethod(nameof(AddRequiredFactory), BindingFlags.Public | BindingFlags.Static)!
                .MakeGenericMethod(serviceType);

            method.Invoke(null, [services]);
        }

        return services;
    }

    /// <summary>
    /// Registers a typed factory Func&lt;TService?&gt; that resolves TService from the container when invoked,
    /// returning null if the service is not registered.
    /// </summary>
    public static IServiceCollection AddOptionalFactory<TService>(this IServiceCollection services)
        where TService : class
    {
        services.AddTransient<Func<TService?>>(sp => () => sp.GetService<TService>());
        return services;
    }

    /// <summary>
    /// Registers typed factories Func&lt;T?&gt; for multiple reference-type service types.
    /// Each factory resolves its service via GetService when invoked (can return null).
    /// </summary>
    public static IServiceCollection AddOptionalFactories(this IServiceCollection services, params Type[] serviceTypes)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(serviceTypes);

        foreach (var serviceType in serviceTypes)
        {
            if (serviceType is null)
                throw new ArgumentException("One of the provided service types is null.", nameof(serviceTypes));

            if (serviceType.IsValueType)
                throw new ArgumentException(
                    $"Optional factory requires a reference type, but '{serviceType.FullName}' is a value type.",
                    nameof(serviceTypes));

            var method = typeof(ServicesExtensions)
                .GetMethod(nameof(AddOptionalFactory), BindingFlags.Public | BindingFlags.Static)!
                .MakeGenericMethod(serviceType);

            method.Invoke(null, [services]);
        }

        return services;
    }

    private static void RegisterOption(IServiceCollection services, IConfiguration configuration, ILogger logger,
        Type serviceType, Type implementationType)
    {
        if (serviceType == null)
            throw new ArgumentNullException(
                $"Registration failed for implementation type {implementationType}. Neither a service type was defined nor a specific interface was used by the implementation");

        // Determine configuration section name from AutoInjectOptionAttribute.SectionName (if set),
        // otherwise fall back to the service type name.
        var optionAttribute = implementationType.GetCustomAttribute<AutoInjectOptionAttribute>();
        var sectionName = !string.IsNullOrWhiteSpace(optionAttribute?.SectionName)
            ? optionAttribute.SectionName
            : serviceType.Name;

        if (optionAttribute?.IsSourceJson == true)
        {
            // For JSON source, register custom factory and return (skip AddOptions)
            RegisterJsonOptionFactory(services, configuration, implementationType, sectionName, logger);
            return;
        }

        var configureMethod = typeof(OptionsConfigurationServiceCollectionExtensions)
            .GetMethod(nameof(OptionsConfigurationServiceCollectionExtensions.Configure),
                [typeof(IServiceCollection), typeof(IConfiguration)])
            ?.MakeGenericMethod(implementationType);

        configureMethod?.Invoke(null, [services, configuration.GetSection(sectionName)]);

        // Retrieve the correct generic definition of AddOptions<T>()
        var addOptionsGenericMethod = typeof(OptionsServiceCollectionExtensions)
            .GetMethods()
            .FirstOrDefault(m => m.Name == nameof(OptionsServiceCollectionExtensions.AddOptions)
                                 && m.IsGenericMethodDefinition);

        if (addOptionsGenericMethod == null)
        {
            throw new InvalidOperationException("Could not find the generic AddOptions<T>() method.");
        }

        // Make it generic for the current implementationType
        var addOptionsMethod = addOptionsGenericMethod.MakeGenericMethod(implementationType);

        // Invoke AddOptions<T>() to create an OptionsBuilder<T>
        var optionsBuilder = addOptionsMethod.Invoke(null, [services]);

        // Call Validate with a Func<T, bool> check
        var validateMethod = typeof(OptionsBuilder<>)
            .MakeGenericType(implementationType)
            .GetMethods()
            .First(m => m.Name == nameof(OptionsBuilder<>.Validate)
                        && m.GetParameters().Length == 2
                        && m.GetParameters()[0].ParameterType.GetGenericTypeDefinition() == typeof(Func<,>));

        var methodInfo = typeof(AppSettingsOptionsValidationExtension)
            .GetMethod(nameof(AppSettingsOptionsValidationExtension.AreAppSettingsValid),
                BindingFlags.Public | BindingFlags.Static)
            ?.MakeGenericMethod(implementationType);

        if (methodInfo == null)
        {
            throw new InvalidOperationException(
                $"The method {nameof(AppSettingsOptionsValidationExtension.AreAppSettingsValid)} could not be found.");
        }

        // Since Delegate.CreateDelegate cannot work with arbitrary lambdas, assign directly
        var validationFunc = ValidationWrapper;

        // Call Validate(Func<T, bool>, string)
        validateMethod.Invoke(optionsBuilder,
        [
            validationFunc,
            $"One or more properties from the app settings are either missing or wrong after validation for options of type {implementationType.Name}. See log output for more details."
        ]);
        return;

        bool ValidationWrapper(object options)
        {
            return (bool)(methodInfo.Invoke(null, [options, logger]) ?? false);
        }
    }

    private static void RegisterJsonOptionFactory(IServiceCollection services, IConfiguration configuration, Type serviceType,
        string sectionName, ILogger logger)
    {
        var jsonValue = configuration[sectionName];

        if (string.IsNullOrWhiteSpace(jsonValue))
        {
            throw new InvalidOperationException(
                $"Configuration key '{sectionName}' for options type '{serviceType.Name}' is empty or missing. A valid JSON string is required when {nameof(AutoInjectOptionAttribute.IsSourceJson)} is enabled.");
        }

        object optionsInstance;

        try
        {
            var jsonOptions = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = false
            };

            optionsInstance = JsonSerializer.Deserialize(jsonValue, serviceType, jsonOptions)
                              ?? throw new InvalidOperationException(
                                  $"Configuration key '{sectionName}' for options type '{serviceType.Name}' contains JSON that could not be deserialized.");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                $"Configuration key '{sectionName}' for options type '{serviceType.Name}' does not contain valid JSON.",
                ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidOperationException(
                $"Configuration key '{sectionName}' for options type '{serviceType.Name}' contains JSON with types that cannot be deserialized (e.g., interfaces, abstract types). Ensure all properties use concrete types.",
                ex);
        }

        // Register custom factory that doesn't try to create an instance with parameterless constructor
        var factoryMethod = typeof(ServicesExtensions)
            .GetMethod(nameof(RegisterJsonOptionFactoryCore), BindingFlags.NonPublic | BindingFlags.Static)
            ?.MakeGenericMethod(serviceType)
            ?? throw new InvalidOperationException("Could not create the JSON options factory.");

        factoryMethod.Invoke(null, [services, optionsInstance, logger, serviceType]);
    }

    private static void RegisterJsonOptionFactoryCore<TOptions>(IServiceCollection services, object optionsInstance, ILogger logger, Type optionsType)
        where TOptions : class
    {
        var source = (TOptions)optionsInstance;
        
        // Register custom factory that doesn't call Activator.CreateInstance
        services.AddSingleton<IOptionsFactory<TOptions>>(new JsonOptionsFactory<TOptions>(source));
        
        // Register IOptions<T> with lazy validation (validation on Value access)
        services.AddSingleton<IOptions<TOptions>>(sp =>
        {
            var factory = sp.GetRequiredService<IOptionsFactory<TOptions>>();
            return new ValidatingOptionsWrapper<TOptions>(factory.Create(Options.DefaultName), logger);
        });
    }

    private class ValidatingOptionsWrapper<TOptions>(TOptions value, ILogger logger) : IOptions<TOptions>
        where TOptions : class
    {
        private bool _validated;

        public TOptions Value
        {
            get
            {
                if (_validated) return field;
                
                // Validate on first access
                var validationMethod = typeof(AppSettingsOptionsValidationExtension)
                    .GetMethod(nameof(AppSettingsOptionsValidationExtension.AreAppSettingsValid),
                        BindingFlags.Public | BindingFlags.Static)
                    ?.MakeGenericMethod(typeof(TOptions));

                if (validationMethod != null)
                {
                    var isValid = (bool)(validationMethod.Invoke(null, [field, logger]) ?? false);
                    if (!isValid)
                    {
                        throw new OptionsValidationException(
                            Options.DefaultName,
                            typeof(TOptions),
                            [$"One or more properties from the app settings are either missing or wrong after validation for options of type {typeof(TOptions).Name}. See log output for more details."]);
                    }
                }
                _validated = true;
                return field;
            }
        } = value;
    }


    private class JsonOptionsFactory<TOptions> : IOptionsFactory<TOptions>
        where TOptions : class
    {
        private readonly TOptions _options;

        public JsonOptionsFactory(TOptions options)
        {
            _options = options;
        }

        public TOptions Create(string name)
        {
            // Return the deserialized instance directly, no need to create a new one
            return _options;
        }
    }
    
    private static Type[] GetServiceTypes(TypeInfo typeInfo)
    {
        var interfaces = typeInfo.GetInterfaces();

        // If the class is generic, return the interfaces that have matching generic definitions
        if (typeInfo.IsGenericType)
        {
            return interfaces.Where(i =>
                i.IsGenericType &&
                i.GetGenericTypeDefinition() == typeInfo.GetGenericTypeDefinition()
            ).ToArray();
        }

        // Otherwise, return all interfaces implemented by the class
        return interfaces;
    }

    private static IEnumerable<Assembly> GetAssembliesToScan(params Assembly[] assemblies)
        => assemblies.Length != 0
            ? assemblies
            : AppDomain.CurrentDomain.GetAssemblies();
}
