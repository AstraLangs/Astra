using System.Runtime.InteropServices;

namespace Astra.Objects.Compiler;

public static class Platform
{
    public static string Current
    {
        get
        {
            string os = OperatingSystem.IsWindows() ? "windows"
                : OperatingSystem.IsLinux() ? "linux"
                : OperatingSystem.IsMacOS() ? "macos"
                : throw new PlatformNotSupportedException();

            string arch = RuntimeInformation.OSArchitecture switch
            {
                Architecture.X86 => "x86",
                Architecture.X64 => "x86_64",
                Architecture.Arm => "arm32",
                Architecture.Arm64 => "aarch64",
                _ => throw new PlatformNotSupportedException()
            };

            return $"{os}-{arch}";
        }
    }
}