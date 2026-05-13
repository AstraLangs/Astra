using Astra.Objects;

namespace Astra;

public class Parser
{
    public Parser(List<Token> p, string source)
    {
        _tokens = p;
        _pos = 0;
        src = source;
    }
    
    private string src;
    private ReadOnlySpan<char> _source => src.AsSpan();
    
    private List<Token> _tokens = [];
    private int _pos;

    public void ParseProgram()
    {
        
    }
    
    
    private void ThrowError(string message)
    {
        Console.Error.WriteLine($"Parsing error at pos {_pos},\n{message}");
        Environment.Exit(1);
    }
    
    Token Advance() => _tokens[_pos++];
    
    Token Peek(int offset = 1) => _tokens[_pos + offset];

    Token Current => _tokens[_pos];
    
    Token Match(TokenType type, string? value = null)
    {
        if (Current.Type == type && (value == null || _source.Slice(Current.Start, Current.Length) == value))
            return Advance();
        ThrowError($"Expected {Current.Type} but got {type}");
        return Current;
    }
}