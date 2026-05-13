using Astra;
using Astra.Objects;

class Program
{ 
    private static void Main(string[] args)
    {
        string source = File.ReadAllText(args[0]);
    
        Lexer lexer = new Lexer(source);
        List<Token> tokens = lexer.Tokenize();
        Parser parser = new Parser(tokens, source);
        //var ast = parser.ParseProgram();
    }   
}