using Astra.Objects.Enums;
using Astra.Objects.Parser;

namespace Astra.Objects.Compiler;

public class ResolvingException(DiagnosticSeverity severity, string message, SourceSpan span = null) : Exception(message)
{
    public DiagnosticSeverity Severity = severity;
    public SourceSpan Span = span;
}