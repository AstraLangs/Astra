using System.Diagnostics;
using System.Reflection;
using Astra.Objects.Compiler;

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
        
        foreach (var objectFile in objectFiles)
            Console.WriteLine(objectFile);

        startInfo.ArgumentList.Add("/machine:x64");
        startInfo.ArgumentList.Add("/subsystem:console");
        startInfo.ArgumentList.Add($"/out:{_compilerOptions.OutputPath}");

        foreach (string objectFile in objectFiles)
            startInfo.ArgumentList.Add(objectFile);

        if (libraries != null)
            foreach (string library in libraries)
                startInfo.ArgumentList.Add(library);
        
        using Process process = new();
        process.StartInfo = startInfo;

        process.Start();

        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
        Task<string> stderr = process.StandardError.ReadToEndAsync();

        await process.WaitForExitAsync();

        string output = await stdout;
        string error = await stderr;

        if (!string.IsNullOrWhiteSpace(output))
            Console.WriteLine(output);

        if (!string.IsNullOrWhiteSpace(error))
            Console.Error.WriteLine(error);

        return process.ExitCode == 0;
    }
}