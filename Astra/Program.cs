using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using Astra.Objects;
using Astra.Objects.Backend;
using Astra.Objects.Backend.LLVM;
using Astra.Objects.Compiler;
using Astra.Objects.Enums;
using Astra.Objects.Interfaces;
using Astra.Objects.Lexer;
using Astra.Objects.Linker;
using Astra.Objects.Parser;
using Astra.Objects.Semantic;
using Astra.Objects.TypeSystem;
using Astra.Stages;
using Astra.Stages.Backend.LLVM;
using Astra.Stages.Linker;

namespace Astra;

class Program
{
    private static readonly string Version = AstraVersion.Version;
    private static readonly string Channel = AstraVersion.Channel;

    private static ConsoleLogger _logger = null!;
    
    public static List<ModuleNode> KnownImports = [];
    
    private static async Task Main(string[] args)
    {
        try
        {
            _logger = new ConsoleLogger();
            
            switch (args[0])
            {
                case "update":
                    await UpdateCompiler(args);
                    return;
                case "verify":
                    await UpdateCompiler(args, true);
                    return;
            }

            ParseArgs(args, out List<SourceObject> sourceObjects, out CompilerOptions options, out bool continueCompilation);
                
            if (!continueCompilation)
                return;
            
            _logger.Debug($"Astra Compiler v{Version} ({Channel})");
            _logger.Debug($"Host: {RuntimeInformation.OSDescription} {RuntimeInformation.OSArchitecture}");
            _logger.Debug($"Target: {options.Target.ToLLVMTriple()}");
            _logger.Debug($"Backend: {options.BackendType}");
            _logger.Debug($"Linker: {options.LinkerType}");
            _logger.Debug($"Optimization Level: {options.Optimization}");
            _logger.Debug($"Emit Kind: {options.Emit}");
            _logger.Debug($"Working Directory: {Path.GetDirectoryName(args[0])}");

            ResolveKnownImports();
            await RunCompiler(sourceObjects, options);
        }
        catch (Exception ex)
        {
            _logger.Report(DiagnosticSeverity.Error, ex.Message);
        }
        finally
        {
            _logger.PrintDiagnostics();
        }
    }
    
    private static async Task RunCompiler(List<SourceObject> sourceObjects, CompilerOptions options)
    {
        _logger.Info($"Compiling {sourceObjects.Count} source file/s");
        Stopwatch timer = Stopwatch.StartNew();

        try
        {
            List<Task<TokenizedSource>> TokenizeTasks = sourceObjects.Where(o => o.Language != SourceLanguage.Asm && o.Language != SourceLanguage.Object).Select(sourceObject =>
                Task.Run(() =>
                {
                    List<Token> tokens = TokenizeSource(sourceObject, options, out HashSet<string> knownTypes);
                
                    return new TokenizedSource(sourceObject, tokens, knownTypes);
                })).ToList();
            
            TokenizedSource[] tokenizeResult = await Task.WhenAll(TokenizeTasks);

           if (_logger.errorCount > 0 || options.Emit == EmitKind.Tokens)
               return; 

            HashSet<string> knownTypes = [];
            
            foreach (TokenizedSource tokenizedSource in tokenizeResult)
                knownTypes.UnionWith(tokenizedSource.KnownTypes);
            
            List<Task<List<AstNode>>> ParseTasks = tokenizeResult.Select(source =>
                Task.Run(() =>
                {
                    ParseSources(source, knownTypes, options, out List<AstNode> ast);

                    return ast;
                })).ToList();
            
            List<List<AstNode>> parseResult = (await Task.WhenAll(ParseTasks)).ToList();
            
            if (_logger.errorCount > 0 || options.Emit == EmitKind.AST)
                return; 
            
            await Compile(sourceObjects, parseResult, options);
        }
        finally
        {
            timer.Stop();
            
            _logger.ResetFile();
            _logger.Info($"Done in {timer.ElapsedMilliseconds}ms");
            
            _logger.PrintTimings();
        }
    }

