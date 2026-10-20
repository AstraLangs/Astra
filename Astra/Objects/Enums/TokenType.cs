namespace Astra.Objects.Enums;

public enum TokenType : byte
{
    Keyword,
    Identifier,
    Number,
    Operator,
    String,
    InterpolatedString,
    Char,
    Punctuation,
    Eof
}