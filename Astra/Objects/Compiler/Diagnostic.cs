using Astra.Objects.Parser;

namespace Astra.Objects.Compiler;

public class Diagnostic(DiagnosticSeverity severity, string message, string file, SourceSpan span)
{
    public DiagnosticSeverity Severity = severity;
    public string Message = message;
    public string File = file;
    public SourceSpan Span = span;
}

public enum DiagnosticSeverity
{
    Info,
    Warning,
    Error
}