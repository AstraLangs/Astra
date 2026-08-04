using System.Linq.Expressions;
using Astra.Objects;
using Astra.Objects.Expression;
using Astra.Objects.Statement;
using Astra.Objects.Statement.ControlFlow;
using Astra.Objects.Statement.Declaration;
using Astra.Objects.Types;
using BinaryExpression = Astra.Objects.Expression.BinaryExpression;
using IndexExpression = Astra.Objects.Expression.IndexExpression;
using MemberExpression = Astra.Objects.Expression.MemberExpression;
using UnaryExpression = Astra.Objects.Expression.UnaryExpression;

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
        List<ModifierKind> modifiers = ParseModifiers();
        
        Token current = Current;
        
        if (IsTypeStart())
            return ParseVariableDeclaration(modifiers);
        
        if (current.Type == TokenType.Keyword)
            switch (current.Value)
            {
                case "import":
                    return ParseImportDeclaration(modifiers);
                case "module":
                    return ParseModuleDeclaration(modifiers);
                case "int":
                case "str":
                case "bool":
                case "float":
                case "char":
                    return ParseVariableDeclaration(modifiers);
                case "entity":
                    return ParseEntityDeclaration(modifiers);
                case "struct":
                    return ParseStructDeclaration(modifiers);
                case "fn":
                    return ParseFunctionDeclaration(modifiers);
                case "enum":
                    return ParseEnumDeclaration(modifiers);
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

    private List<ModifierKind> ParseModifiers()
    {
        List<ModifierKind> modifiers = [];

        while (Current.Type == TokenType.Keyword)
        {
            ModifierKind? modifier = Current.Value switch
            {
                "public" => ModifierKind.Public,
                "private" => ModifierKind.Private,
                "internal" => ModifierKind.Internal,
                "static" => ModifierKind.Static,
                "const" => ModifierKind.Const,
                "readonly" => ModifierKind.Readonly,
                _ => null
            };

            if (modifier == null)
                break;

            modifiers.Add(modifier.Value);
            Advance();
        }

        return modifiers;
    }
    
    private AstNode ParseImportDeclaration(List<ModifierKind> modifiers)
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
        
        return new ImportDeclaration(importName, modifiers, span,imports.ToArray());
    }
    
    private AstNode ParseModuleDeclaration(List<ModifierKind> modifiers)
    {
        Token first = Current;
        Advance();
        
        string moduleName = Expect(TokenType.Identifier).Value.ToString();
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Current.Line, Current.Column);
        
        Expect(TokenType.Punctuation, ";");
        
        return new ModuleDeclaration(moduleName, modifiers, span);
    }

    private VariableDeclaration ParseVariableDeclarationCore(List<ModifierKind> modifiers)
    {
        Token first = Current;
        TypeBase type = ParseType(Advance());

        string name = Expect(TokenType.Identifier).Value.ToString();
        
        Expect(TokenType.Operator, "=");
        
        ExpressionBase expression = ParseExpression();
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Current.Line, Current.Column);
        
        return new VariableDeclaration(type, name, expression, modifiers, span);
    }

    private AstNode ParseVariableDeclaration(List<ModifierKind> modifiers)
    {
        VariableDeclaration declaration = ParseVariableDeclarationCore(modifiers);
        Expect(TokenType.Punctuation, ";");
        return declaration;
    }

    private AstNode ParseEntityDeclaration(List<ModifierKind> modifiers)
    {
        Token first = Current;
        Advance();
        
        string name = Expect(TokenType.Identifier).Value.ToString();
        
        List<Parameter> parameters = ParseParameters();
        
        BlockStatement block = ParseBlockStatement();
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Current.Line, Current.Column);
        
        NamedType.NamedTypes.Add(name);
        return new EntityDeclaration(name, parameters, block, modifiers, span);
    }

    private AstNode ParseStructDeclaration(List<ModifierKind> modifiers)
    {
        Token first = Current;
        Advance();
        
        string name = Expect(TokenType.Identifier).Value.ToString();
        
        List<StructField> fields = [];
        Expect(TokenType.Punctuation, "{");
        while (!Matches(TokenType.Punctuation, "}"))
        {
            List<ModifierKind> modifs = ParseModifiers();
            TypeBase fieldType = ParseType(Advance());
            string fieldName = Expect(TokenType.Identifier).Value.ToString();
                
            fields.Add(new StructField(modifs, fieldType, fieldName));
            Expect(TokenType.Punctuation, ";");
        }
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Current.Line, Current.Column);
        
        Advance();
        
        NamedType.NamedTypes.Add(name);
        return new StructDeclaration(name, fields, modifiers, span);
    }
    
    private AstNode ParseFunctionDeclaration(List<ModifierKind> modifiers)
    {
        Token first = Current;
        Advance();
        
        string name = Expect(TokenType.Identifier).Value.ToString();
        
        List<Parameter> parameters = ParseParameters();

        TypeBase returnType = new PrimitiveType(PrimitiveTypeKind.Void);
        if (Matches(TokenType.Punctuation, ":"))
        {
            Advance();
            returnType = ParseType(Advance());
        }
        
        BlockStatement block = ParseBlockStatement();
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Previous.Line, Previous.Column);
        
        return new FunctionDeclaration(name, returnType, parameters, block, modifiers, span);
    }

    private AstNode ParseEnumDeclaration(List<ModifierKind> modifiers)
    {
        Token first = Current;
        Advance();

        string name = Expect(TokenType.Identifier).Value.ToString();

        Expect(TokenType.Punctuation, "{");

        List<EnumValue> values = [];
        int index = 0;

        while (!Matches(TokenType.Punctuation, "}"))
        {
            string valueName = Expect(TokenType.Identifier).Value.ToString();

            int number = index++;

            if (Matches(TokenType.Operator, "="))
            {
                Advance();
                number = int.Parse(Expect(TokenType.Number).Value.ToString());
            }

            values.Add(new EnumValue(valueName, number));

            if (Matches(TokenType.Punctuation, ","))
                Advance();
        }

        Advance();

        SourceSpan span = new SourceSpan(first.Line, first.Column, Previous.Line, Previous.Column);

        NamedType.NamedTypes.Add(name);
        return new EnumDeclaration(name, values, modifiers, span); 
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
                initializer = ParseVariableDeclarationCore([]);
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
        
        TypeBase variableType = ParseType(Advance());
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

        SourceSpan span = new SourceSpan(first.Line, first.Column, Current.Line, Current.Column);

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
        TypeBase type = ParseType(Advance());
        
        string name = Expect(TokenType.Identifier).Value.ToString();
        
        ExpressionBase expression = null;
        if (Matches(TokenType.Operator, "="))
        {
            Advance();
            expression = ParseExpression();
        }
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Previous.Line, Previous.Column);
        
        return new Parameter(type, name, span,  expression);
    }
    
    private TypeBase ParseType(Token token)
    {
        TypeBase type = null;
        
        if (token.Type == TokenType.Keyword) 
            type = token.Value switch
            {
                "int" => new PrimitiveType(PrimitiveTypeKind.Integer),
                "str" => new PrimitiveType(PrimitiveTypeKind.String),
                "bool" => new PrimitiveType(PrimitiveTypeKind.Boolean),
                "float" => new PrimitiveType(PrimitiveTypeKind.Float),
                "char" => new PrimitiveType(PrimitiveTypeKind.Character),
                "void" => new PrimitiveType(PrimitiveTypeKind.Void),
                "byte" => new PrimitiveType(PrimitiveTypeKind.Byte),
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
        
        if (type == null)
            ThrowError("Error parsing type: type cannot be null.");
        
        return type;
    }

    private ExpressionBase ParseExpression(int precedence = 0)
    {
        ExpressionBase left = ParsePrefix(Advance());
        
        while (true)
        {
            if (TryParsePostfix(ref left))
                continue;

            if (precedence >= GetPrecedence(Current))
                break;

            left = ParseInfix(left, Advance());
        }
        
        return left;
    }

    private bool TryParsePostfix(ref ExpressionBase left)
    {
        Token token = Current;
        
        if (Matches(TokenType.Operator, "."))
        {
            left = ParseMember(left, token);
            return true;
        }

        if (Matches(TokenType.Punctuation, "("))
        {
            left = ParseCall(left, token);
            return true;
        }

        if (Matches(TokenType.Punctuation, "["))
        {
            left = ParseIndex(left, token);
            return true;
        }

        if (Matches(TokenType.Operator, "++") ||
            Matches(TokenType.Operator, "--"))
        {
            left = ParsePostfix(left, token);
            return true;
        }
            
        return false;
    }

    private ExpressionBase ParsePostfix(ExpressionBase left, Token token)
    {
        Advance();
        
        SourceSpan span = new SourceSpan(token.Line, token.Column, Current.Line, Current.Column);
        return new UnaryExpression(token, left, UnaryPosition.Postfix, span);
    }
    
    private ExpressionBase ParseMember(ExpressionBase left, Token token)
    {
        Advance();
                
        string name = Expect(TokenType.Identifier).Value.ToString();
                
        SourceSpan span = new SourceSpan(token.Line, token.Column, Current.Line, Current.Column);
        return new MemberExpression(left, name, span);
    }

    private ExpressionBase ParseCall(ExpressionBase left, Token token)
    {
        Expect(TokenType.Punctuation, "(");
        
        List<ExpressionBase> arguments = [];
        
        while (!Matches(TokenType.Punctuation, ")"))
        { 
            arguments.Add(ParseExpression());
            if (Matches(TokenType.Punctuation, ","))
                Advance();
            else
                break;
        }
        Advance();
        
        SourceSpan span = new SourceSpan(token.Line, token.Column, Current.Line, Current.Column);
        return new CallExpression(left, arguments, span);
    }

    private ExpressionBase ParseIndex(ExpressionBase left, Token token)
    {
        Advance();
        
        ExpressionBase index = ParseExpression();
        
        Expect(TokenType.Punctuation, "]");
        
        SourceSpan span = new SourceSpan(token.Line, token.Column, Current.Line, Current.Column);
        return new IndexExpression(left, index, span);
    }

    private ExpressionBase ParsePrefix(Token token)
    {
        SourceSpan span = new SourceSpan(token.Line, token.Column, Current.Line, Current.Column);
        switch (token.Type)
        {
            case TokenType.Number:
            case TokenType.String:
                return new LiteralExpression(token.Value.ToString(), span);
            case TokenType.Identifier:
                if (NamedType.NamedTypes.Contains(token.Value.ToString()))
                    return new TypeExpression(ParseType(token), span);
                return new IdentifierExpression(token.Value.ToString(), span);
            case TokenType.Keyword:
                if (token.Value is "true" or "false" or "null")
                    return new LiteralExpression(token.Value.ToString(), span);
                if (NamedType.NamedTypes.Contains(token.Value.ToString()))
                    return new TypeExpression(ParseType(token), span);
                break;
            case TokenType.Operator:
                if (token.Value is "-" or "!" or "++" or "--" or "&" or "*")
                    return new UnaryExpression(token, ParseExpression(100), UnaryPosition.Prefix, span);
                break;
            case TokenType.Punctuation:
                if (token.Value.ToString() == "(")
                {
                    ExpressionBase expression = ParseExpression();
                    
                    Expect(TokenType.Punctuation, ")");
                    
                    return expression;
                }
                break;
        }
        
        ThrowError($"Unexpected token {token.Value}");

        return null!;
    }

    private ExpressionBase ParseInfix(ExpressionBase left, Token op)
    {
        int precedence = GetPrecedence(op);

        ExpressionBase right = IsRightAssociative(op)
            ? ParseExpression(precedence - 1)
            : ParseExpression(precedence);

        SourceSpan span = new SourceSpan(op.Line, op.Column, Current.Line, Current.Column);

        if (IsAssignmentOperator(op))
            return new AssignmentExpression(left, right, span);

        return new BinaryExpression(op, left, right, span);
    }
    
    #endregion
    
    #region Helpers

    private bool IsRightAssociative(Token token) => token.Value is "=" or "+=" or "-=" or "*=" or "/=" or "**";
    
    private bool IsAssignmentOperator(Token token) => token.Value is "=" or "+=" or "-=" or "*=" or "/=";

    private bool IsTypeStart()
    {
        Token token = Current;

        return token.Type switch
        {
            TokenType.Keyword => token.Value is "int" or "str" or "bool" or "float" or "char",
            TokenType.Identifier => NamedType.NamedTypes.Contains(token.Value.ToString()),
            _ => false
        };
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

    private static int GetPrecedence(Token token)
    {
        return token.Value switch
        {
            "=" or "+=" or "-=" or "*=" or "/=" or "%=" => 10,
            "||" => 20,
            "&&" => 30,
            "|" => 40,
            "^" => 50,
            "&" => 60,
            "==" or "!=" => 70,
            "<" or ">" or "<=" or ">=" => 80,
            "<<" or ">>" => 90,
            "+" or "-" => 100,
            "*" or "/" or "%" => 110,
            "**" => 120,
            "." or "(" or "[" => 140,
            _ => 0
        };
    }
    
    #endregion
}