using Astra.Objects.Parser.Expression.InterpolatedString;

namespace Astra.Objects.Parser.Expression;

public class InterpolatedStringExpression(List<InterpolatedStringSegment> segments, SourceSpan span) : ExpressionBase(span)
{
    public List<InterpolatedStringSegment> Segments = segments;
}