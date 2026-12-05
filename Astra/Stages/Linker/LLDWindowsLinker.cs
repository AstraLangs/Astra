using System.Diagnostics;
using System.Reflection;
using Astra.Objects.Compiler;
using Astra.Objects.Enums;
using Astra.Objects.Interfaces;

namespace Astra.Objects.Linker.LLD;

public class LLDWindowsLinker : ILinker
{
    private readonly string _linkerPath;
    private CompilerOptions _compilerOptions;
    private ConsoleLogger _logger;

    public LLDWindowsLinker(CompilerOptions compilerOptions, ConsoleLogger logger)
    {
        _compilerOptions = compilerOptions;
        _logger = logger;

        _linkerPath = typeof(LLDWindowsLinker).Assembly
                          .GetCustomAttributes<AssemblyMetadataAttribute>()
                          .FirstOrDefault(x => x.Key == "LLD_PATH")?.Value 
                      ?? throw new InvalidOperationException("LLD_PATH metadata is missing.");
        
        if (!File.Exists(_linkerPath))
            throw new FileNotFoundException("LLD linker executable was not found.", _linkerPath);
        
        _logger.Debug($"LLD linker path: {_linkerPath}");
    }

    public async Task<bool> Link(IEnumerable<string> objectFiles, IEnumerable<string>? libraries = null)
    {
        ProcessStartInfo startInfo = new()
        {
            FileName = _linkerPath,
            WorkingDirectory = Environment.CurrentDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        
        string path = Path.Combine(_compilerOptions.OutputPath, _compilerOptions.OutputFile + ".exe");

        startInfo.ArgumentList.Add($"/machine:{GetLLDMachine()}");
        startInfo.ArgumentList.Add($"/subsystem:{_compilerOptions.Target.WindowsSubsystem}");
        startInfo.ArgumentList.Add($"/out:{path}");
        startInfo.ArgumentList.Add("/entry:global_Main_int32_stringPtr");
        
        startInfo.ArgumentList.Add(@"/LIBPATH:""D:\CheatDev\Visual Studio\VC\Tools\MSVC\14.44.35207\lib\x64""");
        startInfo.ArgumentList.Add(@"/LIBPATH:""C:\Program Files (x86)\Windows Kits\10\Lib\10.0.26100.0\ucrt\x64""");
        startInfo.ArgumentList.Add(@"/LIBPATH:""C:\Program Files (x86)\Windows Kits\10\Lib\10.0.26100.0\um\x64""");
        
        startInfo.ArgumentList.Add("ucrt.lib");
        startInfo.ArgumentList.Add("vcruntime.lib");
        startInfo.ArgumentList.Add("msvcrt.lib");
        startInfo.ArgumentList.Add("oldnames.lib");
        startInfo.ArgumentList.Add("kernel32.lib");
        
        startInfo.ArgumentList.Add(@"D:\Projects\CLion\AstraCLib\cmake-build-release-visual-studio\AstraCLib.lib");
        
        foreach (string objectFile in objectFiles)
            startInfo.ArgumentList.Add(objectFile);

        if (libraries != null)
            foreach (string library in libraries)
                startInfo.ArgumentList.Add(library);
        
        foreach (var args in startInfo.ArgumentList)
            Console.WriteLine($"lld: {args}");
        
        using Process process = new();
        process.StartInfo = startInfo;

        if (!process.Start())
            _logger.Report(DiagnosticSeverity.Error,"Failed to start LLD.");
        
        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
        Task<string> stderr = process.StandardError.ReadToEndAsync();

        await process.WaitForExitAsync();

        string output = await stdout;
        string error = await stderr;
        
        if (!string.IsNullOrWhiteSpace(output))
            _logger.Info(output);

        if (!string.IsNullOrWhiteSpace(error))
            _logger.Report(DiagnosticSeverity.Error, error);

        _logger.Debug($"LLD exit code: {process.ExitCode}");
        return process.ExitCode == 0;
    }
    
    #region Helpers
    
    private string GetLLDMachine()
    {
        return _compilerOptions.Target.Arch switch
        {
            Architecture.i386   => "X86",
            Architecture.x86_64 => "X64",
            Architecture.Arm32  => "ARM",
            Architecture.Arm64  => "ARM64",

            _ => throw new NotSupportedException(
                $"Architecture '{_compilerOptions.Target.Arch}' is not supported by LLD.")
        };
    }
    
    #endregion
}