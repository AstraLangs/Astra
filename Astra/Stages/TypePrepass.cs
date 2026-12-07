using Astra.Objects;
using Astra.Objects.Enums;
using Astra.Objects.Lexer;

namespace Astra.Stages;

public class TypePrepass(List<Token> tokens)
{
    public HashSet<string> Run()
    {
        HashSet<string> types = [];

        for (int i = 0; i < tokens.Count; i++)
        {
            Token token = tokens[i];
            
            if (token.Type != TokenType.Keyword)
                continue;
            
            if (token.Value.ToString() is not ("entity" or "struct" or "interface" or "enum" or "bitset"))
                continue;
            
            if (i + 1 >= tokens.Count)
                continue;
            
            Token name = tokens[i + 1];
            

            if (name.Type == TokenType.Identifier)
                types.Add(name.Value.ToString());
        }
        
        return types;
    }
}