    private static async Task Compile(List<SourceObject> sourceObjects, List<List<AstNode>> asts, CompilerOptions options)
    {
        _logger.SetFile(options.OutputFile);

        AstMerger merger = new(asts, _logger);
        ProgramNode mergedAst;
        
        _logger.Debug("Starting AST merging");

        using (_logger.Measure("Merging"))
            mergedAst = merger.Merge();
        
        _logger.Debug("AST merging done");

        if (_logger.errorCount > 0)
            return; 
        
        if (options.Emit == EmitKind.Merged_AST)
        {
            Emit(mergedAst, options, options.OutputFile);
            return;
        }    
        
        SemanticAnalyzer semantic = new(mergedAst, _logger, options);
        SemanticResult semanticResult;
        
        _logger.Debug("Starting semantic analysis");

        using (_logger.Measure("Semantic"))
            semanticResult = semantic.Analyze();     
        
        _logger.Debug("Semantic analysis done");

        if (_logger.errorCount > 0)
            return; 
        
        if (options.Emit == EmitKind.Validated_AST)
        {
            Emit(semanticResult, options, options.OutputFile);
            return;
        }
        
        BackendContext backendContext = new()
        {
            SemanticResult = semanticResult,
            CompilerOptions = options,
            ConsoleLogger = _logger
        };
        
        if (options.BackendType == BackendType.LLVM)
            await ExecuteBackend(new LLVMBackend(backendContext), sourceObjects, options);
        else
            throw new NotImplementedException();
    }

    private static async Task ExecuteBackend(IBackend backend, List<SourceObject> sourceObjects, CompilerOptions options)
    {
        _logger.Debug("Starting AST lowering to IR");
        
        int codeGenExit;
        using (_logger.Measure("Backend"))
            codeGenExit = backend.Compile();
        
        _logger.Debug($"Backend ({options.BackendType.ToString()}) execution result code: {codeGenExit}");
        
        if (_logger.errorCount > 0)
            return; 
        
        _logger.Debug("Starting Optimization passes");
        
        int optimizedCodeGenExit;
        using (_logger.Measure("Optimization"))
            optimizedCodeGenExit = backend.Optimize();
        
        _logger.Debug($"Optimization result code: {optimizedCodeGenExit}");
        
        if (_logger.errorCount > 0)
            return; 
        
        BackendResult backendResult;
        using (_logger.Measure("Emission"))
            backendResult = backend.Emit();
        
        if (_logger.errorCount > 0)
            return; 

        if (options.Emit is EmitKind.IR or EmitKind.Bitcode or EmitKind.Assembly or EmitKind.Object)
        {
            foreach (BackendOutput output in backendResult.Result)
                Emit(output, options, output.ModuleName);
            return;
        }
        
        List<string> objectFiles = [];
        if (options.Emit is EmitKind.StaticLibrary or EmitKind.DynamicLibrary or EmitKind.Exe)
        {
            foreach (BackendOutput output in backendResult.Result)
            {
                Emit(output, options, output.ModuleName, out string path, EmitKind.Object);
                objectFiles.Add(path);
            }
        }
        
        foreach (SourceObject sourceObject in sourceObjects)
            if (sourceObject.Language == SourceLanguage.Object)
                objectFiles.Add(sourceObject.FilePath);
        
        ILinker linker;
        if (options.LinkerType == LinkerType.LLD)
            linker = new LLDWindowsLinker(options, _logger);
        else
            throw new NotImplementedException();

        _logger.Debug("Starting Linking");

        bool success;
        using (_logger.Measure("Linker"))
            success = await linker.Link(objectFiles);

        _logger.Debug($"Linker ({options.LinkerType}) execution {(success ? "success" : "failure")}");
    }

    private static List<Token> TokenizeSource(SourceObject sourceObject, CompilerOptions options, out HashSet<string> knownTypes)
    {
        string currentFile = Path.GetFileName(sourceObject.FilePath);
        _logger.SetFile(currentFile);
        
        _logger.Debug($"Compiling {currentFile}");
        _logger.Debug($"Language: {sourceObject.Language}");
        _logger.Debug($"Source path: {sourceObject.FilePath}");
        
        string fileContent = IO.ReadFile(sourceObject.FilePath);
        
        _logger.Debug($"Read {fileContent.Length} characters");
        
        knownTypes = [];
        
        List<Token> tokens = [];
        Lexer lexer = new(fileContent, _logger, sourceObject.Language);
                
        _logger.Debug("Starting lexical analysis");
                
        using (_logger.Measure("Lexer"))
            tokens = lexer.Tokenize();
                
        _logger.Debug($"Lexical analysis done");
        _logger.Debug($"Generated {tokens.Count} tokens");

        if (options.Emit == EmitKind.Tokens)
        {
            Emit(tokens, options, currentFile);
            return tokens;
        }
        
        TypePrepass prepass = new(tokens);
        
        _logger.Debug("Starting type prepass");

        using (_logger.Measure("Type Prepass"))
            knownTypes = prepass.Run();
        
        _logger.Debug("Type prepass completed");

        return tokens;
    }

