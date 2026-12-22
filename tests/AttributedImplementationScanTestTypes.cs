using SoftwareThingies.AutoInjector.Attributes;

namespace SoftwareThingies.AutoInjector.Tests;

public interface IAttributedImplementationService
{
}

[AutoInject(typeof(IAttributedImplementationService), typeof(AttributedImplementationServiceOverride))]
public class AttributedImplementationService : IAttributedImplementationService
{
}

public class AttributedImplementationServiceOverride : IAttributedImplementationService
{
}
