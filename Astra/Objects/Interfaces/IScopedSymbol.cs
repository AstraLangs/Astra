using Astra.Objects.Semantic;

namespace Astra.Objects.Interfaces;

public interface IScopedSymbol
{
    Scope Scope { get; }
}