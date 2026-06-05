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
        if (current.Type == TokenType.Keyword)
            switch (Current.Value)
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

    private AstNode ParseVariableDeclaration()
    {
        
    }
    
    private void ThrowError(string message)
    {
        Console.Error.WriteLine($"Parsing error at pos {_pos},\n{message}");
        Environment.Exit(1);
    }
    
    Token Advance() => tokens[_pos++];
    
    Token Peek(int offset = 1) => tokens[_pos + offset];

    Token Current => tokens[_pos];
    
    bool Matches(TokenType type, string? value = null) => Current.Type == type && (value == null || Current.Value == value);
    
    Token Expect(TokenType type, string? value = null)
    {
        if (Current.Type == type && (value == null || Current.Value == value))
            return Advance();
        ThrowError($"Expected {Current.Type} but got {type}");
        return Current;
    }
}