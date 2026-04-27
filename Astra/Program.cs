using Astra;

class Program
{
    private static void Main(string[] args)
    {
        string code = File.ReadAllText(args[0]);
    
        Lexer lexer = new Lexer(code);
    }   
}