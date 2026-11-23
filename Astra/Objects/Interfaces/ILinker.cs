namespace Astra.Objects.Linker;

public interface ILinker
{ 
    Task<bool> Link(IEnumerable<string> objectFiles, IEnumerable<string>? libraries = null);
}