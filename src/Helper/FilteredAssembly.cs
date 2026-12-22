namespace SoftwareThingies.AutoInjector.Helper;

public class FilteredAssembly<T>
{
    public Type ImplementationType { get; set; } = null!;

    public IEnumerable<T> Attributes { get; set; } = [];
    
    public IList<Type> ServiceTypes { get; set; } =  Array.Empty<Type>();
}