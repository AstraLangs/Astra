using Astra.Objects.Enums;
using OperatingSystem = Astra.Objects.Enums.OperatingSystem;

namespace Astra.Objects.Backend;

public class BackendInfo
{
    public BackendType BackendType { get; set; }
    public List<Architecture> SupportedArchitectures { get; set; }
    public List<OperatingSystem> SupportedOperatingSystems { get; set; }
    public List<EmitKind> SupportedOutputFormats { get; set; }
}