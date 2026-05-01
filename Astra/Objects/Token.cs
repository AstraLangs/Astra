namespace Astra.Objects;

public class Token()
{
    public TokenType Type;
    public object? Value;
    public Suffix Suffix;
    public int Line;
    public int Column;
    
    public Token(TokenType type, int line, int column, object? value = null, Suffix suffix = Suffix.None) : this()
    {
        this.Type = type;
        this.Value = value;
        this.Suffix = suffix;
        this.Line = line;
        this.Column = column;
    }
}

public enum TokenType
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

public enum Suffix
{
    None,
    Float,
    Double,
    Long,
    Uint,
}