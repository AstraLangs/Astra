namespace Astra.Objects;

public readonly struct Token()
{
    public readonly TokenType Type;
    public readonly int Start;
    public readonly int Length;
    public readonly Suffix Suffix;
    public readonly int Line;
    public readonly int LineStartIndex;
    
    public Token(TokenType type, int start, int length, int line, int lsi, Suffix suffix = Suffix.None) : this()
    {
        Type = type;
        Start = start;
        Length = length;
        Suffix = suffix;
        Line = line;
        LineStartIndex = lsi;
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