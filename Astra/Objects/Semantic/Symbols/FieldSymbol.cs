using Astra.Objects.Enums;
using Astra.Objects.Parser;
using Astra.Objects.Parser.Expression;
using Astra.Objects.TypeSystem;

namespace Astra.Objects.Semantic.Symbols;

public class FieldSymbol(string name, TypeBase type, List<ModifierKind> modifiers, ExpressionBase expression, SourceSpan span) : SymbolBase(name, SymbolKind.Field, span)
{
    public TypeBase Type = type;
    public List<ModifierKind> Modifiers = modifiers;
    public ExpressionBase Expression = expression;
}