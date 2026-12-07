using Astra.Objects.Enums;
using Astra.Objects.Interfaces;
using Astra.Objects.Parser;
using Astra.Objects.TypeSystem;

namespace Astra.Objects.Semantic.Symbols;

public class FunctionSymbol(string name, Scope scope, TypeBase returnType, List<ParameterSymbol> parameters, List<ModifierKind> modifiers, SourceSpan span) : SymbolBase(name, SymbolKind.Function, span), IScopedSymbol
{
    public Scope Scope { get; set; } = scope;
    public TypeBase ReturnType = returnType;
    public List<ParameterSymbol> Parameters = parameters;
    public List<ModifierKind> Modifiers = modifiers;
}