using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Reflection.Emit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SoftwareThingies.AutoInjector.Attributes;

namespace SoftwareThingies.AutoInjector.Tests;

public class JsonSourceAutoInjectOptionsTests
{
    [Fact]
    public void AddAutoInjectOptions_DeserializesSimpleOptionsFromJsonSource()
    {
        var json = """
                   {
                     "Name": "JsonName",
                     "Value": 7
                   }
                   """;

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["JsonAppOptions"] = json
            })
            .Build();

        var optionType = CreateJsonAppOptionsType();
        var services = new ServiceCollection();

        services.AddAutoInjectOptions(configuration, NullLogger.Instance, optionType.Assembly);
        var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService(typeof(IOptions<>).MakeGenericType(optionType));
        var value = options.GetType().GetProperty("Value")!.GetValue(options)!;

        Assert.Equal("JsonName", optionType.GetProperty("Name")!.GetValue(value));
        Assert.Equal(7, optionType.GetProperty("Value")!.GetValue(value));
    }

    [Fact]
    public void AddAutoInjectOptions_DeserializesNestedOptionsFromJsonSource()
    {
        var json = """
                   {
                     "ServiceName": "NestedService",
                     "RetryCount": 3,
                     "Database": {
                       "ConnectionString": "Server=db;Database=app;",
                       "Pool": {
                         "Enabled": true,
                         "MaxSize": 25
                       }
                     },
                     "Features": [
                       "search",
                       "export"
                     ]
                   }
                   """;

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["NestedJsonOptions"] = json
            })
            .Build();

        var optionType = CreateNestedJsonOptionsType();
        var services = new ServiceCollection();

        services.AddAutoInjectOptions(configuration, NullLogger.Instance, optionType.Assembly);
        var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService(typeof(IOptions<>).MakeGenericType(optionType));
        var value = options.GetType().GetProperty("Value")!.GetValue(options)!;
        var database = optionType.GetProperty("Database")!.GetValue(value)!;
        var pool = database.GetType().GetProperty("Pool")!.GetValue(database)!;
        var features = (IReadOnlyList<string>)optionType.GetProperty("Features")!.GetValue(value)!;

        Assert.Equal("NestedService", optionType.GetProperty("ServiceName")!.GetValue(value));
        Assert.Equal(3, optionType.GetProperty("RetryCount")!.GetValue(value));
        Assert.Equal("Server=db;Database=app;", database.GetType().GetProperty("ConnectionString")!.GetValue(database));
        Assert.Equal(true, pool.GetType().GetProperty("Enabled")!.GetValue(pool));
        Assert.Equal(25, pool.GetType().GetProperty("MaxSize")!.GetValue(pool));
        Assert.Equal(["search", "export"], features);
    }

    [Fact]
    public void AddAutoInjectOptions_ValidatesJsonSourceOptions_WhenValidationFails()
    {
        var json = """
                   {
                     "RequiredField": ""
                   }
                   """;

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ValidatedJsonOptions"] = json
            })
            .Build();

        var optionType = CreateValidatedJsonOptionsType();
        var services = new ServiceCollection();
        services.AddAutoInjectOptions(configuration, NullLogger.Instance, optionType.Assembly);

        var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService(typeof(IOptions<>).MakeGenericType(optionType));
        var getValue = options.GetType().GetProperty("Value")!;

        var ex = Assert.Throws<TargetInvocationException>(() => getValue.GetValue(options));
        Assert.IsType<OptionsValidationException>(ex.InnerException);
        Assert.Contains("One or more properties from the app settings", ex.InnerException!.Message);
    }

    [Fact]
    public void AddAutoInjectOptions_DeserializesOptionsFromEnvironmentVariableJsonSource()
    {
        const string environmentKey = "JsonAppOptions";
        const string json = """{"Name":"EnvName","Value":11}""";
        var previousValue = Environment.GetEnvironmentVariable(environmentKey);

        try
        {
            Environment.SetEnvironmentVariable(environmentKey, json);

            IConfiguration configuration = new ConfigurationBuilder()
                .AddEnvironmentVariables()
                .Build();

            var optionType = CreateJsonAppOptionsType();
            var services = new ServiceCollection();

            services.AddAutoInjectOptions(configuration, NullLogger.Instance, optionType.Assembly);
            var provider = services.BuildServiceProvider();

            var options = provider.GetRequiredService(typeof(IOptions<>).MakeGenericType(optionType));
            var value = options.GetType().GetProperty("Value")!.GetValue(options)!;

            Assert.Equal("EnvName", optionType.GetProperty("Name")!.GetValue(value));
            Assert.Equal(11, optionType.GetProperty("Value")!.GetValue(value));
        }
        finally
        {
            Environment.SetEnvironmentVariable(environmentKey, previousValue);
        }
    }

    private static Type CreateJsonAppOptionsType()
    {
        var assemblyBuilder = CreateAssemblyBuilder(nameof(CreateJsonAppOptionsType));
        var moduleBuilder = assemblyBuilder.DefineDynamicModule("Main");
        var typeBuilder = moduleBuilder.DefineType("JsonAppOptions", TypeAttributes.Public | TypeAttributes.Class);

        AddAutoInjectOptionAttribute(typeBuilder, "JsonAppOptions", isSourceJson: true);
        AddAutoProperty(typeBuilder, "Name", typeof(string));
        AddAutoProperty(typeBuilder, "Value", typeof(int));

        return typeBuilder.CreateType()!;
    }

    private static Type CreateNestedJsonOptionsType()
    {
        var assemblyBuilder = CreateAssemblyBuilder(nameof(CreateNestedJsonOptionsType));
        var moduleBuilder = assemblyBuilder.DefineDynamicModule("Main");

        var poolType = CreateTypeWithAutoProperty(moduleBuilder, "PoolJsonOptions",
            ("Enabled", typeof(bool)),
            ("MaxSize", typeof(int)));

        var databaseType = CreateTypeWithAutoProperty(moduleBuilder, "DatabaseJsonOptions",
            ("ConnectionString", typeof(string)),
            ("Pool", poolType));

        var nestedTypeBuilder = moduleBuilder.DefineType("NestedJsonOptions", TypeAttributes.Public | TypeAttributes.Class);
        AddAutoInjectOptionAttribute(nestedTypeBuilder, "NestedJsonOptions", isSourceJson: true);
        AddAutoProperty(nestedTypeBuilder, "ServiceName", typeof(string));
        AddAutoProperty(nestedTypeBuilder, "RetryCount", typeof(int));
        AddAutoProperty(nestedTypeBuilder, "Database", databaseType);
        AddAutoProperty(nestedTypeBuilder, "Features", typeof(List<string>));

        return nestedTypeBuilder.CreateType()!;
    }

    private static Type CreateValidatedJsonOptionsType()
    {
        var assemblyBuilder = CreateAssemblyBuilder(nameof(CreateValidatedJsonOptionsType));
        var moduleBuilder = assemblyBuilder.DefineDynamicModule("Main");
        var typeBuilder = moduleBuilder.DefineType("ValidatedJsonOptions", TypeAttributes.Public | TypeAttributes.Class);

        AddAutoInjectOptionAttribute(typeBuilder, "ValidatedJsonOptions", isSourceJson: true);
        AddAutoProperty(typeBuilder, "RequiredField", typeof(string), [typeof(RequiredAttribute)]);

        return typeBuilder.CreateType()!;
    }

    private static AssemblyBuilder CreateAssemblyBuilder(string name)
        => AssemblyBuilder.DefineDynamicAssembly(new AssemblyName($"AutoInjectorTests.{name}.{Guid.NewGuid():N}"),
            AssemblyBuilderAccess.Run);

    private static Type CreateTypeWithAutoProperty(ModuleBuilder moduleBuilder, string typeName,
        params (string Name, Type Type)[] properties)
    {
        var typeBuilder = moduleBuilder.DefineType(typeName, TypeAttributes.Public | TypeAttributes.Class);

        foreach (var property in properties)
        {
            AddAutoProperty(typeBuilder, property.Name, property.Type);
        }

        return typeBuilder.CreateType()!;
    }

    private static void AddAutoInjectOptionAttribute(TypeBuilder typeBuilder, string sectionName, bool isSourceJson)
    {
        var attributeConstructor = typeof(AutoInjectOptionAttribute).GetConstructor(Type.EmptyTypes)!;
        var sectionNameProperty = typeof(AutoInjectOptionAttribute).GetProperty(nameof(AutoInjectOptionAttribute.SectionName))!;
        var isSourceJsonProperty = typeof(AutoInjectOptionAttribute).GetProperty(nameof(AutoInjectOptionAttribute.IsSourceJson))!;

        var attributeBuilder = new CustomAttributeBuilder(
            attributeConstructor,
            [],
            [sectionNameProperty, isSourceJsonProperty],
            [sectionName, isSourceJson]);

        typeBuilder.SetCustomAttribute(attributeBuilder);
    }

    private static void AddAutoProperty(TypeBuilder typeBuilder, string propertyName, Type propertyType,
        Type[]? propertyAttributes = null)
    {
        var backingField = typeBuilder.DefineField($"_{char.ToLowerInvariant(propertyName[0])}{propertyName[1..]}",
            propertyType, FieldAttributes.Private);

        var propertyBuilder = typeBuilder.DefineProperty(propertyName, PropertyAttributes.None, propertyType, null);
        var methodAttributes = MethodAttributes.Public | MethodAttributes.SpecialName | MethodAttributes.HideBySig;

        var getter = typeBuilder.DefineMethod($"get_{propertyName}", methodAttributes, propertyType, Type.EmptyTypes);
        var getterIl = getter.GetILGenerator();
        getterIl.Emit(OpCodes.Ldarg_0);
        getterIl.Emit(OpCodes.Ldfld, backingField);
        getterIl.Emit(OpCodes.Ret);

        var setter = typeBuilder.DefineMethod($"set_{propertyName}", methodAttributes, null, [propertyType]);
        var setterIl = setter.GetILGenerator();
        setterIl.Emit(OpCodes.Ldarg_0);
        setterIl.Emit(OpCodes.Ldarg_1);
        setterIl.Emit(OpCodes.Stfld, backingField);
        setterIl.Emit(OpCodes.Ret);

        propertyBuilder.SetGetMethod(getter);
        propertyBuilder.SetSetMethod(setter);

        if (propertyAttributes == null)
        {
            return;
        }

        foreach (var attributeType in propertyAttributes)
        {
            var attributeConstructor = attributeType.GetConstructor(Type.EmptyTypes)!;
            propertyBuilder.SetCustomAttribute(new CustomAttributeBuilder(attributeConstructor, []));
        }
    }

    [Fact]
    public void AddAutoInjectOptions_DeserializesComplexNestedOptionsWithListFromJsonSource()
    {
        var json = """
                   {
                     "TeamVendorNumbers": [
                       {
                         "TeamResourceId": "21307",
                         "VendorNumber": 123456
                       },
                       {
                         "TeamResourceId": "21330",
                         "VendorNumber": 789012
                       }
                     ]
                   }
                   """;

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["VendorConfig"] = json
            })
            .Build();

        var vendorEntryType = CreateVendorNumberEntryType();
        var vendorConfigType = CreateVendorNumberConfigType(vendorEntryType);
        var services = new ServiceCollection();

        services.AddAutoInjectOptions(configuration, NullLogger.Instance, vendorConfigType.Assembly, vendorEntryType.Assembly);
        var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService(typeof(IOptions<>).MakeGenericType(vendorConfigType));
        var configValue = options.GetType().GetProperty("Value")!.GetValue(options)!;
        
        var teamVendorNumbers = vendorConfigType.GetProperty("TeamVendorNumbers")!.GetValue(configValue);
        var listItems = (teamVendorNumbers as System.Collections.IEnumerable)?.Cast<object>().ToList() ?? [];

        Assert.NotEmpty(listItems);
        Assert.Equal(2, listItems.Count);

        var firstItem = listItems[0];
        Assert.Equal("21307", vendorEntryType.GetProperty("TeamResourceId")!.GetValue(firstItem));
        Assert.Equal(123456, vendorEntryType.GetProperty("VendorNumber")!.GetValue(firstItem));

        var secondItem = listItems[1];
        Assert.Equal("21330", vendorEntryType.GetProperty("TeamResourceId")!.GetValue(secondItem));
        Assert.Equal(789012, vendorEntryType.GetProperty("VendorNumber")!.GetValue(secondItem));
    }

    [Fact]
    public void AddAutoInjectOptions_DeserializesComplexNestedOptionsWithListFromEnvironmentVariable()
    {
        const string environmentKey = "TEAM_VENDOR_NUMBERS";
        const string json = """{"TeamVendorNumbers":[{"TeamResourceId":"21307","VendorNumber":123456},{"TeamResourceId":"21330","VendorNumber":789012},{"TeamResourceId":"21317","VendorNumber":654321}]}""";
        var previousValue = Environment.GetEnvironmentVariable(environmentKey);

        try
        {
            Environment.SetEnvironmentVariable(environmentKey, json);

            IConfiguration configuration = new ConfigurationBuilder()
                .AddEnvironmentVariables()
                .Build();

            var vendorEntryType = CreateVendorNumberEntryType();
            var vendorConfigType = CreateVendorNumberConfigTypeWithEnvironmentKey(vendorEntryType);
            var services = new ServiceCollection();

            services.AddAutoInjectOptions(configuration, NullLogger.Instance, vendorConfigType.Assembly, vendorEntryType.Assembly);
            var provider = services.BuildServiceProvider();

            var options = provider.GetRequiredService(typeof(IOptions<>).MakeGenericType(vendorConfigType));
            var configValue = options.GetType().GetProperty("Value")!.GetValue(options)!;

            var teamVendorNumbers = vendorConfigType.GetProperty("TeamVendorNumbers")!.GetValue(configValue);
            var listItems = (teamVendorNumbers as System.Collections.IEnumerable)?.Cast<object>().ToList() ?? [];

            Assert.Equal(3, listItems.Count);
            Assert.Equal("21307", vendorEntryType.GetProperty("TeamResourceId")!.GetValue(listItems[0]));
            Assert.Equal(123456, vendorEntryType.GetProperty("VendorNumber")!.GetValue(listItems[0]));
            Assert.Equal("21330", vendorEntryType.GetProperty("TeamResourceId")!.GetValue(listItems[1]));
            Assert.Equal(789012, vendorEntryType.GetProperty("VendorNumber")!.GetValue(listItems[1]));
            Assert.Equal("21317", vendorEntryType.GetProperty("TeamResourceId")!.GetValue(listItems[2]));
            Assert.Equal(654321, vendorEntryType.GetProperty("VendorNumber")!.GetValue(listItems[2]));
        }
        finally
        {
            Environment.SetEnvironmentVariable(environmentKey, previousValue);
        }
    }

    private static Type CreateVendorNumberEntryType()
    {
        var assemblyBuilder = CreateAssemblyBuilder(nameof(CreateVendorNumberEntryType));
        var moduleBuilder = assemblyBuilder.DefineDynamicModule("Main");
        var typeBuilder = moduleBuilder.DefineType("VendorNumberEntry", TypeAttributes.Public | TypeAttributes.Class);

        AddAutoProperty(typeBuilder, "TeamResourceId", typeof(string));
        AddAutoProperty(typeBuilder, "VendorNumber", typeof(int));

        return typeBuilder.CreateType()!;
    }

    private static Type CreateVendorNumberConfigType(Type vendorEntryType)
    {
        var assemblyBuilder = CreateAssemblyBuilder(nameof(CreateVendorNumberConfigType));
        var moduleBuilder = assemblyBuilder.DefineDynamicModule("Main");
        var typeBuilder = moduleBuilder.DefineType("VendorNumberConfig", TypeAttributes.Public | TypeAttributes.Class);

        AddAutoInjectOptionAttribute(typeBuilder, "VendorConfig", isSourceJson: true);
        AddAutoProperty(typeBuilder, "TeamVendorNumbers", typeof(List<>).MakeGenericType(vendorEntryType));

        return typeBuilder.CreateType()!;
    }

    private static Type CreateVendorNumberConfigTypeWithEnvironmentKey(Type vendorEntryType)
    {
        var assemblyBuilder = CreateAssemblyBuilder(nameof(CreateVendorNumberConfigTypeWithEnvironmentKey));
        var moduleBuilder = assemblyBuilder.DefineDynamicModule("Main");
        var typeBuilder = moduleBuilder.DefineType("VendorNumberConfig", TypeAttributes.Public | TypeAttributes.Class);

        AddAutoInjectOptionAttribute(typeBuilder, "TEAM_VENDOR_NUMBERS", isSourceJson: true);
        AddAutoProperty(typeBuilder, "TeamVendorNumbers", typeof(List<>).MakeGenericType(vendorEntryType));

        return typeBuilder.CreateType()!;
    }
}
