# AutoInjector

**SoftwareThingies.AutoInjector** is a small library for `Microsoft.Extensions.DependencyInjection` that registers services and options through **attributes** instead of long lists of `services.AddXxx(...)` calls.

You mark a class with `[AutoInject]` or `[AutoInjectOption]`, call one extension method at startup, and the library scans your assemblies and registers everything it finds.

## Why?

In a growing application, `Program.cs` (or a pile of `ServiceCollectionExtensions` classes) tends to fill up with lines like these:

```csharp
builder.Services.AddScoped<IInvoiceService, InvoiceService>();
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection("Smtp"));
builder.Services.AddOptions<SmtpOptions>().ValidateDataAnnotations();
// ... and 80 more
```

AutoInjector keeps the registration **next to the class** it registers:

```csharp
[AutoInject(ServiceLifetime.Scoped)]
public class InvoiceService : IInvoiceService { ... }
```

```csharp
builder.Services.AddAutoInjectServices(typeof(Program).Assembly);
```

### Features

- Attribute-based service registration with `Transient`, `Scoped` or `Singleton` lifetime
- Automatic service type detection when a class implements a single interface
- Explicit service type and implementation type overrides
- Several registrations per class (`AllowMultiple = true`)
- Open generic registrations
- Conditional registration per consumer/application (`UsedBy`)
- Attribute-based options binding from `IConfiguration`, with DataAnnotations validation and logging
- Options read from a single JSON string (`IsSourceJson`), for example from an environment variable or a secret
- `Func<T>` factory registrations, so services don't need an injected `IServiceProvider`

## Requirements

- .NET 10 (`net10.0`)
- `Microsoft.Extensions.DependencyInjection`, `Options`, `Options.ConfigurationExtensions` and `Logging` (these come in as dependencies)

## Installation

As a NuGet package:

```bash
dotnet add package SoftwareThingies.AutoInjector
```

Or as a project reference:

```xml
<ItemGroup>
  <ProjectReference Include="..\AutoInjector\src\AutoInjector.csproj" />
</ItemGroup>
```

Namespaces:

```csharp
using SoftwareThingies.AutoInjector.Attributes;   // [AutoInject], [AutoInjectOption]
using SoftwareThingies.AutoInjector.Extensions;   // AddAutoInjectServices, AddAutoInjectOptions, factories
```

## Quick start

```csharp
// IGreeter.cs
public interface IGreeter
{
    string Greet(string name);
}

// Greeter.cs
[AutoInject(ServiceLifetime.Singleton)]
public class Greeter : IGreeter
{
    public string Greet(string name) => $"Hello, {name}!";
}

// GreetingOptions.cs
[AutoInjectOption(SectionName = "Greeting")]
public class GreetingOptions
{
    [Required]
    public string Salutation { get; set; } = string.Empty;
}

// Program.cs
using SoftwareThingies.AutoInjector.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddAutoInjectServices(typeof(Program).Assembly)
    .AddAutoInjectOptions(builder.Configuration, logger: null, typeof(Program).Assembly);

var app = builder.Build();

app.MapGet("/hello/{name}", (string name, IGreeter greeter) => greeter.Greet(name));

app.Run();
```

```json
// appsettings.json
{
  "Greeting": {
    "Salutation": "Hello"
  }
}
```

---

# Services: `[AutoInject]`

## Registering services

```csharp
services.AddAutoInjectServices(params Assembly[] assemblies);
services.AddAutoInjectServices(string? usedBy, params Assembly[] assemblies);
```

The method scans every type in the given assemblies, and each `[AutoInject]` attribute it finds becomes one registration.

```csharp
// One assembly
services.AddAutoInjectServices(typeof(Program).Assembly);

// Several assemblies (for example Api, Domain and Persistence)
services.AddAutoInjectServices(
    typeof(Program).Assembly,
    typeof(Invoice).Assembly,
    typeof(AppDbContext).Assembly);

// No assemblies: scans all assemblies currently loaded in the AppDomain
services.AddAutoInjectServices();
```

> ⚠️ Without arguments, only assemblies **already loaded** into the AppDomain are scanned. .NET loads assemblies lazily, so an assembly your code hasn't touched yet may be skipped. Passing assemblies explicitly is safer.

## Attribute constructors

