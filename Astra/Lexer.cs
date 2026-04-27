using Astra.Objects;
using Newtonsoft.Json;

namespace Astra;

public class Lexer
{
    public Lexer(char[] source) => Tokenize(source);

    private List<Token> Tokens = [];

    private void Tokenize(char[] code)
    {
        int i = 0;
        string buffer = string.Empty;
        State state = State.Default;
        bool isSemicolon = false;

        while (i < code.Length)
        {
            if (state == State.Default)
                switch (GetCharType(code[i]))
                {
                    case State.Identifier:
                        state = State.Identifier;
                        break;
                    case State.Number:
                        state = State.Number;
                        break;
                    case State.Symbol:
                        switch (code[i])
                        {
                            case '/':
                                state = code[i + 1] == '/' ? State.Comment : State.Operator;
                                break;
                            case '\'':
                                state = State.Char;
                                break;
                            case '"':
                                state = State.String;
                                break;
                            case '-':
                            case '+':
                            case '*':
                            case '=':
                            case '>':
                            case '<':
                                state = State.Operator;
                                break;
                            case '(':
                            case ')':
                            case '[':
                            case ']':
                            case '{':
                            case '}':
                                EmitToken(new Token(TokenType.Delimiter, code[i].ToString()));
                                state = State.Default;
                                buffer = string.Empty;
                                break;
                            case '.':
                                EmitToken(new Token(TokenType.Dot));
                                state = State.Default;
                                buffer = string.Empty;
                                break;
                            case ',':
                                EmitToken(new Token(TokenType.Comma));
                                state = State.Default;
                                buffer = string.Empty;
                                break;
                        }
                        break;
                }

            if (code[i] == ';')
                isSemicolon = true;
            
            if (GetCharType(code[i]) == State.Whitespace && state != State.Default)
            {
                EmitToken(state, buffer);
                state = State.Default;
                buffer = string.Empty;
            }
            else if (isSemicolon && state != State.Default)
            {
                EmitToken(state, buffer);
                EmitToken(new Token(TokenType.Semicolon));
                state = State.Default;
                buffer = string.Empty;
            }

            switch (state)
            {
                case State.Comment:
                case State.Identifier:
                case State.Number:
                case State.Char:
                case State.String:
                case State.Operator:
                    buffer += code[i];
                    break;
            }
            i++;
        }
        
        EmitToken(new Token(TokenType.EOF));
        
        var json = JsonConvert.SerializeObject(Tokens,
            Formatting.Indented, 
            new JsonSerializerSettings
            {
                TypeNameHandling = TypeNameHandling.Auto
            });

        Console.WriteLine(json);       
    }


    private void EmitToken(State state, string? value)
    {
        TokenType type = TokenType.None;
        switch (state)
        {
            case State.Identifier:
                type = value switch
                {
                    "fn" or "int" or "str" or "bool" or "float" or "char" => TokenType.Keyword,
                    _ => TokenType.Identifier,
                };
                break;
            case State.Number:
                type = TokenType.Number;
                break;
            case State.Char:
                type = TokenType.Char;
                break;
            case State.String:
                type = TokenType.String;
                break;
            case State.Operator:
                type = TokenType.Operator;
                break;
            case State.Comment:
                return;
        }
        Console.WriteLine($"Token {type}: {value}");
        Tokens.Add(new Token(type, value));
    }

    private void EmitToken(Token token)
    {
        Tokens.Add(token);
        Console.WriteLine($"Token {token.type}");
    }

    private enum State
    {
        Default,
        Identifier,
        Number,
        String,
        Char,
        Operator,
        Comment,
        Symbol,
        Whitespace,
    }
    
    State GetCharType(char c) => c switch
    {
        _ when char.IsDigit(c) => State.Number,
        _ when char.IsLetter(c) => State.Identifier,
        _ when char.IsPunctuation(c) => State.Symbol,
        _ when char.IsSymbol(c) => State.Symbol,
        _ when char.IsWhiteSpace(c) => State.Whitespace,
        _ => throw new ArgumentOutOfRangeException()
    };
}