using System.Diagnostics;
using Astra.Objects.Enums;
using Astra.Objects.Parser;

namespace Astra.Objects.Compiler;

public class ConsoleLogger ()
{
    public readonly AsyncLocal<string> CurrentFile = new();
    public int errorCount => _diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Count();
    
    private readonly object _lock = new();
    private bool _verbose = false;
    private List<Diagnostic> _diagnostics = [];
    private Dictionary<string, Dictionary<string, TimeSpan>> _timings = [];

    public void SetVerbose(bool verbose)
    {
        _verbose = verbose;
    }
    
    public void Info(string msg)
    {
        Write($"[info] {msg}");
    }

    public void Debug(string msg)
    {
        if (!_verbose)
            return;
        
        Write($"[debug] {msg}");
    }

    private void Write(string msg)
    {
        string file = CurrentFile.Value ?? "Compiler";

        lock (_lock)
            foreach (string line in msg.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
                Console.WriteLine($"{file}: {line}");
    }

    public void Report(DiagnosticSeverity severity, string msg, SourceSpan? span = null)
    {
        lock (_lock) 
            _diagnostics.Add(new Diagnostic(severity, msg, CurrentFile.Value, span));
    }
    
    public void PrintDiagnostics()
    {
        Diagnostic[] diagnostics;

        lock (_lock)
            diagnostics = _diagnostics.ToArray();

        Console.WriteLine("\nDiagnostics:");

        foreach (var diagnostic in diagnostics)
        {
            string output = "";
            if (diagnostic.Span != null)
                output = $"{diagnostic.Span.FileName}:" + $"{diagnostic.Span.StartLine}:" + $"{diagnostic.Span.StartColumn}: ";
            Console.WriteLine(
                output + $"[{diagnostic.Severity.ToString().ToLower()}] " +
                diagnostic.Message);
        }
    }
    
    public void ResetFile() => CurrentFile.Value = null;
    public void SetFile(string file) => CurrentFile.Value = file;

    public IDisposable Measure(string name) => new TimingScope(this, name);
    
    private void RecordTiming(string name, TimeSpan time)
    {
        lock (_lock)
        {
            if (!_timings.TryGetValue(CurrentFile.Value, out var timings))
            {
                timings = new Dictionary<string, TimeSpan>();
                _timings[CurrentFile.Value] = timings;
            }

            timings[name] = time;
        }
    }

    public void PrintTimings()
    {
        if (!_verbose)
            return;
        
        lock (_lock)
        {
            Console.WriteLine("\nTiming:");

            foreach (var (file, timings) in _timings)
            {
                Console.WriteLine($"  {file}:");

                foreach (var (stage, time) in timings)
                    Console.WriteLine($"    {stage,-20} {time.TotalMilliseconds:F2} ms");
            }
        }
    }
    
    private sealed class TimingScope(ConsoleLogger logger, string name) : IDisposable
    {
        private readonly Stopwatch _stopwatch = Stopwatch.StartNew();

        public void Dispose()
        {
            _stopwatch.Stop();
            logger.RecordTiming(name, _stopwatch.Elapsed);
        }
    }
}