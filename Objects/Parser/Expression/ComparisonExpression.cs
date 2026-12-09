using Astra.Objects.Enums;
using Astra.Objects.TypeSystem;

namespace Astra.Objects.Parser.Expression;

public class ComparisonExpression(ExpressionBase left, ExpressionBase right, ComparisonOperator op, SourceSpan span) : ExpressionBase(span)
{
    public ExpressionBase Left = left;
    public ExpressionBase Right = right;
    public ComparisonOperator Operator = op;
    public TypeBase? CommonType { get; set; }
}