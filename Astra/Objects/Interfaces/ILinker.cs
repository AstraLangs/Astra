namespace Astra.Objects.Interfaces;

public interface ILinker
{ 
    Task<bool> Link(IEnumerable<string> objectFiles, IEnumerable<string>? libraries = null);
}