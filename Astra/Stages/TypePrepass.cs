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
            
            Console.WriteLine($"{token.Type}: '{token.Value}'");
            
            if (token.Type != TokenType.Keyword)
                continue;
            
            Console.WriteLine($"Found keyword: '{token.Value}'");
            
            if (token.Value.ToString() is not ("entity" or "struct" or "interface" or "enum" or "bitset"))
                continue;
            
            if (i + 1 >= tokens.Count)
                continue;
            
            Token name = tokens[i + 1];
            
            Console.WriteLine($"Name token: {name.Type} '{name.Value}'");

            if (name.Type == TokenType.Identifier)
            {
                types.Add(name.Value.ToString());
                Console.WriteLine($"ADDED TYPE: '{name.Value}'");
            }
            
        }
        
        return types;
    }
}