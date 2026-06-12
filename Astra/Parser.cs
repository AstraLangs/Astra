using Astra.Objects;
using Astra.Objects.Statement.Declaration;

namespace Astra;

public class Parser(List<Token> tokens)
{
    private int _pos;
    private readonly List<AstNode> _ast = [];

    public List<AstNode> ParseProgram()
    {
        while (!Matches(TokenType.Eof))
            _ast.Add(Parse());
        
        return _ast;
    }

    private AstNode Parse()
    {
        
        Token current = Current;
        if (current.Type != TokenType.Keyword) return null!;
        switch (current.Value)
        {
            case "import":
                return ParseImportDeclaration();
            case "module":
                return ParseModuleDeclaration();
            case "int":
            case "str":
            case "bool":
            case "float":
            case "char":
                return ParseVariableDeclaration(current.Value);
            default:
                ThrowError("Unknown statement");
                break;
        }
        return null!;
    }

    private AstNode ParseImportDeclaration()
    {
        Advance();
        
        string importName = Expect(TokenType.Identifier).Value.ToString();
        
        List<string> imports = [];
        if (Matches(TokenType.Punctuation, "{"))
        {
            while (!Matches(TokenType.Punctuation, "}"))
            {
                Advance();
                if (Matches(TokenType.Punctuation, ","))
                {
                    Advance();
                    continue;
                }
                
                imports.Add(Expect(TokenType.Identifier).Value.ToString());
            }
            Advance();
        }
        
        Expect(TokenType.Punctuation, ";");
        
        return new ImportDeclaration(importName, imports.ToArray());
    }
    
    private AstNode ParseModuleDeclaration()
    {
        Advance();
        
        string moduleName = Advance().Value.ToString();
        
        Expect(TokenType.Punctuation, ";");
        
        return new ModuleDeclaration(moduleName);
    }

    private AstNode ParseVariableDeclaration(object variableType)
    {
        Advance();

        VariableType type = variableType switch
        {
            "int" => VariableType.Integer,
            "str" => VariableType.String,
            "bool" => VariableType.Boolean,
            "float" => VariableType.Float,
            "char" => VariableType.Character,
            _ => VariableType.Undefined
        };

        string name = Expect(TokenType.Identifier).Value.ToString();
        Expect(TokenType.Operator);

        object value = null;
        switch (type)
        {
            case VariableType.Integer or VariableType.Float:
                value = Expect(TokenType.Number);
                break;
            case VariableType.Boolean:
                value = Expect(TokenType.Keyword);
                break;
            case VariableType.Character:
                value = Expect(TokenType.Char);
                break;
            case VariableType.String:
                value = Expect(TokenType.String);
                break;
            default:
                ThrowError("Unknown variable type");
                break;
        }
        
        Expect(TokenType.Punctuation, ";");
        
        return new VariableDeclaration(type, name, value);
    }
    
    private void ThrowError(string message)
    {
        Console.Error.WriteLine($"Parsing error at pos {_pos},\n{message}");
        Environment.Exit(1);
    }
    
    private Token Advance() => tokens[_pos++];
    
    private Token Peek(int offset = 1) => tokens[_pos + offset];

    private Token Current => tokens[_pos];
    
    private bool Matches(TokenType type, string? value = null) => Current.Type == type && (value == null || Current.Value == value);
    
    private Token Expect(TokenType type, string? value = null)
    {
        if (Current.Type == type && (value == null || Current.Value.ToString() == value))
            return Advance();
        ThrowError($"Expected {type} but got {Current.Type}");
        return Current;
    }
}