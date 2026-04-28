using Astra.Objects;
using Newtonsoft.Json;

namespace Astra;

public class Lexer
{
    public Lexer(string input)
    {
        _source = input;
        Tokenize(input);
    }

    private readonly List<Token> _tokens = [];

    private readonly HashSet<string> _keywords =
    [
        "fn",
        "int",
        "str",
        "bool",
        "float",
        "char"
    ];
    
    private readonly string _source;
    private int _currentIndex;
    private int _currentLine = 1;
    private int _currentColumn = 1;
    
    private void Tokenize(string src)
    {
        while (_currentIndex < src.Length)
        {
            char ch = _source[_currentIndex];

            if (char.IsLetter(ch) || ch == '_')
                ReadIdentifier();
            else if (char.IsDigit(ch))
                ReadNumber();
            else if (char.IsWhiteSpace(ch))
            {
                if (ch == '\n')
                {
                    _currentLine++;
                    _currentColumn = 1;
                }
                _currentIndex++;
            }
            else switch (ch)
            {
                case '\'':
                    ReadChar();
                    break;
                case '"':
                    ReadString();
                    break;
                case '/':
                    if (_source[_currentIndex + 1] == '/')
                        ReadComment();
                    else 
                        ReadOperator();
                    break;
                case '(' or ')' or '[' or ']' or '{' or '}' or ';':
                    EmitToken(new Token(TokenType.Punctuation, ch.ToString(), _currentLine));
                    _currentIndex++;
                    _currentLine++;
                    break;
                default:
                    ReadOperator();
                    break;
            } 
        }
        
        var json = JsonConvert.SerializeObject(_tokens,
            Formatting.Indented,
            new JsonSerializerSettings
            {
                TypeNameHandling = TypeNameHandling.Auto
            });

        Console.WriteLine(json);
    }

    private void ReadIdentifier()
    { 
        int startIndex = _currentIndex;
        while (_currentIndex < _source.Length)
        {
            char ch = _source[_currentIndex];
            if (!char.IsLetterOrDigit(ch) && ch != '_')
                break;
            _currentIndex++;
            _currentColumn++;
        }

        string buffer = _source[startIndex.._currentIndex];
        
        EmitToken(_keywords.Contains(buffer)
            ? new Token(TokenType.Keyword, buffer, _currentLine)
            : new Token(TokenType.Identifier, buffer, _currentLine));
    }

    private void ReadNumber()
    {
        int startIndex = _currentIndex;
        bool hasDot = false;
        bool throwError = false;
        
        while (_currentIndex < _source.Length)
        {
            char ch = _source[_currentIndex];
            if (!char.IsDigit(ch) && ch != '.')
                break;

            if (ch == '.')
            {
                if (hasDot) throwError = true;
                hasDot = true;
            }
            
            _currentIndex++;
            _currentColumn++;
        }
        
        string buffer = _source[startIndex.._currentIndex];
        
        if (throwError) ThrowError(buffer,$"Cannot have more than one dot");
        
        EmitToken(new Token(TokenType.Number, buffer, _currentLine));
    }

    private void ReadString()
    {
        int startIndex = ++_currentIndex;
        
        while (_currentIndex < _source.Length)
        {
            char ch = _source[_currentIndex];
            _currentIndex++;
            _currentColumn++;
            if (_source[_currentIndex - 1] == '\\') _currentIndex++;
            if (ch == '"')
                break;
        }
        
        string buffer = _source[startIndex..(_currentIndex - 1)];

        EmitToken(new Token(TokenType.String, buffer, _currentLine));
    }

    private void ReadChar()
    {
        int startIndex = ++_currentIndex;
        
        while (_currentIndex < _source.Length)
        {
            char ch = _source[_currentIndex++];
            if (ch == '\'')
                break;
        }
        
        string buffer = _source[startIndex..(_currentIndex - 1)];

        EmitToken(new Token(TokenType.Char, buffer, _currentLine));
    }

    private void ReadComment()
    {
        while (_currentIndex < _source.Length)
        {
            char ch = _source[_currentIndex++];
            if (ch == '\n')
            {
                _currentLine++;
                _currentColumn = 1;
                break;
            }
        }
    }

    private void ReadOperator()
    {
        int startIndex = _currentIndex;
        
        while (_currentIndex < _source.Length)
        {
            char ch = _source[_currentIndex];
            if (!char.IsSymbol(ch) && !char.IsPunctuation(ch))
                break;
            _currentIndex++;
            _currentColumn++;
        }
        
        string buffer = _source[startIndex.._currentIndex];

        EmitToken(new Token(TokenType.Operator, buffer, _currentLine)); 
    }

    private void EmitToken(Token token) => _tokens.Add(token);

    private void ThrowError(string buffer, string message)
    {
        Console.Error.WriteLine($"Lexing error at line {_currentLine}, column {_currentColumn} (invalid token: \"{buffer}\", message: {message})");
        Environment.Exit(1);
    }
}