using Astra.Objects;

namespace Astra;

public class Lexer
{
    public Lexer(char[] source) => Tokenize(source);

    private Token[] Tokens = [];
    
    private void Tokenize(char[] code)
    {
        int i = 0;
        string buffer = string.Empty;
        while (i < code.Length)
        {
            buffer += code[i];
            CharType type = GetCharType(code[i]);
            int j = i + 1;
            while (j < code.Length)
            {
                CharType nextType = GetCharType(code[j]);
                if (type == nextType)
                {
                    buffer += code[j];
                    j++;
                }
                else
                {
                    ToToken(buffer);
                    buffer = string.Empty;
                    i = j;
                    break;
                }
            }

            i++;
        }
        Console.WriteLine(buffer);
    }

    private enum CharType
    {
        Digit,
        Whitespace,
        Letter,
        Punctuation,
        Symbol,
    }

    void ToToken(string tokenStr)
    {
        Token token = new Token();

        switch (tokenStr)
        {
            case "int":
            case "fn":
            case "string":
                token = new Token(TokenType.Keyword, tokenStr);
        }
    }
    
    CharType GetCharType(char c) => c switch
    {
        _ when char.IsDigit(c) => CharType.Digit,
        _ when char.IsLetter(c) => CharType.Letter,
        _ when char.IsPunctuation(c) => CharType.Punctuation,
        _ when char.IsSymbol(c) => CharType.Symbol,
        _ when char.IsWhiteSpace(c) => CharType.Whitespace,
        _ => throw new ArgumentOutOfRangeException()
    };
}