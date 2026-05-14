using System.Diagnostics;
using Astra;
using Astra.Objects;

class Program
{
    private static void Main(string[] args)
    {
        string source = File.ReadAllText(args[0]);

        for (int i = 0; i < 10; i++)
            _ = new Lexer(source).Tokenize();

        double totalUs = 0;
        double peakUs = double.MaxValue;
        double peakTps = 0;

        int tokenCount = 0;

        for (int i = 0; i < 100; i++)
        {
            var lexer = new Lexer(source);

            long start = Stopwatch.GetTimestamp();

            var tokens = lexer.Tokenize();

            long end = Stopwatch.GetTimestamp();

            double elapsedUs =
                (end - start) * 1_000_000.0 / Stopwatch.Frequency;

            totalUs += elapsedUs;
            tokenCount = lexer.TokenCount;

            double tps = lexer.TokenCount / (elapsedUs / 1_000_000.0);

            if (tps > peakTps)
            {
                peakTps = tps;
                peakUs = elapsedUs;
            }
        }

        double avgUs = totalUs / 100.0;
        double avgTps = tokenCount / (avgUs / 1_000_000.0);

        Console.WriteLine($"Peak: {peakUs:F1}us @ {peakTps:N0} t/s");
        Console.WriteLine($"Average: {avgUs:F1}us @ {avgTps:N0} t/s");
    }
}