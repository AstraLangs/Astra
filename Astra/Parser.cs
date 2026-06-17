using Astra.Objects;
using Astra.Objects.Statement;
using Astra.Objects.Statement.ControlFlow;
using Astra.Objects.Statement.Declaration;
using Astra.Objects.Types;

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
                return ParseVariableDeclaration();
            case "entity":
                return ParseEntityDeclaration();
            case "struct":
                return ParseStructDeclaration();
            case "fn":
                return ParseFunctionDeclaration();
            default:
                ThrowError("Unknown statement");
                break;
        }
        return null!;
    }

    #region ParsingMethods
    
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

    private AstNode ParseVariableDeclaration()
    {
        TypeBase type = ParseType();

        string name = Expect(TokenType.Identifier).Value.ToString();
        Expect(TokenType.Operator, "=");

        Token value = new Token();
        if (type is PrimitiveType primitive)
        switch (primitive.typeKind)
        {
            case PrimitiveTypeKind.Integer or PrimitiveTypeKind.Float:
                value = Expect(TokenType.Number);
                break;
            case PrimitiveTypeKind.Boolean:
                value = Expect(TokenType.Keyword);
                break;
            case PrimitiveTypeKind.Character:
                value = Expect(TokenType.Char);
                break;
            case PrimitiveTypeKind.String:
                value = Expect(TokenType.String);
                break;
            default:
                ThrowError($"Unknown variable type {type}");
                break;
        }
        
        Expect(TokenType.Punctuation, ";");
        
        return new VariableDeclaration(type, name, value.Value);
    }

    private AstNode ParseEntityDeclaration()
    {
        Advance();
        string name = Expect(TokenType.Identifier).Value.ToString();
        
        List<Parameter> parameters = ParseParameters();
        
        BlockStatement block = new BlockStatement(ParseStatements());
        
        return new EntityDeclaration(name, parameters, block);
    }

    private AstNode ParseStructDeclaration()
    {
        Advance();
        string name = Expect(TokenType.Identifier).Value.ToString();
        
        List<Parameter> parameters = [];
        if (Matches(TokenType.Punctuation, "{"))
        {
            Advance();
            while (!Matches(TokenType.Punctuation, "}"))
            { 
                if (Matches(TokenType.Punctuation, ";"))
                {
                    Advance();
                    continue;
                }
                
                parameters.Add(ParseParameter());
            }
            Advance();
        }
        
        return new StructDeclaration(name, parameters);
    }
    
    private AstNode ParseFunctionDeclaration()
    {
        Advance();
        string name = Expect(TokenType.Identifier).Value.ToString();
        
        List<Parameter> parameters = ParseParameters();

        TypeBase returnType = new PrimitiveType(PrimitiveTypeKind.Void);
        if (Matches(TokenType.Operator, ":"))
            returnType = ParseType();
            
        
        BlockStatement block = new BlockStatement(ParseStatements());
        
        return new FunctionDeclaration(name, returnType, parameters, block);
    }

    private List<AstNode> ParseStatements()
    {
        List<AstNode> statements = [];
        if (Matches(TokenType.Punctuation, "{"))
        {
            Advance();
            while (!Matches(TokenType.Punctuation, "}"))
                statements.Add(Parse());
            Advance();
        }
        
        return statements;
    }

    private List<Parameter> ParseParameters()
    {
        List<Parameter> parameters = [];
        if (Matches(TokenType.Punctuation, "("))
        {
            Advance();
            while (!Matches(TokenType.Punctuation, ")"))
            { 
                if (Matches(TokenType.Punctuation, ","))
                {
                    Advance();
                    continue;
                }
                
                parameters.Add(ParseParameter());
            }
            Advance();
        }
        
        return parameters;
    }

    private Parameter ParseParameter()
    {
        TypeBase type = ParseType();
        string name = Expect(TokenType.Identifier).Value.ToString();
        
        if (Matches(TokenType.Punctuation, "="))
        {
            Advance();
        }
        
        return new Parameter(type, name);
    }
    
    private TypeBase ParseType()
    {
        TypeBase type = null;
        Token token = Advance();
        if (token.Type == TokenType.Keyword) 
            type = token.Value switch
            {
                "int" => new PrimitiveType(PrimitiveTypeKind.Integer),
                "str" => new PrimitiveType(PrimitiveTypeKind.String),
                "bool" => new PrimitiveType(PrimitiveTypeKind.Boolean),
                "float" => new PrimitiveType(PrimitiveTypeKind.Float),
                "char" => new PrimitiveType(PrimitiveTypeKind.Character),
                "void" => new PrimitiveType(PrimitiveTypeKind.Void),
                _ => new PrimitiveType(PrimitiveTypeKind.Undefined)
            };
        else if(token.Type == TokenType.Identifier)
            type = new NamedType(token.Value.ToString());

        while (true)
        {
            if (Matches(TokenType.Operator, "*"))
            {
                Advance();
                type = new PointerType(type);
            }
            else if (Matches(TokenType.Punctuation, "["))
            {
                Advance();
                
                int? size = null;
                if (Matches(TokenType.Number))
                    size = Int32.Parse(Expect(TokenType.Number).Value.ToString());
                
                Expect(TokenType.Punctuation, "]");
                
                type = new ArrayType(type, size);
            }
            else break;
        }
        
        return type;
    }
    
    #endregion
    
    #region Helpers
    private void ThrowError(string message)
    {
        Console.Error.WriteLine($"Parsing error at pos {_pos},\n{message}");
        Environment.Exit(1);
    }
    
    private Token Advance() => tokens[_pos++];
    
    private Token Peek(int offset = 1) => tokens[_pos + offset];

    private Token Current => tokens[_pos];
    
    private bool Matches(TokenType type, string? value = null) => Current.Type == type && (value == null || Current.Value.ToString() == value);
    
    private Token Expect(TokenType type, string? value = null)
    {
        if (Current.Type == type && (value == null || Current.Value.ToString() == value))
            return Advance();
        ThrowError($"Expected {type} but got {Current.Type}");
        return Current;
    }
    
    #endregion
}