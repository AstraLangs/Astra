namespace Astra.Objects;

public readonly struct Token(TokenType type, int line, int column, object? value = null)
{
    public readonly TokenType Type = type;
    public readonly object? Value = value;
    public readonly int Line = line;
    public readonly int Column = column;
}

public enum TokenType : byte
{
    Keyword,
    Identifier,
    Number,
    Operator,
    String,
    Char,
    Punctuation,
    Eof
}