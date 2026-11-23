using System.Reflection;
using System.Text;
using Astra.Objects.Enums;
using Astra.Objects.Backend;
using Astra.Objects.Parser;
using Astra.Objects.Semantic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

namespace Astra.Objects.Compiler;

public class IO(CompilerOptions options, string fileName, ConsoleLogger logger)
{
    private static readonly string CDir = Directory.GetCurrentDirectory();

    public static AProj DeserializeAProj(string path)
    {
        JsonSerializer serializer = JsonSerializer.Create(new JsonSerializerSettings
        {
            Converters = { new StringEnumConverter() }
        });

        JObject json = JObject.Parse(File.ReadAllText(path));
        JObject defaults = JObject.FromObject(new AProj(), serializer);

        PopulateMissing(json, defaults);
        
        File.WriteAllText(path, json.ToString(Formatting.Indented));

        AProj a = new();
        JsonConvert.PopulateObject(json.ToString(), a);

        return a;
    }
    
    private static void PopulateMissing(JObject target, JObject defaults)
    {
        foreach (var property in defaults.Properties())
        {
            if (target[property.Name] == null)
                target[property.Name] = property.Value.DeepClone();

            else if (target[property.Name] is JObject existing &&
                     property.Value is JObject defaultValue)
                PopulateMissing(existing, defaultValue);
        }
    }
    
    public static string ReadFile(string path) => File.ReadAllText(path);

    public static List<ProgramNode> GetImports()
    {
        string stdlibPath = Path.Combine(CDir, "stdlib");
        string userlibPath = Path.Combine(CDir, "userlib");
        
        if (!Directory.Exists(stdlibPath))
            Directory.CreateDirectory(stdlibPath);
        
        if (!Directory.Exists(userlibPath))
            Directory.CreateDirectory(userlibPath);

        IEnumerable<string> stdlibFiles = Directory.EnumerateFiles(stdlibPath, "*", SearchOption.AllDirectories);
        IEnumerable<string> userlibFiles = Directory.EnumerateFiles(userlibPath, "*", SearchOption.AllDirectories);

        IEnumerable<string> libFiles = stdlibFiles.Union(userlibFiles).Where(file => Path.GetExtension(file).Equals(".json", StringComparison.OrdinalIgnoreCase));;

        List<ProgramNode> nodes = [];
        foreach (string file in libFiles)
        {
            ProgramNode program = JsonConvert.DeserializeObject<ProgramNode>(File.ReadAllText(file));
            
            nodes.Add(program);
        }
        
        return nodes;
    }
    
    public void Emit(object output, out string path)
    {
        Directory.CreateDirectory(options.OutputPath);
        
        string outputText;
        string extension;

        switch (options.Emit)
        {
            case EmitKind.Tokens:
                extension = ".txt";
                if (output is not List<Token> tokens)
                    throw new InvalidDataException();
                outputText = WriteTokens(tokens);
                break;
            case EmitKind.AST:
                extension = ".json";
                if (output is not List<AstNode> ast)
                    throw new InvalidDataException();
                outputText = WriteAst(ast);
                break;
            case EmitKind.Merged_AST:
                extension = ".json";
                if (output is not ProgramNode mergedAst)
                    throw new InvalidDataException();
                outputText = WriteProgramNode(mergedAst);
                break;
            case EmitKind.Validated_AST:
                extension = ".json";
                if (output is not SemanticResult validatedAst)
                    throw new InvalidDataException();
                outputText = WriteProgramNode(validatedAst);
                break;
            case EmitKind.IR:
                extension = ".ll";
                if (output is not BackendOutput ir)
                    throw new InvalidDataException();
                outputText = Encoding.UTF8.GetString(ir.Output);
                break;
            case EmitKind.Bitcode:
                extension = ".bc";
                if (output is not BackendOutput bc)
                    throw new InvalidDataException();
                outputText = Encoding.UTF8.GetString(bc.Output);
                break;
            case EmitKind.Assembly:
                extension = ".asm";
                if (output is not BackendOutput asm)
                    throw new InvalidDataException();
                outputText = Encoding.UTF8.GetString(asm.Output);
                break;
            case EmitKind.Object:
                extension = ".o";
                if (output is not BackendOutput obj)
                    throw new InvalidDataException();
                outputText = Encoding.UTF8.GetString(obj.Output);
                break;
            case EmitKind.Exe:
                extension = ".exe";
                if (output is not List<AstNode> exe)
                    throw new InvalidDataException();
                outputText = "";
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }

        string outputName = options.Emit == EmitKind.Exe ? options.OutputFile! : Path.GetFileNameWithoutExtension(fileName);
        string outputPath = Path.Combine(options.OutputPath, outputName + extension);
        
        File.WriteAllText(outputPath, outputText);
        
        logger.Info($"Output: {outputPath}");
        
        path = outputPath;
    }
    
    private string WriteTokens(List<Token> tokens)
    {
        StringBuilder builder = new();
        
        builder.AppendLine("Tokens");
        builder.AppendLine("────────────────────────────────────────────────────────────");
        builder.AppendLine($"{"Location",-12} {"Kind",-24} Value");
        builder.AppendLine("────────────────────────────────────────────────────────────");
        
        int count = 0;
        foreach (Token token in tokens)
        {
            string location = $"{token.Line}:{token.Column}";
            string kind = token.Type.ToString();
            string value = FormatValue(token.Value);
            
            builder.AppendLine($"{location,-12} {kind,-24} {value}");
            count++;
        }
        
        builder.AppendLine("────────────────────────────────────────────────────────────");
        builder.AppendLine($"{count} token(s)");
        
        return builder.ToString();
    }

    private string WriteAst(List<AstNode> ast)
    {
        return JsonConvert.SerializeObject(ast, Formatting.Indented, new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.Auto, ReferenceLoopHandling = ReferenceLoopHandling.Ignore });
    }
    
    private string WriteProgramNode(object programNode)
    {
        return JsonConvert.SerializeObject(programNode, Formatting.Indented, new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.Auto, ReferenceLoopHandling = ReferenceLoopHandling.Ignore });
    }

    private string FormatValue(object? value)
    {
        return value switch
        {
            null => string.Empty,
            string text => $"\"{Escape(text)}\"",
            char character => $"'{Escape(character.ToString())}'",
            bool boolean => boolean ? "true" : "false",
            _ => Convert.ToString(
                value,
                System.Globalization.CultureInfo.InvariantCulture
            ) ?? string.Empty
        };
    }

    private string Escape(string value)
    {
        StringBuilder builder = new(value.Length);
        foreach (char character in value)
        {
            builder.Append(character switch
            {
                '\\' => "\\\\",
                '"' => "\\\"",
                '\'' => "\\'",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                '\0' => "\\0",
                _ when char.IsControl(character) => $"\\u{(int)character:X4}",
                _ => character.ToString()
            });
        }

        return builder.ToString();
    }
}