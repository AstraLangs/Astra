using Astra.Objects.Enums;
using Astra.Objects.Parser;
using Astra.Objects.Parser.Types;

namespace Astra.Objects.Semantic;

public class FunctionSymbol(string name, Scope scope, TypeBase returnType, List<ParameterSymbol> parameters, List<ModifierKind> modifiers, SourceSpan span) : SymbolBase(name, SymbolKind.Function, span)
{
    public Scope Scope = scope;
    public TypeBase ReturnType = returnType;
    public List<ParameterSymbol> Parameters = parameters;
    public List<ModifierKind> Modifiers = modifiers;
}