    private static void ParseSources(TokenizedSource source, HashSet<string> knownTypes, CompilerOptions options, out List<AstNode> ast)
    {
        string currentFile = Path.GetFileName(source.SourceObject.FilePath);
        _logger.SetFile(currentFile);
        
        ast = [];
        
        switch (source.SourceObject.Language)
        {
            case SourceLanguage.A:
                ParserA parserA = new(source.Tokens, knownTypes, _logger);
                
                _logger.Debug("Starting parsing");

                using (_logger.Measure("Parser"))
                    ast = parserA.ParseProgram();
                
                _logger.Debug($"Generated {ast.Count} top-level AST nodes");
                break;
            case SourceLanguage.ASharp:
                //ParserASharp parserASharp = new ParserASharp(tokens, knownTypes, logger);
                
                //logger.Debug("Starting parsing");
                
                //using (logger.Measure("Parser"))
                //    ast = parserASharp.ParseProgram();
                
                //logger.Debug($"Generated {ast.Count} top-level AST nodes");
                break;
        }
        
        if (options.Emit == EmitKind.AST)
            Emit(ast, options, currentFile);
    }
    
    private static void ParseArgs(string[] args, out List<SourceObject> sourceObjects, out CompilerOptions options, out bool continueCompilation)
    {
        sourceObjects = [];
        options = new CompilerOptions();
        continueCompilation = true;

        switch (args[0])
        {
            case "build":
                break;
            case "-h":
            case "--help": 
                PrintHelp();
                continueCompilation = false;
                break;
            case "-V":
            case "--version": 
                PrintVersion(); 
                continueCompilation = false;
                break;
        }
        
        if (!continueCompilation)
            return;
        
        string file = args[1];
        switch (file.Split('.')[1])
        {
            case "a":
                sourceObjects.Add(new SourceObject(file, SourceLanguage.A));
                break;
            case "as":
                sourceObjects.Add(new SourceObject(file, SourceLanguage.ASharp));
                break;
            case "aproj":
                sourceObjects.AddRange(ParseAProj(file, out CompilerOptions compilerOptions));
                options = compilerOptions;
                break;
            case "asm":
            case "s":
            case "S":
                sourceObjects.Add(new SourceObject(file, SourceLanguage.Asm));
                break;
            case "o":
            case "obj":
                sourceObjects.Add(new SourceObject(file, SourceLanguage.Object));
                break;
        }
        
        for (int i = 2; i < args.Length; i++)
        {
            string arg = args[i];

            switch (arg)
            {
                case "-o":
                case "-out":
                case "--output": 
                    options.OutputFile = RequireValue(args, ref i, arg); 
                    break;
                case "-O0": 
                    options.Optimization = OptimizationLevel.O0; 
                    break;
                case "-O1": 
                    options.Optimization = OptimizationLevel.O1; 
                    break;
                case "-O2": 
                    options.Optimization = OptimizationLevel.O2; 
                    break;
                case "-O3": 
                    options.Optimization = OptimizationLevel.O3; 
                    break;
                case "--target": 
                    options.Target = new Target(RequireValue(args, ref i, "--target"));
                    break;
                case "--emit": 
                    options.Emit = ParseEmit(RequireValue(args, ref i, "--emit")); 
                    break;
                case "-g":
                case "--debug": 
                    options.Debug = true; 
                    break;
                case "-v":
                case "--verbose": 
                    options.Verbose = true; 
                    break;
                default:
                    if (arg.StartsWith('-')) throw new ArgumentException($"Unknown argument '{arg}'.");
                    break;
            }
        }
        
        _logger.SetVerbose(options.Verbose);
        options.OutputFile ??= Path.GetFileName(file);
        options.OutputPath ??= Path.Combine(Path.GetDirectoryName(file) + Path.DirectorySeparatorChar, "out");
    }

    #region Helpers

