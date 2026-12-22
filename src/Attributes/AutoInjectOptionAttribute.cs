namespace SoftwareThingies.AutoInjector.Attributes;

/// <summary>
/// Marks the option class as auto-injectable by the DI container by calling:
///
/// services.AddAutoInjectOptions(typeof(Program).Assembly, etc.);
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public class AutoInjectOptionAttribute : Attribute
{
    /// <summary>
    /// Identifiers of the applications/consumers this options type is used by.
    /// If specified, the options type is only registered when the same
    /// identifier is passed to <c>AddAutoInjectOptions</c>.
    /// </summary>
    public string[] UsedBy { get; set; } = [];

    /// <summary>
    /// Section name in appsettings.json.
    /// </summary>
    public string SectionName { get; set; } = string.Empty;

    /// <summary>
    /// Set it to TRUE if the configuration value contains the full JSON payload for the options class.
    /// </summary>
    public bool IsSourceJson { get; set; }
}
