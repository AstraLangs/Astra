using Astra.Objects.Enums;
using Astra.Objects.Parser;
using Astra.Objects.Parser.Expression;
using Astra.Objects.TypeSystem;

namespace Astra.Objects.Semantic.Symbols;

public class ParameterSymbol(string name, TypeBase type, List<ModifierKind> modifiers, SourceSpan span, ExpressionBase expression = null) : SymbolBase(name, SymbolKind.Parameter, span)
{
    public TypeBase Type = type;
    public List<ModifierKind> Modifiers = modifiers;
    public ExpressionBase Expression = expression;
}