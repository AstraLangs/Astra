using System.Runtime.CompilerServices;
using System.Text;
using Astra.Objects;

namespace Astra;

public class Lexer(string input)
{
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

    private int _currentIndex;
    private int _currentLine = 1;
    private int _currentColumn = 1;
    
    public List<Token> Tokenize()
    {
        DateTime dt = DateTime.Now;

        while (_currentIndex < input.Length)
        {
            char ch = Peek();

            if (IsLetter(ch) || ch == '_')
                ReadIdentifier();
            else if (IsDigit(ch))
                ReadNumber();
            else if (IsWhiteSpace(ch))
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

        //TimeSpan dtEnd = DateTime.Now - dt;
        //Console.WriteLine($"Lexing done in {dtEnd.TotalMicroseconds}us");
        //Console.WriteLine($"Lexed at a speed of {(_tokens.Count / dtEnd.TotalSeconds):N0} Tokens/s");
        //Console.WriteLine($"{_tokens.Count}/{_tokens.Capacity}");

        return _tokens;
    }

    private void ReadIdentifier()
    { 
        int startColumn = _currentColumn;
        int startIndex = _currentIndex;
        while (_currentIndex < input.Length)
        {
            char ch = Peek();
            if (!(IsLetter(ch) || IsDigit(ch)) && ch != '_')
                break;
            Advance();
        }

        string buffer = input[startIndex.._currentIndex];
        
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
        
        while (_currentIndex < input.Length)
        {
            char ch = Peek();

            if (IsLetter(ch))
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
            
            if (!IsDigit(ch) && ch != '.')
                break;
            
            if (ch == '.')
            {
                if (hasDot) ThrowError(startColumn, $"Cannot have more than one dot");
                hasDot = true;
            }

            Advance();
        }
        
        string buffer = input[startIndex.._currentIndex];
        if (buffer.EndsWith('.'))
            ThrowError(startColumn, $"Number must not end with '.'");
        
        EmitToken(new Token(TokenType.Number, _currentLine, startColumn, buffer, suffix));
    }

    private void ReadString()
    {
        int startColumn = _currentColumn;
        StringBuilder buffer = new StringBuilder();

        Advance();
        while (_currentIndex < input.Length)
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
        
        if (_currentIndex >= input.Length)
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
        while (_currentIndex < input.Length && Peek() != '\n')
            Advance();
    }

    private void ReadOperator()
    {
        int startColumn = _currentColumn;
        
        for (int i = OperatorLength; i > 0; i--)
        {
            if (_currentIndex + i > input.Length)
                continue;
            
            string op = input.Substring(_currentIndex, i);

            if (Operators.Contains(op))
            {
                Advance(i);
                EmitToken(new Token(TokenType.Operator, _currentLine, startColumn, op));
                return;
            }
        }
        ThrowError(startColumn, "Invalid operator");
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool IsDigit(char ch) => (uint)(ch - '0') <= 9;
    
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool IsLetter(char ch) => (uint)((ch | 32) - 'a') <= 25;
    
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool IsWhiteSpace(char ch) => ch == ' ' || (uint)(ch - '\t') <= 4;
    
    
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void EmitToken(Token token) => _tokens.Add(token);
    
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ThrowError(int column, string message)
    {
        Console.Error.WriteLine($"Lexing error at line {_currentLine}, column {column} \n{message}");
        Environment.Exit(1);
    }
    
    
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private char Advance(int n = 1)
    {
        char c = '\0';
        
        for (int i = 0; i < n; i++)
        {
            c = input[_currentIndex++];

            _currentColumn++;
            if (c == '\n')
            {
                _currentLine++;
                _currentColumn = 1;
            }
        }

        return c;
    }
    
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private char Peek(int n = 0)
    {
        int index = _currentIndex + n;
        return index >= input.Length ? '\0' : input[index];
    }
    
    
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private char HandleEscapeSequence(int start, string type)
    {
        if (_currentIndex + 1 >= input.Length)
            ThrowError(start, $"Unterminated {type} on escape sequence");
        char esc = Advance();
        switch (esc)
        {
            case 'n':
                esc = '\n';
                break;
            case 'r':
                esc = '\r';
                break;
            case 't':
                esc = '\t';
                break;
            case '"':
                esc = '"';
                break;
            case '\'':
                esc = '\'';
                break;
            case '\\':
                esc = '\\';
                break;
            default:
                ThrowError(start, "Invalid escape sequence");
                break;
        }
        return esc;
    }
}