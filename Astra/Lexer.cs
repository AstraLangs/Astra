using System.Runtime.CompilerServices;
using System.Text;
using Astra.Objects;

namespace Astra;

public class Lexer(string input)
{
    private ReadOnlySpan<char> _source => input.AsSpan();
    private readonly List<Token> _tokens = new(input.Length / 4);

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
    private int _currentLineStartIndex = 0;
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
                    EmitToken(new Token(TokenType.Punctuation, _currentIndex, 1, _currentLine, _currentLineStartIndex));
                    Advance();
                    break;
                default:
                    ReadOperator();
                    break;
            } 
        }
        EmitToken(new Token(TokenType.Eof, _currentIndex, 0, _currentLine, _currentLineStartIndex));

        TimeSpan dtEnd = DateTime.Now - dt;
        Console.WriteLine($"Lexing done in {dtEnd.TotalMicroseconds}us");
        Console.WriteLine($"Lexed at a speed of {(_tokens.Count / dtEnd.TotalSeconds):N0} Tokens/s");
        Console.WriteLine($"{_tokens.Count}/{_tokens.Capacity}");

        return _tokens;
    }

    private void ReadIdentifier()
    { 
        int startIndex = _currentIndex;
        while (_currentIndex < input.Length)
        {
            char ch = Peek();
            if (!(IsLetter(ch) || IsDigit(ch)) && ch != '_')
                break;
            Advance();
        }

        string buffer = input[startIndex.._currentIndex];
        
        int length = _currentIndex - startIndex;
        EmitToken(Keywords.Contains(buffer)
            ? new Token(TokenType.Keyword, startIndex, length, _currentLine, _currentLineStartIndex)
            : new Token(TokenType.Identifier, startIndex, length, _currentLine, _currentLineStartIndex));
    }

    private void ReadNumber()
    {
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
                    ThrowError(startIndex - _currentLineStartIndex, "Invalid number suffix");
                Advance();
                break;
            }
            
            if (!IsDigit(ch) && ch != '.')
                break;
            
            if (ch == '.')
            {
                if (hasDot) ThrowError(startIndex - _currentLineStartIndex, $"Cannot have more than one dot");
                hasDot = true;
            }

            Advance();
        }
        
        string buffer = input[startIndex.._currentIndex];
        if (buffer.EndsWith('.'))
            ThrowError(startIndex - _currentLineStartIndex, $"Number must not end with '.'");
        
        int length = _currentIndex - startIndex;
        EmitToken(new Token(TokenType.Number, startIndex, length, _currentLine, _currentLineStartIndex, suffix));
    }

    private void ReadString()
    {
        int startIndex = _currentIndex;
        StringBuilder buffer = new StringBuilder();

        Advance();
        while (_currentIndex < input.Length)
        {
            char ch = Advance();
            
            if (ch == '"')
            {
                int length = _currentIndex - startIndex;
                EmitToken(new Token(TokenType.String, startIndex, length, _currentLine, _currentLineStartIndex));
                return;
            }
            if (ch == '\\')
                ch = HandleEscapeSequence(_currentIndex - _currentLineStartIndex, "string");
            buffer.Append(ch);
        }
        ThrowError(startIndex - _currentLineStartIndex, "Unterminated string (reached EOF)");
    }

    private void ReadChar()
    {
        int startIndex = _currentIndex;
        
        Advance();
        
        if (_currentIndex >= input.Length)
            ThrowError(startIndex - _currentLineStartIndex, "Unterminated char");

        char ch = Advance();
        if (ch == '\\')
            ch = HandleEscapeSequence(_currentIndex - _currentLineStartIndex, "char");
        char buffer = ch;
        
        if (Peek() != '\'')
            ThrowError(startIndex - _currentLineStartIndex, "Char must contain exactly one character");
        
        Advance();
        
        int length = _currentIndex - startIndex;
        EmitToken(new Token(TokenType.Char, startIndex, length
            , _currentLine, _currentLineStartIndex));
    }

    private void ReadComment()
    {
        Advance(2);
        while (_currentIndex < input.Length && Peek() != '\n')
            Advance();
    }

    private void ReadOperator()
    {
        int startIndex = _currentIndex;
        
        for (int i = OperatorLength; i > 0; i--)
        {
            if (_currentIndex + i > input.Length)
                continue;
            
            string op = input.Substring(_currentIndex, i);

            if (Operators.Contains(op))
            {
                Advance(i);
                int length = _currentIndex - startIndex;
                EmitToken(new Token(TokenType.Operator, startIndex, length, _currentLine, _currentLineStartIndex));
                return;
            }
        }
        ThrowError(startIndex - _currentLineStartIndex, "Invalid operator");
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

            if (c != '\n') continue;
            _currentLine++;
            _currentLineStartIndex = _currentIndex;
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