using Astra.Objects.Enums;
using OperatingSystem = Astra.Objects.Enums.OperatingSystem;

namespace Astra.Objects.Compiler;

public class Target
{
    public OperatingSystem OS;
    public Architecture Arch;
    public int IntWidth;

    public Target(string target)
    {
        string[] parts = target.Split("-");
        
        if (parts.Length != 2)
            throw new ArgumentException($"Invalid target '{target}'.");
        
        OS = parts[0] switch
        {
            "win" => OperatingSystem.Windows,
            "linux" => OperatingSystem.Linux,
            "mac" => OperatingSystem.Mac,
            "embedded" => OperatingSystem.Embedded,
            _ => throw new ArgumentException($"Unknown operating system '{parts[0]}'.")
        };
        
        Arch = parts[1] switch
        {
            "x86"   => Architecture.x86,
            "x86_64" => Architecture.x86_64,
            "aarch32" => Architecture.AArch32,
            "aarch64" => Architecture.AArch64,
            _ => throw new ArgumentException($"Unknown architecture '{parts[1]}'.")
        };

        IntWidth = Arch switch
        {
            Architecture.x86 => 32,
            Architecture.x86_64 => 64,
            Architecture.AArch32 => 32,
            Architecture.AArch64 => 64,
            _ => throw new ArgumentException($"Unknown architecture '{parts[1]}'."),
        };
    }
    
    public override string ToString()
    {
        string os = OS switch
        {
            OperatingSystem.Windows => "win",
            OperatingSystem.Linux => "linux",
            OperatingSystem.Mac => "mac",
            OperatingSystem.Embedded => "embedded",
            _ => throw new InvalidOperationException()
        };

        string arch = Arch switch
        {
            Architecture.x86 => "x86",
            Architecture.x86_64 => "x86_64",
            Architecture.AArch32 => "arm32",
            Architecture.AArch64 => "arm64",
            _ => throw new InvalidOperationException()
        };

        return $"{os}-{arch}";
    }
}