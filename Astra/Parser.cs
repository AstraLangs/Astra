using Astra.Objects;

namespace Astra;

public class Parser(List<Token> tokens)
{
    private int _pos = 0;

    public void ParseProgram()
    {
        
    }
    
    
    private void ThrowError(string message)
    {
        Console.Error.WriteLine($"Parsing error at pos {_pos},\n{message}");
        Environment.Exit(1);
    }
    
    Token Advance() => tokens[_pos++];
    
    Token Peek(int offset = 1) => tokens[_pos + offset];

    Token Current => tokens[_pos];
    
    Token Match(TokenType type, string? value = null)
    {
        if (Current.Type == type && (value == null || Current.Value == value))
            return Advance();
        ThrowError($"Expected {Current.Type} but got {type}");
        return Current;
    }
}