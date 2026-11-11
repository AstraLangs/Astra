using Astra.Objects.Enums;

namespace Astra.Objects.Backend;

public class BackendResult(List<BackendOutput> result, int exitCode = 0)
{
    public List<BackendOutput>? Result = result;
    public int ExitCode = exitCode;
}