    private static async Task UpdateCompiler(string[] args, bool verify = false)
    {
        try
        {
            ProcessStartInfo startInfo = new()
            {
                FileName = Path.Combine(Environment.CurrentDirectory, "updA"),
                WorkingDirectory = Environment.CurrentDirectory,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            startInfo.ArgumentList.Add(verify ? "verify" : "update");
            startInfo.ArgumentList.Add("--currentVersion");
            startInfo.ArgumentList.Add(Version);
            startInfo.ArgumentList.Add("--channel");
            startInfo.ArgumentList.Add(Channel);
            startInfo.ArgumentList.Add("--platform");
            startInfo.ArgumentList.Add(Platform.Current);
            
            for (int i = 1; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--force":
                        startInfo.ArgumentList.Add("--force");
                        break;
                    case "--version":
                        startInfo.ArgumentList.Add("--forcedVersion");
                        startInfo.ArgumentList.Add(args[++i]);
                        break;
                }
            }

            using Process process = Process.Start(startInfo)!;

            Task<string> stdout = process.StandardOutput.ReadToEndAsync();
            Task<string> stderr = process.StandardError.ReadToEndAsync();

            await process.WaitForExitAsync();

            string output = await stdout;
            string error = await stderr;

            if (!string.IsNullOrWhiteSpace(output))
                _logger.Info(output);

            if (!string.IsNullOrWhiteSpace(error))
                _logger.Report(DiagnosticSeverity.Error, error);
        }
        catch (Exception e)
        {
            _logger.Report(DiagnosticSeverity.Error, e.Message);
        }
    }

    private static void Emit(object output, CompilerOptions options, string fileName, EmitKind overrideEmit = EmitKind.None) => Emit(output, options, fileName, out _, overrideEmit);
    
    private static void Emit(object output, CompilerOptions options, string fileName, out string path, EmitKind overrideEmit)
    {
        IO io  = new(options, fileName, _logger);
        io.Emit(output, out string s, overrideEmit);
        path = s;
    }
    
    private static List<SourceObject> ParseAProj(string arg, out CompilerOptions compilerOptions)
    {
        List<SourceObject> sourceObjects = [];

        AProj project = IO.DeserializeAProj(arg);

        project.CompilerOptions.OutputFile = project.Name;
        compilerOptions = project.CompilerOptions;
        
        foreach (string source in project.Sources)
        {
            string path = Path.Combine(Path.GetDirectoryName(arg), source);
            SourceLanguage lang = Path.GetExtension(source) switch
            {
                ".a" => SourceLanguage.A,
                ".as" => SourceLanguage.ASharp,
                ".asm" or ".s" or ".S" => SourceLanguage.Asm,
                ".o"  or ".obj" => SourceLanguage.Object,
                _ => throw new ArgumentException($"unsupported file type in project: {Path.GetExtension(source)}")
            };

            sourceObjects.Add(new SourceObject(path, lang));
        }
        
        return sourceObjects;
    }
    
    private static string RequireValue(string[] args, ref int index, string option)
    {
        if (++index >= args.Length)
            throw new ArgumentException($"Missing value for '{option}'.");

        return args[index];
    }
    
    private static EmitKind ParseEmit(string value)
    {
        return value switch
        {
            "tokens" => EmitKind.Tokens,
            "ast" => EmitKind.AST,
            "validated_ast" => EmitKind.Validated_AST,
            "ir" => EmitKind.IR,
            "asm" => EmitKind.Assembly,
            "obj" => EmitKind.Object,
            "exe" => EmitKind.Exe,

            _ => throw new ArgumentException(
                $"Unknown emit type '{value}'.")
        };
    }

    private static void ResolveKnownImports()
    {
        List<ProgramNode> programNodes = IO.GetImports();

        foreach (ProgramNode programNode in programNodes)
            KnownImports = KnownImports.Union(programNode.Modules).ToList();
        
        _logger.Debug($"Resolved {KnownImports.Count} import/s");
        foreach (ModuleNode module in KnownImports)
            _logger.Debug($"    - {module.Name}");
    }

    #endregion

    #region Print

    private static void PrintHelp()
    {
        Console.WriteLine("""
                          Astra Compiler 
                              Usage: astra <input> [options] 
                              
                              Options: 
                                -out <file>         Specify output file name
                                
                                -O0                 Disable optimizations 
                                -O1                 Basic optimizations 
                                -O2                 Standard optimizations 
                                -O3                 Aggressive optimizations 
                                
                                --target <target>   Target platform and architecture 
                                                    Examples: win-x8664, linux-x8664, mac-arm64 
                                --emit <kind>       Specify compiler output 
                                                    exe, obj, asm, ir, ast, tokens 
                                --debug             Generate debug information 
                                --verbose           Enable verbose compiler output
                                 
                                --help, -h          Show this help message 
                                --version, -v       Show compiler version 
                                
                                Examples: 
                                    astra main.a 
                                    astra main.a -out game
                                    astra main.a --target win-x8664 -O2 
                                    astra main.a --emit asm 
                                    astra main.a --emit ast --verbose 
                          """);
    }

    private static void PrintVersion()
    {
        Console.WriteLine($"Astra Compiler v{Version}"); 
        Console.WriteLine("Astra A & A# Programming Languages");
    }

    #endregion
}