using Astra;

class Program
{
    private static void Main(string[] args)
    {
        char[] code = File.ReadAllText(args[0]).ToCharArray();
    
        Console.WriteLine(code);
        Lexer lexer = new Lexer(code);
    }   
}