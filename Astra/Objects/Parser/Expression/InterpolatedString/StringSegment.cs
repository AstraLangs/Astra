namespace Astra.Objects.Parser.Expression.InterpolatedString;

public class StringSegment(string value) : InterpolatedStringSegment
{
    public string Value = value;
}