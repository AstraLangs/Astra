using Astra.Objects;
using Newtonsoft.Json;

namespace Astra;

public class Lexer
{
    public Lexer(string input) => Tokenize(input);

    private List<Token> Tokens = [];
    
    HashSet<string> keywords =
    [
        "fn",
        "int",
        "str",
        "bool",
        "float",
        "char"
    ];
    
    private string source;
    private int currentIndex = 0;
    private int currentLine = 1;
    
    private void Tokenize(string src)
    {
        source = src;
        while (currentIndex < src.Length)
        {
            char ch = source[currentIndex];

            if (char.IsLetter(ch) || ch == '_')
                ReadIdentifier();
            else if (char.IsDigit(ch))
                ReadNumber();
            else if (char.IsWhiteSpace(ch))
            {
                if (ch == '\n')
                    currentLine++;
                currentIndex++;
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
                    if (source[currentIndex + 1] == '/')
                        ReadComment();
                    else 
                        ReadOperator();
                    break;
                case '(' or ')' or '[' or ']' or '{' or '}' or ';':
                    EmitToken(new Token(TokenType.Punctuation, ch.ToString(), currentLine));
                    currentIndex++;
                    break;
                default:
                    ReadOperator();
                    break;
            } 
        }
        
        var json = JsonConvert.SerializeObject(Tokens,
            Formatting.Indented,
            new JsonSerializerSettings
            {
                TypeNameHandling = TypeNameHandling.Auto
            });

        Console.WriteLine(json);
    }

    private void ReadIdentifier()
    { 
        int startIndex = currentIndex;
        while (currentIndex < source.Length)
        {
            char ch = source[currentIndex];
            if (!char.IsLetterOrDigit(ch) && ch != '_')
                break;
            currentIndex++;
        }

        string buffer = source[startIndex..currentIndex];
        
        EmitToken(keywords.Contains(buffer)
            ? new Token(TokenType.Keyword, buffer, currentLine)
            : new Token(TokenType.Identifier, buffer, currentLine));
    }

    private void ReadNumber()
    {
        int startIndex = currentIndex;
        bool hasDot = false;
        
        while (currentIndex < source.Length)
        {
            char ch = source[currentIndex];
            if (!char.IsDigit(ch) && ch != '.')
                break;

            if (ch == '.')
            {
                if (hasDot) ThrowError($"Cannot have more than one dot (line: {currentLine})");
                hasDot = true;
            }
            
            currentIndex++;
        }
        
        string buffer = source[startIndex..currentIndex];

        EmitToken(new Token(TokenType.Number, buffer, currentLine));
    }

    private void ReadString()
    {
        int startIndex = ++currentIndex;
        
        while (currentIndex < source.Length)
        {
            char ch = source[currentIndex];
            currentIndex++;
            if (ch == '"')
                break;
        }
        
        string buffer = source[startIndex..(currentIndex - 1)];

        EmitToken(new Token(TokenType.String, buffer, currentLine));
    }

    private void ReadChar()
    {
        int startIndex = ++currentIndex;
        
        while (currentIndex < source.Length)
        {
            char ch = source[currentIndex++];
            if (ch == '\'')
                break;
        }
        
        string buffer = source[startIndex..(currentIndex - 1)];

        EmitToken(new Token(TokenType.Char, buffer, currentLine));
    }

    private void ReadComment()
    {
        int startIndex = currentIndex;
        
        while (currentIndex < source.Length)
        {
            char ch = source[currentIndex++];
            if (ch == '\n')
            {
                currentLine++;
                break;
            }
        }
    }

    private void ReadOperator()
    {
        int startIndex = currentIndex;
        
        while (currentIndex < source.Length)
        {
            char ch = source[currentIndex];
            if (!char.IsSymbol(ch) && !char.IsPunctuation(ch))
                break;
            currentIndex++;
        }
        
        string buffer = source[startIndex..currentIndex];

        EmitToken(new Token(TokenType.Operator, buffer, currentLine)); 
    }

    private void EmitToken(Token token)
    {
        Tokens.Add(token);
        Console.WriteLine($"Token {token.type}");
    }

    private void ThrowError(string message) => throw new Exception(message);
}