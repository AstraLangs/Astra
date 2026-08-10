using Astra;
using Astra.Objects;
using Newtonsoft.Json;

class Program
{
    private static void Main(string[] args)
    {
        string code = File.ReadAllText(args[0]);
    
        Lexer lexer = new Lexer(code);
        List<Token> tokens = lexer.Tokenize();
        
        TypePrepass prepass = new TypePrepass(tokens);
        HashSet<string> knownTypes = prepass.Run();
        
        Parser parser = new Parser(tokens, knownTypes);
        List<AstNode> ast = parser.ParseProgram();
        
        var json = JsonConvert.SerializeObject(ast,
            Formatting.Indented,
            new JsonSerializerSettings
            {
                TypeNameHandling = TypeNameHandling.Auto
            });
        Console.Write(json);
    }   
}