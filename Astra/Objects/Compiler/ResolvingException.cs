using Astra.Objects.Enums;
using Astra.Objects.Parser;

namespace Astra.Objects.Compiler;

public class ResolvingException(DiagnosticSeverity severity, string message) : Exception(message)
{
    public DiagnosticSeverity Severity = severity;
}