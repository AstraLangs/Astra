using System.Diagnostics;
using Astra.Objects;
using Astra.Objects.Compiler;
using Astra.Objects.Enums;
using Astra.Objects.Parser;
using Astra.Objects.Semantic;
using Astra.Stages;
using Newtonsoft.Json;

namespace Astra;

class Program
{
    private static readonly Version Version = new("0.1.0");
    
    private static async Task Main(string[] args)
    {
        try
        {
            ParseArgs(args, out List<SourceObject> sourceObjects, out CompilerOptions options);
            await RunCompiler(sourceObjects, options);
        }
        catch (Exception ex)
        {
            await Console.Error.WriteLineAsync($"error: {ex.Message}");
            Environment.Exit(1);
        }
    }
    
    private static async Task RunCompiler(List<SourceObject> sourceObjects, CompilerOptions options)
    {
        ConsoleLogger logger = new(options.Verbose);
        
        logger.Info($"Compiling {sourceObjects.Count} source file/s");
        
        Stopwatch timer = Stopwatch.StartNew();

        List<List<AstNode>> asts = [];
        
        List<Task> tasks = [];
        tasks.AddRange(sourceObjects.Select(sourceObject =>
            Task.Run(() =>
            {
                ParseSources(sourceObject, options, logger, out List<AstNode> ast);
                asts.Add(ast);
            }))
        );
        
        try
        {
            await Task.WhenAll(tasks);
        }
        finally
        {
            Compile(asts, options, logger);
            
            timer.Stop();
            
            logger.ResetFile();
            logger.Info($"Compiled {sourceObjects.Count} source file/s in {timer.ElapsedMilliseconds}ms");
            
            logger.PrintTimings();
            logger.PrintDiagnostics();
        }
    }

    private static void Compile(List<List<AstNode>> asts, CompilerOptions options, ConsoleLogger logger)
    {
        logger.SetFile(options.OutputFile);

        AstMerger merger = new AstMerger(asts, logger);
        ProgramNode mergedAst;
        using (logger.Measure("Merging"))
            mergedAst = merger.Merge();
        
        if (options.Emit == EmitKind.Merged_AST)
        {
            Emit(mergedAst, options, options.OutputFile);
            return;
        }    
        
        SemanticAnalyzer semantic = new SemanticAnalyzer(mergedAst, logger);
        SemanticResult validatedAst;
        using (logger.Measure("Semantic"))
            validatedAst = semantic.Analyze();     
        
        if (options.Emit == EmitKind.Validated_AST)
        {
            Emit(validatedAst, options, options.OutputFile);
            return;
        }   
    }

