using System.Runtime.CompilerServices;
using System.Text;
using Astra.Objects;
using Astra.Objects.Compiler;
using Astra.Objects.Enums;
using Astra.Objects.Lexer;
using Astra.Objects.Parser;

namespace Astra.Stages;

public class Lexer(string input, ConsoleLogger logger, SourceLanguage sourceLanguage)
{
    private readonly List<Token> _tokens = [];
    
    private int _currentIndex;
    private int _currentLine = 1;
    private int _currentColumn = 1;
    
    public List<Token> Tokenize()
    {
        while (_currentIndex < input.Length)
            ReadToken(Peek());

        EmitToken(new Token(TokenType.Eof, _currentLine, _currentColumn));

        return _tokens;
    }

    #region Read Methods

    private void ReadToken(char ch)
    {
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
            case '$':
                ReadInterpolatedString();
                break;
            case '/':
                if (Peek(1) == '/')
                    ReadComment();
                else 
                    ReadOperator();
                break;
            case '(' or ')' or '[' or ']' or '{' or '}' or ';' or ',' or ':':
                EmitToken(new Token(TokenType.Punctuation, _currentLine,  _currentColumn, ch));
                Advance();
                break;
            default:
                ReadOperator();
                break;
        } 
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
        
        EmitToken(Keywords().Contains(buffer)
            ? new Token(TokenType.Keyword, _currentLine, startColumn, buffer)
            : new Token(TokenType.Identifier, _currentLine, startColumn, buffer));
    }

    private void ReadNumber()
    {
        int startColumn = _currentColumn;
        int startIndex = _currentIndex;
        
        if (Peek() == '0' && Peek(1) is 'x' or 'X')
        {
            Advance();
            Advance();

            int digitStart = _currentIndex;

            while (_currentIndex < input.Length && IsHexDigit(Peek()))
                Advance();

            if (_currentIndex == digitStart)
                ThrowError(startColumn, "Hexadecimal number requires at least one digit");

            if (IsLetter(Peek()) || IsDigit(Peek()))
                ThrowError(startColumn, "Invalid character after hexadecimal number");
        }
        else
        {
            bool hasDot = false;
            while (_currentIndex < input.Length)
            {
                char ch = Peek();
            
                if (IsLetter(ch))
                    ThrowError(startColumn, "Invalid character after number");
            
                if (!IsDigit(ch) && ch != '.')
                    break;
            
                if (ch == '.')
                {
                    if (hasDot) ThrowError(startColumn, $"Cannot have more than one dot");
                    hasDot = true;
                }

                Advance();
            }
        }
        
        string buffer = input[startIndex.._currentIndex];
        if (buffer.EndsWith('.'))
            ThrowError(startColumn, $"Number must not end with '.'");
        
        EmitToken(new Token(TokenType.Number, _currentLine, startColumn, buffer));
    }

    private void ReadString()
    {
        int startColumn = _currentColumn;
        StringBuilder buffer = new();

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
    
    private void ReadInterpolatedString()
    {
        int startLine = _currentLine;
        int startColumn = _currentColumn;

        Advance();

        if (Advance() != '"')
            ThrowError(startColumn, "Expected \" after $ (interpolated string)");

        EmitToken(new Token(
            TokenType.InterpolatedString,
            startLine,
            startColumn,
            InterpolatedStringToken.Start));

        StringBuilder buffer = new();

        int segmentLine = _currentLine;
        int segmentColumn = _currentColumn;

        while (_currentIndex < input.Length)
        {
            int charLine = _currentLine;
            int charColumn = _currentColumn;

            char ch = Advance();

            switch (ch)
            {
                case '"':
                    EmitStringSegment(buffer, segmentLine, segmentColumn);

                    EmitToken(new Token(TokenType.InterpolatedString, charLine, charColumn, InterpolatedStringToken.End));

                    return;
                case '{':
                {
                    EmitStringSegment(buffer, segmentLine, segmentColumn);

                    EmitToken(new Token(TokenType.Punctuation, charLine, charColumn, "{"));

                    ReadInterpolationExpression();

                    int closingLine = _currentLine;
                    int closingColumn = _currentColumn;

                    if (Advance() != '}')
                        ThrowError(startColumn, "Missing closing bracket } for interpolated string");

                    EmitToken(new Token(TokenType.Punctuation, closingLine, closingColumn, "}"));

                    segmentLine = _currentLine;
                    segmentColumn = _currentColumn;

                    continue;
                }
                case '\\':
                    ch = HandleEscapeSequence(charColumn, "string");
                    break;
            }

            buffer.Append(ch);
        }

        ThrowError(startColumn, "Unterminated interpolated string (reached EOF)");
    }

    private void ReadInterpolationExpression()
    {
        while (_currentIndex < input.Length)
        {
            char ch = Peek();
            
            if (ch == '}')
                return;
            
            ReadToken(ch);
        }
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
        
        for (int i = OperatorLength(); i > 0; i--)
        {
            if (_currentIndex + i > input.Length)
                continue;
            
            string op = input.Substring(_currentIndex, i);

            if (Operators().Contains(op))
            {
                Advance(i);
                EmitToken(new Token(TokenType.Operator, _currentLine, startColumn, op));
                return;
            }
        }
        ThrowError(startColumn, "Invalid operator");
    }
    
    #endregion
    
    #region Helpers

    private bool IsDigit(char ch) => (uint)(ch - '0') <= 9;

    private bool IsHexDigit(char ch) => IsDigit(ch) || ch is >= 'a' and <= 'f' or >= 'A' and <= 'F';
    
    private bool IsLetter(char ch) => (uint)((ch | 32) - 'a') <= 25;
    
    private bool IsWhiteSpace(char ch) => ch == ' ' || (uint)(ch - '\t') <= 4;
    
    private void EmitToken(Token token) => _tokens.Add(token);
    
    private void EmitStringSegment(StringBuilder buffer, int line, int column)
    {
        if (buffer.Length == 0)
            return;

        EmitToken(new Token(TokenType.String, line, column, buffer.ToString()));
        buffer.Clear();
    }
    
    private void ThrowError(int column, string message) => logger.Report(DiagnosticSeverity.Error, message, new SourceSpan(column, _currentLine, _currentColumn, 0, logger.CurrentFile.Value));
    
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
    
    private char Peek(int n = 0)
    {
        int index = _currentIndex + n;
        return index >= input.Length ? '\0' : input[index];
    }
    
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
            case '0':
                esc = '\0';
                break;
            default:
                ThrowError(start, "Invalid escape sequence");
                break;
        }
        return esc;
    }

    private HashSet<string> Keywords()
    {
        if (sourceLanguage == SourceLanguage.A)
            return _aKeywords;
        return _aSharpKeywords;
    }
    
    private HashSet<string> Operators()
    {
        if (sourceLanguage == SourceLanguage.A)
            return _aOperators;
        return _aSharpOperators;
    }
    
    private int OperatorLength() => Operators().Max(o => o.Length);
    
    #endregion
    
    #region Definitions
    
    private readonly HashSet<string> _aKeywords =
    [
        "import",
        "module",
        
        "entity",
        "struct",
        "interface",
        "enum",
        "bitset",
        "fn",
        
        "public",
        "private",
        "internal",
        "extern",
        "export",
        "volatile",
        "readonly",
        "const",
        "static",
        "generic",
        
        "if",
        "else",
        "while",
        "for",
        "foreach",
        "in",
        
        "return",
        "break",
        "continue",
        
        "int",
        "int8",
        "int16",
        "int32",
        "int64",
        "int128",
        
        "uint",
        "uint8",
        "uint16",
        "uint32",
        "uint64",
        "uint128",
        
        "float",
        "float16",
        "float32",
        "float64",
        "float128",
        
        "str",
        "char",
        
        "byte",
        "sbyte",
        "bool",
        "void",

        "true",
        "false",
        "null"
    ];
    
    private readonly HashSet<string> _aOperators =
    [
        "+",  "-",  "*",  "/",  "%",
        "=", "><",
        "+=", "-=", "*=", "/=", "%=",
        "&=", "|=", "^=", "<<=", ">>=",
        "==", "!=", "<", ">", "<=", ">=",
        "|", "^", "&", "~", "<<", ">>",
        "&&", "||", "!", "^^",
        "++", "--",
        "." 
    ];
    
    private readonly HashSet<string> _aSharpKeywords =
    [
        "import",
        "module",
        
        "entity",
        "struct",
        "interface",
        "enum",
        "fn",
        
        "public",
        "private",
        
        "if",
        "else",
        "while",
        "for",
        "foreach",
        "in",
        
        "return",
        "break",
        "continue",
        
        "int",
        "uint",
        "float",
        "str",
        "char",
        
        "byte",
        "sbyte",
        "bool",
        "void",

        "true",
        "false",
        "null"
    ];
    
    private readonly HashSet<string> _aSharpOperators =
    [
        "+",  "-",  "*",  "/",  "%",
        "=",  "+=", "-=", "*=", "/=",
        "==", "!=", "<", ">", "<=", ">=",
        "&&", "||", "!",
        "++", "--",
        "." 
    ];
    
    #endregion
}