using System.Runtime.CompilerServices;
using Astra.Objects;

namespace Astra;

public ref struct Lexer(string input)
{
    private readonly ReadOnlySpan<char> _source = input.AsSpan();

    private readonly Token[] _tokens = new Token[input.Length / 4];
    public int TokenCount = 0;
    
    private int _currentIndex;
    private int _currentLine = 1;
    private int _currentLineStartIndex = 0;

    public Token[] Tokenize()
    {
        while (_currentIndex < input.Length)
        {
            char c = _source[_currentIndex];

            if (IsLetter(c) || c == '_') ReadIdentifier();
            else if (IsDigit(c)) ReadNumber();
            else if (IsWhiteSpace(c)) HandleWhitespace(c);
            else if (c == '\'') ReadChar();
            else if (c == '"') ReadString();
            else if (c == '/')
            {
                if (_source[_currentIndex + 1] == '/') ReadComment();
                else ReadOperator();
            }
            else if (c == '(' || c == ')' || c == '[' || c == ']' || c == '{' || c == '}' || c == ';' || c == ',')
            {
                EmitToken(new Token(TokenType.Punctuation, _currentIndex, 1, _currentLine, _currentLineStartIndex));                
                _currentIndex++;
            }
            else ReadOperator();
        }

        EmitToken(new Token(TokenType.Eof, _currentIndex, 0, _currentLine, _currentLineStartIndex));

        return _tokens;
    }

    private void ReadIdentifier()
    {
        int startIndex = _currentIndex;
        while (true)
        {
            char ch = _source[_currentIndex];
            if (!(IsLetter(ch) || IsDigit(ch)) && ch != '_')
                break;
            _currentIndex++;
        }

        int length = _currentIndex - startIndex;

        EmitToken(IsKeyword(startIndex, length)
            ? new Token(TokenType.Keyword, startIndex, length, _currentLine, _currentLineStartIndex)
            : new Token(TokenType.Identifier, startIndex, length, _currentLine, _currentLineStartIndex));
    }

    private void ReadNumber()
    {
        int startIndex = _currentIndex;
        bool hasDot = false;

        Suffix suffix = Suffix.None;

        while (true)
        {
            char ch = _source[_currentIndex];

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
                _currentIndex++;
                break;
            }

            if (!IsDigit(ch) && ch != '.')
                break;

            if (ch == '.')
            {
                if (hasDot) ThrowError(startIndex - _currentLineStartIndex, $"Cannot have more than one dot");
                hasDot = true;
            }

            _currentIndex++;
        }

        int length = _currentIndex - startIndex;

        ReadOnlySpan<char> buffer = _source.Slice(startIndex, length);

        if (buffer.EndsWith('.'))
            ThrowError(startIndex - _currentLineStartIndex, $"Number must not end with '.'");

        EmitToken(new Token(TokenType.Number, startIndex, length, _currentLine, _currentLineStartIndex, suffix));
    }

    private void ReadString()
    {
        int startIndex = _currentIndex;

        _currentIndex++;
        while (_currentIndex < input.Length)
        {
            if (_source[_currentIndex++] != '"') continue;
            int length = _currentIndex - startIndex;
            EmitToken(new Token(TokenType.String, startIndex, length, _currentLine, _currentLineStartIndex));
            return;
        }

        ThrowError(startIndex - _currentLineStartIndex, "Unterminated string (reached EOF)");
    }

    private void ReadChar()
    {
        int startIndex = _currentIndex;

        _currentIndex++;

        if (_currentIndex >= input.Length)
            ThrowError(startIndex - _currentLineStartIndex, "Unterminated char");

        if (_source[_currentIndex++] == '\\') _currentIndex++;

        if (_source[_currentIndex] != '\'')
            ThrowError(startIndex - _currentLineStartIndex, "Char must contain exactly one character");

        _currentIndex++;

        int length = _currentIndex - startIndex;
        EmitToken(new Token(TokenType.Char, startIndex, length, _currentLine, _currentLineStartIndex));
    }

    private void ReadComment()
    {
        _currentIndex++;
        _currentIndex++;
        while (_currentIndex < input.Length)
        {
            char c = _source[_currentIndex];

            if (c == '\n')
                break;

            _currentIndex++;
        }
    }

    private void ReadOperator()
    {
        int startIndex = _currentIndex;
        char c = _source[_currentIndex];

        switch (c)
        {
            case '+':
                if (_source[_currentIndex + 1] == '+' || _source[_currentIndex + 1] == '=') _currentIndex += 2;
                else _currentIndex++;
                break;
            case '-':
                if (_source[_currentIndex + 1] == '-' || _source[_currentIndex + 1] == '=') _currentIndex += 2;
                else
                    _currentIndex++;
                break;
            case '*':
            case '/':
                if (_source[_currentIndex + 1] == '=') _currentIndex += 2;
                else _currentIndex++;
                break;
            case '%':
                _currentIndex++;
                break;
            case '=':
            case '!':
            case '<':
            case '>':
                if (_source[_currentIndex + 1] == '=') _currentIndex += 2;
                else _currentIndex++;
                break;
            case '&':
                if (_source[_currentIndex + 1] == '&') _currentIndex += 2;
                else _currentIndex++;
                break;
            case '|':
                if (_source[_currentIndex + 1] == '|') _currentIndex += 2;
                else _currentIndex++;
                break;
            case '.':
                _currentIndex++;
                break;
            default:
                ThrowError(startIndex - _currentLineStartIndex, "Invalid operator");
                break;
        }

        EmitToken(new Token(TokenType.Operator, startIndex, _currentIndex - startIndex, _currentLine,
            _currentLineStartIndex));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool IsDigit(char ch) => (uint)(ch - '0') <= 9;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool IsLetter(char ch) => (uint)((ch | 32) - 'a') <= 25;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool IsWhiteSpace(char ch) => ch == ' ' || (uint)(ch - '\t') <= 4;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void EmitToken(Token token) => _tokens[TokenCount++] = token;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ThrowError(int column, string message)
    {
        Console.Error.WriteLine($"Lexing error at line {_currentLine}, column {column} \n{message}");
        Environment.Exit(1);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool IsKeyword(int start, int length)
    {
        switch (length)
        {
            case 2:
                return (_source[start] == 'i' && _source[start + 1] == 'f')
                       || (_source[start] == 'f' && _source[start + 1] == 'n');

            case 3:
                return (_source[start] == 'f' && _source[start + 1] == 'o' && _source[start + 2] == 'r')
                       || (_source[start] == 'i' && _source[start + 1] == 'n' && _source[start + 2] == 't')
                       || (_source[start] == 's' && _source[start + 1] == 't' && _source[start + 2] == 'r');

            case 4:
                return (_source[start] == 't' && _source[start + 1] == 'y' && _source[start + 2] == 'p' &&
                        _source[start + 3] == 'e')
                       || (_source[start] == 'e' && _source[start + 1] == 'l' && _source[start + 2] == 's' &&
                           _source[start + 3] == 'e')
                       || (_source[start] == 'f' && _source[start + 1] == 'r' && _source[start + 2] == 'e' &&
                           _source[start + 3] == 'e')
                       || (_source[start] == 'b' && _source[start + 1] == 'o' && _source[start + 2] == 'o' &&
                           _source[start + 3] == 'l')
                       || (_source[start] == 'c' && _source[start + 1] == 'h' && _source[start + 2] == 'a' &&
                           _source[start + 3] == 'r')
                       || (_source[start] == 't' && _source[start + 1] == 'r' && _source[start + 2] == 'u' &&
                           _source[start + 3] == 'e')
                       || (_source[start] == 'n' && _source[start + 1] == 'u' && _source[start + 2] == 'l' &&
                           _source[start + 3] == 'l');

            case 5:
                return (_source[start] == 'w' && _source[start + 1] == 'h' && _source[start + 2] == 'i' &&
                        _source[start + 3] == 'l' && _source[start + 4] == 'e')
                       || (_source[start] == 'b' && _source[start + 1] == 'r' && _source[start + 2] == 'e' &&
                           _source[start + 3] == 'a' && _source[start + 4] == 'k')
                       || (_source[start] == 'f' && _source[start + 1] == 'l' && _source[start + 2] == 'o' &&
                           _source[start + 3] == 'a' && _source[start + 4] == 't')
                       || (_source[start] == 'f' && _source[start + 1] == 'a' && _source[start + 2] == 'l' &&
                           _source[start + 3] == 's' && _source[start + 4] == 'e');

            case 6:
                return (_source[start] == 'i' && _source[start + 1] == 'm' && _source[start + 2] == 'p' &&
                        _source[start + 3] == 'o' && _source[start + 4] == 'r' && _source[start + 5] == 't')
                       || (_source[start] == 'm' && _source[start + 1] == 'o' && _source[start + 2] == 'd' &&
                           _source[start + 3] == 'u' && _source[start + 4] == 'l' && _source[start + 5] == 'e')
                       || (_source[start] == 'r' && _source[start + 1] == 'e' && _source[start + 2] == 't' &&
                           _source[start + 3] == 'u' && _source[start + 4] == 'r' && _source[start + 5] == 'n');

            case 8:
                return _source[start] == 'c'
                       && _source[start + 1] == 'o'
                       && _source[start + 2] == 'n'
                       && _source[start + 3] == 't'
                       && _source[start + 4] == 'i'
                       && _source[start + 5] == 'n'
                       && _source[start + 6] == 'u'
                       && _source[start + 7] == 'e';

            default:
                return false;
        }
    }
    
    private void HandleWhitespace(char c)
    {
        if (c == '\n')
        {
            _currentLine++;
            _currentLineStartIndex = _currentIndex;
        }

        _currentIndex++;
    }
}