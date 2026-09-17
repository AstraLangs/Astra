using Astra.Objects;
using Astra.Objects.Enums;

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
            
            if (token.Value.ToString() is not ("struct" or "entity" or "enum" or "interface"))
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