```csharp
[AutoInject]                                                    // Transient, service type inferred
[AutoInject(ServiceLifetime.Scoped)]                            // given lifetime, service type inferred
[AutoInject(typeof(IService))]                                  // Transient, explicit service type
[AutoInject(typeof(IService), typeof(OtherImpl))]               // Transient, explicit service + implementation
[AutoInject(ServiceLifetime.Singleton, typeof(IService))]       // given lifetime + explicit service type
[AutoInject(ServiceLifetime.Singleton, typeof(IService), typeof(OtherImpl))]
```

| Parameter            | Default     | Meaning                                                                     |
|----------------------|-------------|-----------------------------------------------------------------------------|
| `ServiceLifetime`    | `Transient` | `Transient`, `Scoped` or `Singleton`                                        |
| `ServiceType`        | inferred    | The type consumers ask for (usually an interface)                           |
| `ImplementationType` | the class   | The type that is actually built (defaults to the class carrying the attribute) |
| `UsedBy` (property)  | `[]`        | Restricts the registration to specific consumers, see [UsedBy](#conditional-registration-usedby) |

## How the service type is inferred

If no `ServiceType` is given, the library looks at the interfaces the class implements:

| The class implements… | Result                                       |
|-----------------------|----------------------------------------------|
| exactly 1 interface   | registered as that interface                 |
| 0 interfaces          | ❌ `ArgumentNullException` at startup         |
| 2 or more interfaces  | ❌ `ArgumentNullException` at startup         |

> ⚠️ **All** interfaces count, including inherited ones and framework interfaces such as `IDisposable` or `IAsyncDisposable`. A class implementing `IRepository` **and** `IDisposable` therefore needs an explicit service type.

> ⚠️ A class with **no interface** is not registered as itself automatically. To register a concrete class, name it as its own service type: `[AutoInject(typeof(MyService))]`.

## Examples

### Transient (default), service type inferred

```csharp
public interface IEmailSender
{
    Task SendAsync(string to, string subject, string body);
}

[AutoInject]
public class SmtpEmailSender : IEmailSender
{
    public Task SendAsync(string to, string subject, string body) => Task.CompletedTask;
}

// equivalent to: services.AddTransient<IEmailSender, SmtpEmailSender>();
```

### Scoped

```csharp
[AutoInject(ServiceLifetime.Scoped)]
public class InvoiceService : IInvoiceService { ... }

// equivalent to: services.AddScoped<IInvoiceService, InvoiceService>();
```

### Singleton

```csharp
[AutoInject(ServiceLifetime.Singleton)]
public class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}

// equivalent to: services.AddSingleton<IClock, SystemClock>();
```

### Explicit service type (class implements several interfaces)

```csharp
[AutoInject(ServiceLifetime.Scoped, typeof(ICustomerRepository))]
public class CustomerRepository : ICustomerRepository, IDisposable
{
    public void Dispose() { }
}

// equivalent to: services.AddScoped<ICustomerRepository, CustomerRepository>();
```

### Registering a concrete class as itself

```csharp
[AutoInject(ServiceLifetime.Scoped, typeof(ReportGenerator))]
public class ReportGenerator
{
    // ...
}

// equivalent to: services.AddScoped<ReportGenerator>();
```

### One class, several service types

The attribute can be applied more than once. Each attribute produces its own registration.

```csharp
public interface IReader { }
public interface IWriter { }

[AutoInject(ServiceLifetime.Singleton, typeof(IReader))]
[AutoInject(ServiceLifetime.Singleton, typeof(IWriter))]
public class FileStore : IReader, IWriter { }

// equivalent to:
// services.AddSingleton<IReader, FileStore>();
// services.AddSingleton<IWriter, FileStore>();
```

> ℹ️ Each registration is separate, so with `Singleton` you get **one `FileStore` instance per service type**, not one shared instance. If both interfaces must share one instance, register it manually:
> `services.AddSingleton<FileStore>(); services.AddSingleton<IReader>(sp => sp.GetRequiredService<FileStore>()); ...`

### Overriding the implementation type

The attribute's `ImplementationType` replaces the class it is placed on. This lets one place declare which implementation is used, for example to switch to a fake, a decorator or a newer implementation:

```csharp
public interface IPaymentGateway { }

[AutoInject(typeof(IPaymentGateway), typeof(FakePaymentGateway))]
public class StripePaymentGateway : IPaymentGateway { }

public class FakePaymentGateway : IPaymentGateway { }

// equivalent to: services.AddTransient<IPaymentGateway, FakePaymentGateway>();
```

### Open generics

For generic classes the service type is **never** inferred, so give it explicitly as an open generic type:

```csharp
public interface IRepository<T> where T : class
{
    Task<T?> GetAsync(Guid id);
}

[AutoInject(ServiceLifetime.Scoped, typeof(IRepository<>))]
public class EfRepository<T> : IRepository<T> where T : class
{
    public Task<T?> GetAsync(Guid id) => Task.FromResult<T?>(null);
}

// equivalent to: services.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));
// usage:          IRepository<Customer>, IRepository<Invoice>, ...
```

### Several implementations of the same interface

Every registration is added, never replaced, so the usual DI rules apply: injecting `IEnumerable<T>` gives you all of them, and injecting `T` gives you the **last** one registered.

```csharp
public interface INotificationChannel { Task NotifyAsync(string message); }

[AutoInject] public class EmailChannel : INotificationChannel { ... }
[AutoInject] public class SmsChannel   : INotificationChannel { ... }

public class Notifier(IEnumerable<INotificationChannel> channels)
{
    public Task NotifyAllAsync(string msg) => Task.WhenAll(channels.Select(c => c.NotifyAsync(msg)));
}
```

## Conditional registration: `UsedBy`

If several applications (an API, a worker, a CLI…) share one library, `UsedBy` controls which of them get a service.

```csharp
// Always registered, for every consumer
[AutoInject(ServiceLifetime.Scoped)]
public class InvoiceService : IInvoiceService { }

// Only registered when the consumer is "Api"
[AutoInject(ServiceLifetime.Scoped, UsedBy = ["Api"])]
public class CurrentUserAccessor : ICurrentUserAccessor { }

// Registered for "Worker" OR "Cli"
[AutoInject(ServiceLifetime.Singleton, UsedBy = ["Worker", "Cli"])]
public class JobScheduler : IJobScheduler { }
```

```csharp
// Api/Program.cs
services.AddAutoInjectServices("Api", typeof(InvoiceService).Assembly);
// -> InvoiceService, CurrentUserAccessor

// Worker/Program.cs
services.AddAutoInjectServices("Worker", typeof(InvoiceService).Assembly);
// -> InvoiceService, JobScheduler

// No consumer given
services.AddAutoInjectServices(typeof(InvoiceService).Assembly);
// -> InvoiceService only (everything restricted is skipped)
```

Rules:

| `UsedBy` on attribute | `usedBy` passed in            | Registered? |
|-----------------------|-------------------------------|-------------|
| empty (default)       | anything, including `null`    | ✅ yes       |
| `["Api"]`             | `"Api"` / `"api"` / `"API"`   | ✅ yes (case-insensitive) |
| `["Api"]`             | `"Worker"`                    | ❌ no        |
| `["Api"]`             | `null` / not given            | ❌ no        |

With several `[AutoInject]` attributes on one class, each attribute's `UsedBy` is checked on its own:

```csharp
[AutoInject(ServiceLifetime.Scoped,    typeof(ICache), UsedBy = ["Api"])]
[AutoInject(ServiceLifetime.Singleton, typeof(ICache), UsedBy = ["Worker"])]
public class MemoryCache : ICache { }
```

---

# Options: `[AutoInjectOption]`

## Registering options

```csharp
services.AddAutoInjectOptions(IConfiguration configuration, ILogger? logger = null, params Assembly[] assemblies);
services.AddAutoInjectOptions(IConfiguration configuration, ILogger? logger, string? usedBy, params Assembly[] assemblies);
```

For every class marked with `[AutoInjectOption]`, the library:

1. Binds the class to a configuration section (`services.Configure<T>(section)`)
2. Registers DataAnnotations validation (`[Required]`, `[Range]`, `[Url]`, `[EmailAddress]`, …)
3. Logs every validation error through the given `ILogger`. If you pass `null`, a console logger named `OptionsLogger` is used.

You then inject `IOptions<T>`, `IOptionsSnapshot<T>` or `IOptionsMonitor<T>` as usual.

| Attribute property | Default        | Meaning                                                                 |
|--------------------|----------------|-------------------------------------------------------------------------|
| `SectionName`      | the class name | Configuration section (or key, with `IsSourceJson`) to read from       |
| `IsSourceJson`     | `false`        | The configuration value is a **JSON string** containing the whole object |
| `UsedBy`           | `[]`           | Same rules as for services, see [UsedBy](#conditional-registration-usedby) |

## Examples

### Basic binding with an explicit section name

```csharp
[AutoInjectOption(SectionName = "Smtp")]
public class SmtpOptions
{
    [Required] public string Host { get; set; } = string.Empty;
    [Range(1, 65535)] public int Port { get; set; } = 587;
    public bool UseSsl { get; set; } = true;
    [EmailAddress] public string From { get; set; } = string.Empty;
}
```

```json
{
  "Smtp": {
    "Host": "smtp.example.com",
    "Port": 587,
    "UseSsl": true,
    "From": "noreply@example.com"
  }
}
```

```csharp
builder.Services.AddAutoInjectOptions(builder.Configuration, logger: null, typeof(Program).Assembly);

public class MailService(IOptions<SmtpOptions> options)
{
    private readonly SmtpOptions _smtp = options.Value;
}
```

### Section name taken from the class name

```csharp
[AutoInjectOption]
public class FeatureFlags
{
    public bool EnableBetaUi { get; set; }
}
```

```json
{
  "FeatureFlags": {
    "EnableBetaUi": true
  }
}
```

### Nested sections

`SectionName` takes a normal configuration path, so nested sections use `:`.

```csharp
[AutoInjectOption(SectionName = "Integrations:Payment")]
public class PaymentOptions
{
    [Required, Url] public string BaseUrl { get; set; } = string.Empty;
    [Required] public string ApiKey { get; set; } = string.Empty;
}
```

```json
{
  "Integrations": {
    "Payment": {
      "BaseUrl": "https://api.payments.example",
      "ApiKey": "..."
    }
  }
}
```

### Passing your own logger

```csharp
using var loggerFactory = LoggerFactory.Create(b => b.AddConsole());
var logger = loggerFactory.CreateLogger("Startup");

builder.Services.AddAutoInjectOptions(builder.Configuration, logger, typeof(Program).Assembly);
```

### Validation behavior

Validation runs **the first time an options value is read** (`IOptions<T>.Value`), not at registration. If it fails:

- every failing property is logged at `Error` level, for example
  `App settings section SmtpOptions: The Host field is required.`
- an `OptionsValidationException` is thrown

To **fail fast at startup** instead of on the first request, read the values once right after building the app:

```csharp
var app = builder.Build();

_ = app.Services.GetRequiredService<IOptions<SmtpOptions>>().Value;
_ = app.Services.GetRequiredService<IOptions<PaymentOptions>>().Value;

app.Run();
```

### Options per consumer (`UsedBy`)

```csharp
[AutoInjectOption(SectionName = "Jwt", UsedBy = ["Api"])]
public class JwtOptions
{
    [Required] public string Issuer { get; set; } = string.Empty;
}

[AutoInjectOption(SectionName = "Queue", UsedBy = ["Worker"])]
public class QueueOptions
{
    [Required] public string ConnectionString { get; set; } = string.Empty;
}
```

```csharp
// Api
services.AddAutoInjectOptions(configuration, logger, "Api", typeof(JwtOptions).Assembly);

// Worker
services.AddAutoInjectOptions(configuration, logger, "Worker", typeof(JwtOptions).Assembly);
```

> ℹ️ To pass `null` as `usedBy` together with assemblies, cast it so the compiler can pick an overload:
> `services.AddAutoInjectOptions(configuration, logger, (string?)null, assembly);`
> Or call the overload without `usedBy`.

## Options from a JSON string: `IsSourceJson`

Sometimes the whole options object arrives as **one value containing JSON**, for example from an environment variable, a Kubernetes secret or a key vault entry. With `IsSourceJson = true`, the value under `SectionName` is read as a string and deserialized into the class.

```csharp
[AutoInjectOption(SectionName = "VENDOR_CONFIG", IsSourceJson = true)]
public record VendorConfig
{
    [Required] public string ApiUrl { get; init; } = string.Empty;
    [Required] public string ApiKey { get; init; } = string.Empty;
    public int MaxRetries { get; init; } = 3;
    public List<VendorEntry> Vendors { get; init; } = [];
}

public record VendorEntry(string TeamResourceId, int VendorNumber);
```

```bash
export VENDOR_CONFIG='{"apiUrl":"https://api.example.com","apiKey":"secret","maxRetries":5,"vendors":[{"teamResourceId":"21330","vendorNumber":789012}]}'
```

```csharp
builder.Configuration.AddEnvironmentVariables();
builder.Services.AddAutoInjectOptions(builder.Configuration, logger: null, typeof(Program).Assembly);

public class VendorClient(IOptions<VendorConfig> options)
{
    private readonly VendorConfig _config = options.Value;
}
```

The value can also come from `appsettings.json` as a string:

```json
{
  "VENDOR_CONFIG": "{\"ApiUrl\":\"https://api.example.com\",\"ApiKey\":\"secret\"}"
}
```

Details:

- Property names are matched **case-insensitively** (`apiUrl`, `ApiUrl` and `APIURL` all work).
- Records, classes, nested objects and lists are supported. All property types must be **concrete** (no interfaces or abstract types).
- The JSON is read and deserialized **during `AddAutoInjectOptions`**. A missing or empty key, or invalid JSON, throws an `InvalidOperationException` right away at startup.
- DataAnnotations validation runs on the first access to `IOptions<T>.Value` (same as normal options) and throws an `OptionsValidationException` on failure.
- The value is a snapshot from startup and does **not** reload when the configuration changes. Use `IOptions<T>` for these options.

---

# Factories: `Func<T>` without `IServiceProvider`

Sometimes a service needs to resolve a dependency **later** or **several times** (a transient per loop iteration, a lazily created expensive object, or a scoped dependency inside a long-running service). Instead of injecting `IServiceProvider`, register a typed factory.

```csharp
services.AddRequiredFactory<TService>();                 // registers Func<TService>
services.AddRequiredFactories(params Type[] types);      // Func<T> for each type
services.AddOptionalFactory<TService>();                 // registers Func<TService?>
services.AddOptionalFactories(params Type[] types);      // Func<T?> for each type
```

### Required factory

`Func<T>` calls `GetRequiredService<T>()` each time it is invoked. If `T` isn't registered, it throws an `InvalidOperationException` **when called**, not at startup.

```csharp
services.AddRequiredFactory<IReportBuilder>();

public class ReportJob(Func<IReportBuilder> createBuilder)
{
    public void Run(IEnumerable<Customer> customers)
    {
        foreach (var customer in customers)
        {
            var builder = createBuilder(); // new instance per customer if IReportBuilder is transient
            builder.Build(customer);
        }
    }
}
```

### Optional factory

`Func<T?>` calls `GetService<T>()` and returns `null` if `T` isn't registered. Useful for optional plug-ins and features.

```csharp
services.AddOptionalFactory<IAuditLogger>();

public class OrderService(Func<IAuditLogger?> auditLogger)
{
    public void Place(Order order)
    {
        // ...
        auditLogger()?.Log($"Order {order.Id} placed");
    }
}
```

### Registering many factories at once

```csharp
services.AddRequiredFactories(typeof(IReportBuilder), typeof(IPdfRenderer), typeof(IExcelExporter));
services.AddOptionalFactories(typeof(IAuditLogger), typeof(ITelemetry));
```

- A `null` entry in the list throws an `ArgumentException`.
- `AddOptionalFactories` accepts reference types only. A value type throws an `ArgumentException`.

> ℹ️ The factory resolves from the provider it was created in. A factory injected into a singleton therefore resolves from the **root** provider, so don't use it to resolve scoped services there. Create a scope (`IServiceScopeFactory`) instead.

---

# Manual validation helper

The validation used for options is public and can be used on any object:

```csharp
using SoftwareThingies.AutoInjector.Extensions;

var settings = new SmtpOptions { Host = "" };

bool ok = AppSettingsOptionsValidationExtension.AreAppSettingsValid(settings, logger);
// false; logs: "App settings section SmtpOptions: The Host field is required."
```

It returns `false` (and logs at `Critical` level) for a `null` instance, and `false` (logging at `Error` level) when any DataAnnotations rule fails. Nested objects are not validated recursively.

---

# Complete example

A layered solution with an API and a background worker sharing one application library:

```csharp
// --- MyApp.Application ---------------------------------------------------

public interface IInvoiceService { Task<Invoice> CreateAsync(CreateInvoice cmd); }
public interface IInvoiceNumberGenerator { string Next(); }
public interface IRepository<T> where T : class { Task AddAsync(T entity); }
public interface ICurrentUser { string? UserId { get; } }

[AutoInject(ServiceLifetime.Scoped)]
public class InvoiceService(
    IRepository<Invoice> invoices,
    IInvoiceNumberGenerator numbers,
    IOptions<InvoiceOptions> options) : IInvoiceService
{
    public async Task<Invoice> CreateAsync(CreateInvoice cmd)
    {
        var invoice = new Invoice(numbers.Next(), cmd.Amount, options.Value.Currency);
        await invoices.AddAsync(invoice);
        return invoice;
    }
}

[AutoInject(ServiceLifetime.Singleton)]
public class SequentialInvoiceNumberGenerator : IInvoiceNumberGenerator
{
    private int _current;
    public string Next() => $"INV-{Interlocked.Increment(ref _current):D6}";
}

[AutoInject(ServiceLifetime.Scoped, typeof(IRepository<>))]
public class EfRepository<T>(AppDbContext db) : IRepository<T> where T : class
{
    public async Task AddAsync(T entity) { db.Add(entity); await db.SaveChangesAsync(); }
}

[AutoInject(ServiceLifetime.Scoped, UsedBy = ["Api"])]
public class HttpCurrentUser(IHttpContextAccessor http) : ICurrentUser
{
    public string? UserId => http.HttpContext?.User.FindFirst("sub")?.Value;
}

[AutoInject(ServiceLifetime.Singleton, typeof(ICurrentUser), UsedBy = ["Worker"])]
public class SystemUser : ICurrentUser
{
    public string? UserId => "system";
}

[AutoInjectOption(SectionName = "Invoicing")]
public class InvoiceOptions
{
    [Required, StringLength(3, MinimumLength = 3)]
    public string Currency { get; set; } = "EUR";
}

// --- MyApp.Api / Program.cs ----------------------------------------------

var builder = WebApplication.CreateBuilder(args);
var appAssembly = typeof(InvoiceService).Assembly;

builder.Services.AddHttpContextAccessor();
builder.Services
    .AddAutoInjectServices("Api", typeof(Program).Assembly, appAssembly)
    .AddAutoInjectOptions(builder.Configuration, null, "Api", typeof(Program).Assembly, appAssembly)
    .AddRequiredFactory<IInvoiceService>();

var app = builder.Build();

// fail fast on bad configuration
_ = app.Services.GetRequiredService<IOptions<InvoiceOptions>>().Value;

app.MapPost("/invoices", (CreateInvoice cmd, IInvoiceService svc) => svc.CreateAsync(cmd));
app.Run();

// --- MyApp.Worker / Program.cs -------------------------------------------

var host = Host.CreateApplicationBuilder(args);

host.Services
    .AddAutoInjectServices("Worker", typeof(InvoiceService).Assembly)
    .AddAutoInjectOptions(host.Configuration, null, "Worker", typeof(InvoiceService).Assembly);

host.Build().Run();
```

---

# Errors and pitfalls

| Situation | What happens |
|---|---|
| `[AutoInject]` on a class with **no interface** and no explicit service type | `ArgumentNullException` during `AddAutoInjectServices` |
| `[AutoInject]` on a class with **more than one interface** (including `IDisposable`!) and no explicit service type | `ArgumentNullException` during `AddAutoInjectServices` |
| Generic class without an explicit open generic service type | `ArgumentNullException`. Use `[AutoInject(typeof(IFoo<>))]` |
| `AddAutoInjectServices()` with no assemblies | Only already-loaded assemblies are scanned, so some types may be missed |
| Options class fails DataAnnotations | Errors are logged and `OptionsValidationException` is thrown on the first `.Value` |
| `IsSourceJson` key missing, empty or invalid JSON | `InvalidOperationException` during `AddAutoInjectOptions` |
| Options class implements an interface and has no `SectionName` | It is bound from the **interface name** section and then the class name section. Set `SectionName` explicitly to avoid surprises |
| `Func<T>` from `AddRequiredFactory<T>` called but `T` not registered | `InvalidOperationException` when the factory is invoked |
| Restricted service (`UsedBy`) with no `usedBy` passed | The service is silently skipped |
