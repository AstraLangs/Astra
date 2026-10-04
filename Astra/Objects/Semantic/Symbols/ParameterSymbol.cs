using Astra.Objects.Enums;
using Astra.Objects.Parser;
using Astra.Objects.Parser.Expression;
using Astra.Objects.Parser.Types;

namespace Astra.Objects.Semantic;

public class ParameterSymbol(string name, TypeBase type, SourceSpan span, ExpressionBase expression = null) : SymbolBase(name, SymbolKind.Parameter, span)
{
    public TypeBase Type = type;
    public ExpressionBase Expression = expression;
}