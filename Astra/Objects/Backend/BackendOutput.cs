using Astra.Objects.Enums;

namespace Astra.Objects.Backend;

public class BackendOutput(string moduleName, OutputLanguage language, byte[] output)
{
    public string ModuleName = moduleName;
    public OutputLanguage Language = language;
    public byte[] Output = output;
}