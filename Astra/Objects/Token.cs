namespace Astra.Objects;

public class Token()
{
    private TokenType type;
    private string value;
    
    public Token(TokenType type, string value) : this()
    {
        this.type = type;
        this.value = value;
    }
}

public enum TokenType
{
    Keyword,
    Identifier,
    Number,
    Operator,
    Symbol,
    String,
    Char,
    EOF
}