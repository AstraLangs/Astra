using System.Text;
using Astra.Objects;
using Newtonsoft.Json;

namespace Astra;

public class Lexer
{
    public Lexer(string input)
    {
        _source = input;
        _currentIndex = 0;
        _currentColumn = 1;
        _currentLine = 1;
    }

    private readonly List<Token> _tokens = [];

    private static readonly HashSet<string> Keywords =
    [
        "import",
        "module",
        "type",
        "return",
        "if",
        "else",
        "while",
        "for",
        "break",
        "continue",
        "free",
        "fn",
        "int",
        "str",
        "bool",
        "float",
        "char",
        "true",
        "false",
        "null",
    ];

    private static readonly HashSet<string> Operators =
    [
        "+",  "-",  "*",  "/",  "%",
        "=",  "+=", "-=", "*=", "/=",
        "==", "!=", "<", ">", "<=", ">=",
        "&&", "||", "!",
        "++", "--",
        "&",
        "." 
    ];
    private static readonly int OperatorLength = Operators.Max(o => o.Length);
    
    private readonly string _source;
    private int _currentIndex;
    private int _currentLine;
    private int _currentColumn;
    
    public List<Token> Tokenize()
    {
        while (_currentIndex < _source.Length)
        {
            char ch = Peek();

            if (char.IsLetter(ch) || ch == '_')
                ReadIdentifier();
            else if (char.IsDigit(ch))
                ReadNumber();
            else if (char.IsWhiteSpace(ch))
                Advance();
            else switch (ch)
            {
                case '\'':
                    ReadChar();
                    break;
                case '"':
                    ReadString();
                    break;
                case '/':
                    if (Peek(1) == '/')
                        ReadComment();
                    else 
                        ReadOperator();
                    break;
                case '(' or ')' or '[' or ']' or '{' or '}' or ';' or ',':
                    EmitToken(new Token(TokenType.Punctuation, _currentLine,  _currentColumn, ch));
                    Advance();
                    break;
                default:
                    ReadOperator();
                    break;
            } 
        }
        EmitToken(new Token(TokenType.Eof, _currentLine, _currentColumn));

        Console.WriteLine($"{_tokens.Count}/{_tokens.Capacity}");
        Console.WriteLine($"Lexing done in {(DateTime.Now - Program.Dt).TotalMicroseconds}us");

        return _tokens;
    }

    private void ReadIdentifier()
    { 
        int startColumn = _currentColumn;
        int startIndex = _currentIndex;
        while (_currentIndex < _source.Length)
        {
            char ch = Peek();
            if (!char.IsLetterOrDigit(ch) && ch != '_')
                break;
            Advance();
        }

        string buffer = _source[startIndex.._currentIndex];
        
        EmitToken(Keywords.Contains(buffer)
            ? new Token(TokenType.Keyword, _currentLine, startColumn, buffer)
            : new Token(TokenType.Identifier, _currentLine, startColumn, buffer));
    }

    private void ReadNumber()
    {
        int startColumn = _currentColumn;
        int startIndex = _currentIndex;
        bool hasDot = false;
        
        Suffix suffix = Suffix.None;
        
        while (_currentIndex < _source.Length)
        {
            char ch = Peek();

            if (char.IsLetter(ch))
            {
                suffix = ch switch
                {
                    'f' => Suffix.Float,
                    'd' => Suffix.Double,
                    'l' => Suffix.Long,
                    'u' => Suffix.Uint,
                    _ => Suffix.None
                };
                if (suffix == Suffix.None)
                    ThrowError(startColumn, "Invalid number suffix");
                Advance();
                break;
            }
            
            if (!char.IsDigit(ch) && ch != '.')
                break;
            
            if (ch == '.')
            {
                if (hasDot) ThrowError(startColumn, $"Cannot have more than one dot");
                hasDot = true;
            }

            Advance();
        }
        
        string buffer = _source[startIndex.._currentIndex];
        if (buffer.EndsWith('.'))
            ThrowError(startColumn, $"Number must not end with '.'");
        
        EmitToken(new Token(TokenType.Number, _currentLine, startColumn, buffer, suffix));
    }

    private void ReadString()
    {
        int startColumn = _currentColumn;
        StringBuilder buffer = new StringBuilder();

        Advance();
        while (_currentIndex < _source.Length)
        {
            char ch = Advance();
            
            if (ch == '"')
            {
                EmitToken(new Token(TokenType.String, _currentLine, startColumn, buffer.ToString()));
                return;
            }
            if (ch == '\\')
                ch = HandleEscapeSequence(startColumn, "string");
            buffer.Append(ch);
        }
        ThrowError(startColumn, "Unterminated string (reached EOF)");
    }

    private void ReadChar()
    {
        int startColumn = _currentColumn;
        
        Advance();
        
        if (_currentIndex >= _source.Length)
            ThrowError(startColumn, "Unterminated char");

        char ch = Advance();
        if (ch == '\\')
            ch = HandleEscapeSequence(startColumn, "char");
        char buffer = ch;
        
        if (Peek() != '\'')
            ThrowError(startColumn, "Char must contain exactly one character");
        
        Advance();
        
        EmitToken(new Token(TokenType.Char, _currentLine, startColumn, buffer));
    }

    private void ReadComment()
    {
        Advance(2);
        while (_currentIndex < _source.Length && Peek() != '\n')
            Advance();
    }

    private void ReadOperator()
    {
        int startColumn = _currentColumn;
        
        for (int i = OperatorLength; i > 0; i--)
        {
            if (_currentIndex + i > _source.Length)
                continue;
            
            string op = _source.Substring(_currentIndex, i);

            if (Operators.Contains(op))
            {
                Advance(i);
                EmitToken(new Token(TokenType.Operator, _currentLine, startColumn, op));
                return;
            }
        }
        ThrowError(startColumn, "Invalid operator");
    }

    private void EmitToken(Token token) => _tokens.Add(token);

    private void ThrowError(int column, string message)
    {
        Console.Error.WriteLine($"Lexing error at line {_currentLine}, column {column} \n{message}");
        Environment.Exit(1);
    }
    
    private char Advance(int n = 1)
    {
        char c = '\0';
        
        for (int i = 0; i < n; i++)
        {
            c = _source[_currentIndex++];

            _currentColumn++;
            if (c == '\n')
            {
                _currentLine++;
                _currentColumn = 1;
            }
        }

        return c;
    }

    private char Peek(int n = 0)
    {
        int index = _currentIndex + n;
        return index >= _source.Length ? '\0' : _source[index];
    }
    
    private char HandleEscapeSequence(int start, string type)
    {
        if (_currentIndex + 1 >= _source.Length)
            ThrowError(start, $"Unterminated {type} on escape sequence");
        char esc = Advance();
        if (esc == 'n')
            esc = '\n';
        else if (esc == 'r')
            esc = '\r';
        else if (esc == 't')
            esc = '\t';
        else if (esc == '"')
            esc = '"';
        else if (esc == '\'')
            esc = '\'';
        else if (esc == '\\')
            esc = '\\';
        else
            ThrowError(start, "Invalid escape sequence");
        return esc;
    }
}