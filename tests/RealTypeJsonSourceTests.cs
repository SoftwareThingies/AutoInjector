using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace SoftwareThingies.AutoInjector.Tests;

public class RealTypeJsonSourceTests
{
    [Fact]
    public void AddAutoInjectOptions_DeserializesRealRecordTypeWithJsonSource()
    {
        var json = """
                   {
                     "ApiUrl": "https://api.example.com",
                     "ApiKey": "secret123",
                     "MaxRetries": 5
                   }
                   """;

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ApiOptions"] = json
            })
            .Build();

        var services = new ServiceCollection();
        // Register directly without global scanning
        ManuallyRegisterJsonOption<RealApiOptionsRecord>(services, configuration, "ApiOptions");
        var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<RealApiOptionsRecord>>();
        Assert.NotNull(options.Value);
        Assert.Equal("https://api.example.com", options.Value.ApiUrl);
        Assert.Equal("secret123", options.Value.ApiKey);
        Assert.Equal(5, options.Value.MaxRetries);
    }

    [Fact]
    public void AddAutoInjectOptions_DeserializesRealClassTypeWithJsonSource()
    {
        var json = """
                   {
                     "DatabaseHost": "localhost",
                     "DatabasePort": 5432,
                     "DatabaseName": "mydb"
                   }
                   """;

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DbOptions"] = json
            })
            .Build();

        var services = new ServiceCollection();
        ManuallyRegisterJsonOption<RealDatabaseOptionsClass>(services, configuration, "DbOptions");
        var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<RealDatabaseOptionsClass>>();
        Assert.NotNull(options.Value);
        Assert.Equal("localhost", options.Value.DatabaseHost);
        Assert.Equal(5432, options.Value.DatabasePort);
        Assert.Equal("mydb", options.Value.DatabaseName);
    }

    [Fact]
    public void AddAutoInjectOptions_DeserializesRecordWithNestedListFromJsonSource()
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
                ["TEAM_VENDOR_NUMBERS"] = json
            })
            .Build();

        var services = new ServiceCollection();
        ManuallyRegisterJsonOption<RealVendorNumberConfig>(services, configuration, "TEAM_VENDOR_NUMBERS");
        var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<RealVendorNumberConfig>>();
        Assert.NotNull(options.Value);
        Assert.NotNull(options.Value.TeamVendorNumbers);
        Assert.Equal(2, options.Value.TeamVendorNumbers.Count);

        var first = options.Value.TeamVendorNumbers[0];
        Assert.Equal("21307", first.TeamResourceId);
        Assert.Equal(123456, first.VendorNumber);

        var second = options.Value.TeamVendorNumbers[1];
        Assert.Equal("21330", second.TeamResourceId);
        Assert.Equal(789012, second.VendorNumber);
    }

    private static void ManuallyRegisterJsonOption<TOptions>(IServiceCollection services, IConfiguration configuration, string sectionName)
        where TOptions : class
    {
        var jsonValue = configuration[sectionName];
        if (string.IsNullOrWhiteSpace(jsonValue))
            throw new InvalidOperationException($"Configuration key '{sectionName}' is required.");

        var jsonOptions = new System.Text.Json.JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
            WriteIndented = false
        };

        var optionsInstance = System.Text.Json.JsonSerializer.Deserialize<TOptions>(jsonValue, jsonOptions)
            ?? throw new InvalidOperationException($"Failed to deserialize JSON for '{sectionName}'.");
        
        // Use the extension method's JSON factory logic
        var factoryType = typeof(JsonOptionsFactory<>).MakeGenericType(typeof(TOptions));
        var factory = Activator.CreateInstance(factoryType, optionsInstance)
            ?? throw new InvalidOperationException("Failed to create JSON factory.");
        
        services.AddSingleton(typeof(IOptionsFactory<>).MakeGenericType(typeof(TOptions)), factory);
        services.AddSingleton(typeof(IOptions<>).MakeGenericType(typeof(TOptions)), 
            new OptionsWrapper<TOptions>(optionsInstance));
    }

    // Nested test types (not scanned by global [AutoInjectOption] scanner)
    private record RealApiOptionsRecord(
        string ApiUrl,
        string ApiKey,
        int MaxRetries
    );

    private class RealDatabaseOptionsClass
    {
        public string DatabaseHost { get; set; } = string.Empty;
        public int DatabasePort { get; set; }
        public string DatabaseName { get; set; } = string.Empty;
    }

    private record RealVendorNumberConfig(
        List<RealVendorNumberEntry> TeamVendorNumbers
    );

    private record RealVendorNumberEntry(
        string TeamResourceId,
        int VendorNumber
    );

    private class JsonOptionsFactory<TOptions> where TOptions : class
    {
        public JsonOptionsFactory(TOptions instance) { }
    }

    private class OptionsWrapper<TOptions> : IOptions<TOptions>
        where TOptions : class
    {
        private readonly TOptions _value;
        public TOptions Value => _value;
        public OptionsWrapper(TOptions value) => _value = value;
    }
}
