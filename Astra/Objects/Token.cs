namespace Astra.Objects;

public class Token()
{
    public TokenType type;
    public string? value;
    public int line;
    
    public Token(TokenType type, string? value, int line) : this()
    {
        this.type = type;
        this.value = value;
        this.line = line;
    }
    
    public Token(TokenType type, int line) : this()
    {
        this.type = type;
        this.line = line;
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
    EOF
}