using Astra;
using Astra.Objects;

class Program
{
    public static DateTime Dt;

    private static void Main(string[] args)
    {
        Dt = DateTime.Now;
        string code = File.ReadAllText(args[0]);
    
        Lexer lexer = new Lexer(code);
        List<Token> tokens = lexer.Tokenize();
        Parser parser = new Parser(tokens);
        //var ast = parser.ParseProgram();
    }   
}