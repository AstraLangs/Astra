using System.Diagnostics;
using System.Reflection;
using Astra.Objects.Compiler;
using Astra.Objects.Enums;

namespace Astra.Objects.Linker.LLD;

public class LLDLinker : ILinker
{
    private readonly string _linkerPath;
    private CompilerOptions _compilerOptions;
    private ConsoleLogger _logger;

    public LLDLinker(CompilerOptions compilerOptions, ConsoleLogger logger)
    {
        _compilerOptions = compilerOptions;
        _logger = logger;

        _linkerPath = typeof(LLDLinker).Assembly
                          .GetCustomAttributes<AssemblyMetadataAttribute>()
                          .FirstOrDefault(x => x.Key == "LLD_PATH")?.Value 
                      ?? throw new InvalidOperationException("LLD_PATH metadata is missing.");    
        
        if (!File.Exists(_linkerPath))
            throw new FileNotFoundException("LLD linker executable was not found.", _linkerPath);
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

        startInfo.ArgumentList.Add("/machine:x64");
        startInfo.ArgumentList.Add("/subsystem:console");
        startInfo.ArgumentList.Add($"/out:{path}");
        startInfo.ArgumentList.Add("/entry:global_main_int64");
        startInfo.ArgumentList.Add(@"C:\Program Files (x86)\Windows Kits\10\Lib\10.0.26100.0\um\x64\kernel32.lib");
        startInfo.ArgumentList.Add(@"D:\CheatDev\Visual Studio\VC\Tools\MSVC\14.44.35207\lib\x64\libcmt.lib");
        startInfo.ArgumentList.Add(@"C:\Program Files (x86)\Windows Kits\10\Lib\10.0.26100.0\ucrt\x64\libucrt.lib");
        
        foreach (string objectFile in objectFiles)
            startInfo.ArgumentList.Add(objectFile);

        if (libraries != null)
            foreach (string library in libraries)
                startInfo.ArgumentList.Add(library);
        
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
}