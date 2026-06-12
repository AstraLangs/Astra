namespace Astra.Objects;

public readonly struct Token()
{
    public readonly TokenType Type;
    public readonly object? Value;
    public readonly Suffix Suffix;
    public readonly int Line;
    public readonly int Column;
    
    public Token(TokenType type, int line, int column, object? value = null, Suffix suffix = Suffix.None) : this()
    {
        Type = type;
        Value = value;
        Suffix = suffix;
        Line = line;
        Column = column;
    }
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

public enum Suffix : byte
{
    None,
    Float,
    Double,
    Long,
    Uint,
}