namespace Astra.Objects;

public class Token()
{
    public TokenType type;
    public string? value;
    
    public Token(TokenType type, string? value) : this()
    {
        this.type = type;
        this.value = value;
    }
    
    public Token(TokenType type) : this()
    {
        this.type = type;
    }
}

public enum TokenType
{
    None,
    Keyword,
    Identifier,
    Number,
    Operator,
    Symbol,
    String,
    Char,
    EOF,
    Delimiter,
    Semicolon,
    Comma,
    Dot,
}