    private static void ParseSources(SourceObject sourceObject, CompilerOptions options, ConsoleLogger logger, out List<AstNode> ast)
    {
        string currentFile = Path.GetFileName(sourceObject.FilePath);
        logger.SetFile(currentFile);
        
        logger.Info($"Compiling {currentFile}");
        logger.Debug($"Language: {sourceObject.Language}");
        logger.Debug($"Source path: {sourceObject.FilePath}");
        
        string fileContent = File.ReadAllText(sourceObject.FilePath);
        
        logger.Debug($"Read {fileContent.Length} characters");
        
        ast = [];
        
        List<Token> tokens = [];
        switch (sourceObject.Language)
        {
            case SourceLanguage.A:
                LexerA lexerA = new LexerA(fileContent, logger);
                
                logger.Debug("Starting lexical analysis");
                
                using (logger.Measure("Lexer"))
                    tokens = lexerA.Tokenize();
                
                logger.Debug($"Generated {tokens.Count} tokens");
                break;
            case SourceLanguage.ASharp:
                //LexerASharp lexerAsharp = new LexerASharp(fileContent, logger);
                
                //logger.Debug("Starting lexical analysis");

                //using (logger.Measure("Lexer"))
                //    tokens = lexerAsharp.Tokenize();
                
                //logger.Debug($"Generated {tokens.Count} tokens");
                break;
        }

        if (options.Emit == EmitKind.Tokens)
        {
            Emit(tokens, options, currentFile);
            return;
        }
        
        TypePrepass prepass = new TypePrepass(tokens);
        HashSet<string> knownTypes = prepass.Run();

        switch (sourceObject.Language)
        {
            case SourceLanguage.A:
                ParserA parserA = new ParserA(tokens, knownTypes, logger);
                
                logger.Debug("Starting parsing");

                using (logger.Measure("Parser"))
                    ast = parserA.ParseProgram();
                
                logger.Debug($"Generated {ast.Count} top-level AST nodes");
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
    
    private static void ParseArgs(string[] args, out List<SourceObject> sourceObjects, out CompilerOptions options)
    {
        options = new CompilerOptions();
        sourceObjects = [];
        
        for (int i = 1; i < args.Length; i++)
        {
            string arg = args[i];

            switch (arg)
            {
                case "-out": 
                    options.OutputFile = RequireValue(args, ref i, "-out"); 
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
                    options.Target = 
                        new Target(
                            RequireValue(args, ref i, "--target"));
                    break;
                case "--emit": 
                    options.Emit = ParseEmit(
                        RequireValue(args, ref i, "--emit")); 
                    break;
                case "--debug": 
                    options.Debug = true; 
                    break;
                case "--verbose": 
                    options.Verbose = true; 
                    break;
                case "-h":
                case "--help": 
                    PrintHelp(); 
                    Environment.Exit(0); 
                    break;
                case "-v":
                case "--version": 
                    PrintVersion(); 
                    Environment.Exit(0); 
                    break;
                default:
                    if (arg.StartsWith('-')) 
                        throw new ArgumentException(
                            $"Unknown argument '{arg}'.");
                    break;
            }
        }
        
        string file = args[0];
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
        }
        options.OutputPath ??= Path.Combine(Path.GetDirectoryName(file) + Path.DirectorySeparatorChar, "out");
    }

    #region Helpers
    
    private static void Emit(object output, CompilerOptions options, string fileName)
    {
        Directory.CreateDirectory(options.OutputPath);

        string extension = options.Emit switch
        {
            EmitKind.Tokens => ".json",
            EmitKind.AST => ".json",
            EmitKind.Merged_AST => ".json",
            EmitKind.Validated_AST => ".json",
            EmitKind.IR => ".ir",
            EmitKind.Assembly => ".asm",
            EmitKind.Object => ".o",
            EmitKind.Exe => ".exe",
            _ => throw new ArgumentOutOfRangeException()
        };

        string outputName = options.Emit == EmitKind.Exe ? options.OutputFile! : Path.GetFileNameWithoutExtension(fileName);

        string outputPath = Path.Combine(options.OutputPath, outputName + extension);

        if (extension == ".json")
            File.WriteAllText(outputPath, JsonConvert.SerializeObject(output, Formatting.Indented,             new JsonSerializerSettings
            {
                TypeNameHandling = TypeNameHandling.Auto
            }));
    }
    private static List<SourceObject> ParseAProj(string arg, out CompilerOptions compilerOptions)
    {
        List<SourceObject> sourceObjects = [];

        AProj project = JsonConvert.DeserializeObject<AProj>(File.ReadAllText(arg));

        project.CompilerOptions.OutputFile = project.Name;
        compilerOptions = project.CompilerOptions;

        foreach (string source in project.Sources)
        {
            string path = Path.Combine(Path.GetDirectoryName(arg), source);
            SourceLanguage lang = Path.GetExtension(source) switch
            {
                ".a" => SourceLanguage.A,
                ".as" => SourceLanguage.ASharp,
                _ => throw new ArgumentException($"unsupported file type in project: {Path.GetExtension(source)}")
            };

            sourceObjects.Add(new SourceObject(path, lang));
        }
        
        return sourceObjects;
    }
    
    private static string RequireValue(string[] args, ref int index, string option)
    {
        if (++index >= args.Length)
            throw new ArgumentException(
                $"Missing value for '{option}'.");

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
        Console.WriteLine("Astra Programming Language");
    }

    #endregion
}