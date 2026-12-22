using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.Extensions.Logging;

namespace SoftwareThingies.AutoInjector.Extensions;

public static class AppSettingsOptionsValidationExtension
{
    public static bool AreAppSettingsValid<T>(T? options, ILogger logger) where T : class
    {
        if (options == null)
        {
            logger.LogCritical("Validation failed: Options instance for {TypeName} is null", typeof(T).Name);

            return false;
        }

        // Use a validation context to validate the object
        var validationContext = new ValidationContext(options);
        var validationResults = new List<ValidationResult>();

        var isValid = Validator.TryValidateObject(options, validationContext, validationResults, true);

        if (isValid)
        {
            return true;
        }

        var sb = new StringBuilder();

        foreach (var validationResult in validationResults)
        {
            sb.AppendLine($"App settings section {typeof(T).Name}: {validationResult.ErrorMessage}");
        }

        logger.LogError(sb.ToString().Trim());

        return false;
    }
}
