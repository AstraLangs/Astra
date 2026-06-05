using Astra;
using Astra.Objects;

class Program
{
    private static void Main(string[] args)
    {
        string code = File.ReadAllText(args[0]);
    
        Lexer lexer = new Lexer(code);
        List<Token> tokens = lexer.Tokenize();
        
        Parser parser = new Parser(tokens);
        List<AstNode> ast = parser.ParseProgram();
    }   
}