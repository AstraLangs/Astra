using Astra.Objects;
using Astra.Objects.Expression;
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
        if (current.Type == TokenType.Keyword)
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
                case "break":
                    return ParseBreakStatement();
                case "continue":
                    return ParseContinueStatement();
                case "return":
                    return ParseReturnStatement();
                case "if":
                    return ParseIfStatement();
                case "while":
                    return ParseWhileStatement();
                case "for":
                    return ParseForStatement();
                case "foreach":
                    return ParseForEachStatement();
                default:
                    ThrowError($"Unknown statement at line {current.Line}, column {current.Column}");
                    break;
            }
        else
            return ParseExpressionStatement();
        
        ThrowError("Unknown statement");
        return null!;
    }

    #region ParsingMethods
    
    private AstNode ParseImportDeclaration()
    {
        Token first = Current;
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
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Current.Line, Current.Column);
        
        Expect(TokenType.Punctuation, ";");
        
        return new ImportDeclaration(importName, span,imports.ToArray());
    }
    
    private AstNode ParseModuleDeclaration()
    {
        Token first = Current;
        Advance();
        
        string moduleName = Expect(TokenType.Identifier).Value.ToString();
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Current.Line, Current.Column);
        
        Expect(TokenType.Punctuation, ";");
        
        return new ModuleDeclaration(moduleName, span);
    }

    private VariableDeclaration ParseVariableDeclarationCore()
    {
        Token first = Current;
        TypeBase type = ParseType();

        string name = Expect(TokenType.Identifier).Value.ToString();
        
        Expect(TokenType.Operator, "=");

        ExpressionBase expression = ParseExpression();
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Current.Line, Current.Column);
        
        return new VariableDeclaration(type, name, expression, span);
    }

    private AstNode ParseVariableDeclaration()
    {
        VariableDeclaration declaration = ParseVariableDeclarationCore();
        Expect(TokenType.Punctuation, ";");
        return declaration;
    }

    private AstNode ParseEntityDeclaration()
    {
        Token first = Current;
        Advance();
        
        string name = Expect(TokenType.Identifier).Value.ToString();
        
        List<Parameter> parameters = ParseParameters();
        
        BlockStatement block = ParseBlockStatement();
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Current.Line, Current.Column);
        
        return new EntityDeclaration(name, parameters, block, span);
    }

    private AstNode ParseStructDeclaration()
    {
        Token first = Current;
        Advance();
        
        string name = Expect(TokenType.Identifier).Value.ToString();
        
        List<StructField> fields = [];
        Expect(TokenType.Punctuation, "{");
        while (!Matches(TokenType.Punctuation, "}"))
        {
            TypeBase fieldType = ParseType();
            string fieldName = Expect(TokenType.Identifier).Value.ToString();
                
            fields.Add(new StructField(fieldType, fieldName));
            Expect(TokenType.Punctuation, ";");
        }
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Current.Line, Current.Column);
        
        Advance();
        
        return new StructDeclaration(name, fields, span);
    }
    
    private AstNode ParseFunctionDeclaration()
    {
        Token first = Current;
        Advance();
        
        string name = Expect(TokenType.Identifier).Value.ToString();
        
        List<Parameter> parameters = ParseParameters();

        TypeBase returnType = new PrimitiveType(PrimitiveTypeKind.Void);
        if (Matches(TokenType.Punctuation, ":"))
        {
            Advance();
            returnType = ParseType();
        }
        
        BlockStatement block = ParseBlockStatement();
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Previous.Line, Previous.Column);
        
        return new FunctionDeclaration(name, returnType, parameters, block, span);
    }

    private BlockStatement ParseBlockStatement()
    {
        Token first = Current;
        
        List<AstNode> statements = [];
        if (Matches(TokenType.Punctuation, "{"))
        {
            Advance();
            while (!Matches(TokenType.Punctuation, "}"))
                statements.Add(Parse());
            Advance();
        }
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Previous.Line, Previous.Column);
        
        return new BlockStatement(statements, span);
    }

    private AstNode ParseBreakStatement()
    {
        Token first = Current;
        Advance();
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Previous.Line, Previous.Column);
        
        Expect(TokenType.Punctuation, ";");
        
        return new BreakStatement(span);
    }
    
    private AstNode ParseContinueStatement()
    {
        Token first = Current;
        Advance();
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Previous.Line, Previous.Column);
        
        Expect(TokenType.Punctuation, ";");
        
        return new ContinueStatement(span);
    }

    private AstNode ParseReturnStatement()
    {
        Token first = Current;
        Advance();

        ExpressionBase expression = null;
        if (!Matches(TokenType.Punctuation, ";"))
            expression = ParseExpression();
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Previous.Line, Previous.Column);
        
        Expect(TokenType.Punctuation, ";");
        
        return new ReturnStatement(expression, span);
    }

    private StatementBase ParseIfStatement()
    {
        Token first = Current;
        Advance();
        
        Expect(TokenType.Punctuation, "(");
        ExpressionBase condition = ParseExpression();
        Expect(TokenType.Punctuation, ")");
        
        BlockStatement body = ParseBlockStatement();
        
        StatementBase elseStatement = null;
        if (Matches(TokenType.Keyword, "else"))
        {
            Advance();

            elseStatement = Matches(TokenType.Keyword, "if") ? ParseIfStatement() : ParseBlockStatement();
        }
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Current.Line, Current.Column);
        
        return new IfStatement(condition, body, elseStatement, span);
    }

    private AstNode ParseWhileStatement()
    {
        Token first = Current;
        Advance();
        
        Expect(TokenType.Punctuation, "(");
        ExpressionBase condition = ParseExpression();
        Expect(TokenType.Punctuation, ")");
        
        BlockStatement body = ParseBlockStatement();
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Current.Line, Current.Column);

        return new WhileStatement(condition, body, span);
    }

    private AstNode ParseForStatement()
    {
        Token first = Current;
        Advance();
        
        Expect(TokenType.Punctuation, "(");

        AstNode initializer = null;
        if (!Matches(TokenType.Punctuation, ";")) 
            if (IsTypeStart())
                initializer = ParseVariableDeclarationCore();
            else
                initializer = ParseExpression();        
        Expect(TokenType.Punctuation, ";");

        ExpressionBase condition = null;
        if (!Matches(TokenType.Punctuation, ";"))
            condition = ParseExpression();
        Expect(TokenType.Punctuation, ";");
        
        ExpressionBase increment = null;
        if (!Matches(TokenType.Punctuation, ")"))
            increment = ParseExpression();
        Expect(TokenType.Punctuation, ")");
        
        BlockStatement body = ParseBlockStatement();
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Previous.Line, Previous.Column);
        
        return new ForStatement(initializer, condition, increment, body, span);
    }

    private AstNode ParseForEachStatement()
    {
        Token first = Current;
        Advance();
        
        Expect(TokenType.Punctuation, "(");
        
        TypeBase variableType = ParseType();
        string name = Expect(TokenType.Identifier).Value.ToString();
        
        Expect(TokenType.Keyword, "in");
        ExpressionBase collection = ParseExpression();
        
        Expect(TokenType.Punctuation, ")");
        
        BlockStatement body = ParseBlockStatement();
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Previous.Line, Previous.Column);
        
        return new ForeachStatement(variableType, name, collection, body, span);
    }

    private AstNode ParseExpressionStatement()
    {
        Token first = Current;
        ExpressionBase expression = ParseExpression();

        SourceSpan span = new SourceSpan(first.Line, first.Column, Previous.Line, Previous.Column);

        Expect(TokenType.Punctuation, ";");

        return new ExpressionStatement(expression, span);
    }
    
    private List<Parameter> ParseParameters()
    {
        List<Parameter> parameters = [];
        if (Matches(TokenType.Punctuation, "("))
        {
            Advance();
            while (!Matches(TokenType.Punctuation, ")"))
            { 
                parameters.Add(ParseParameter());
                if (Matches(TokenType.Punctuation, ","))
                    Advance();
                else
                    break;
                
            }
            Advance();
        }
        
        return parameters;
    }

    private Parameter ParseParameter()
    {
        Token first = Current;
        TypeBase type = ParseType();
        
        string name = Expect(TokenType.Identifier).Value.ToString();
        
        ExpressionBase expression = null;
        if (Matches(TokenType.Punctuation, "="))
        {
            Advance();
            expression = ParseExpression();
        }
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Previous.Line, Previous.Column);
        
        return new Parameter(type, name, span,  expression);
    }
    
    private TypeBase? ParseType()
    {
        TypeBase? type = null;
        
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
                _ => new NamedType(token.Value.ToString())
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

    private ExpressionBase ParseExpression()
    {
        Advance();
        return null;
    }
    
    #endregion
    
    #region Helpers

    private bool IsTypeStart()
    {
        Token token = Current;

        if (token.Type == TokenType.Keyword)
            return token.Value is "int" or "str" or "bool" or "float" or "char";
        if (token.Type == TokenType.Identifier)
            return true;
        return false;
    }
    private void ThrowError(string message)
    {
        Console.Error.WriteLine($"Parsing error at pos {_pos},\n{message}");
        Environment.Exit(1);
    }
    
    private Token Advance() => tokens[_pos++];
    
    private Token Peek(int offset = 1) => tokens[_pos + offset];

    private Token Current => tokens[_pos];
    
    private Token Previous => tokens[_pos - 1];
    
    private bool Matches(TokenType type, string? value = null) => Current.Type == type && (value == null || Current.Value.ToString() == value);
    
    private Token Expect(TokenType type, string? value = null)
    {
        if (Current.Type == type && (value == null || Current.Value.ToString() == value))
            return Advance();
        ThrowError($"Expected {type} ({value}) but got {Current.Type} ({Current.Value}) (Line {Current.Line}, Column {Current.Column})");
        return Current;
    }
    
    #endregion
}