using System.Linq.Expressions;
using Astra.Objects;
using Astra.Objects.Expression;
using Astra.Objects.Statement;
using Astra.Objects.Statement.ControlFlow;
using Astra.Objects.Statement.Declaration;
using Astra.Objects.Types;
using Newtonsoft.Json;
using BinaryExpression = Astra.Objects.Expression.BinaryExpression;
using IndexExpression = Astra.Objects.Expression.IndexExpression;
using MemberExpression = Astra.Objects.Expression.MemberExpression;
using UnaryExpression = Astra.Objects.Expression.UnaryExpression;

namespace Astra;

public class Parser(List<Token> tokens, HashSet<string> knownTypes)
{
    private int _pos;
    private readonly List<AstNode> _ast = [];
    
    private static readonly HashSet<string> BuiltinTypeNames =
    [
        "int",
        "int8",
        "int16",
        "int32",
        "int64",
        "int128",

        "uint",
        "uint8",
        "uint16",
        "uint32",
        "uint64",
        "uint128",

        "float32",
        "float64",

        "str",
        "bool",
        "char",
        "void",
        "byte",
        "sbyte"
    ];
    
    private Stack<HashSet<string>> genericParameters = [];
    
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
        
        if (IsType(current))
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
                "generic" => ModifierKind.Generic,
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
        TypeBase? type = ParseType(Advance());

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
        
        List<TypeParameterType> types = [];
        if (modifiers.Contains(ModifierKind.Generic))
            types = ParseGenericTypes();
        genericParameters.Push(TypeParametersToHashSet(types));
        
        List<Parameter> parameters = ParseParameters();
        
        BlockStatement block = ParseBlockStatement();
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Current.Line, Current.Column);
        
        genericParameters.Pop();
        return new EntityDeclaration(name, parameters, block, modifiers, types, span);
    }

    private AstNode ParseStructDeclaration(List<ModifierKind> modifiers)
    {
        Token first = Current;
        Advance();
        
        string name = Expect(TokenType.Identifier).Value.ToString();

        List<TypeParameterType> types = [];
        if (modifiers.Contains(ModifierKind.Generic))
            types = ParseGenericTypes();
        genericParameters.Push(TypeParametersToHashSet(types));

        List<StructField> fields = [];
        Expect(TokenType.Punctuation, "{");
        while (!Matches(TokenType.Punctuation, "}"))
        {
            List<ModifierKind> modifs = ParseModifiers();
            TypeBase? fieldType = ParseType(Advance());
            string fieldName = Expect(TokenType.Identifier).Value.ToString();
                
            fields.Add(new StructField(modifs, fieldType, fieldName));
            Expect(TokenType.Punctuation, ";");
        }
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Current.Line, Current.Column);
        
        Advance();
        
        genericParameters.Pop();
        return new StructDeclaration(name, fields, modifiers, types, span);
    }
    
    private AstNode ParseFunctionDeclaration(List<ModifierKind> modifiers)
    {
        Token first = Current;
        Advance();
        
        string name = Expect(TokenType.Identifier).Value.ToString();
        
        List<TypeParameterType> types = [];
        if (modifiers.Contains(ModifierKind.Generic))
            types = ParseGenericTypes();
        genericParameters.Push(TypeParametersToHashSet(types));

        List<Parameter> parameters = ParseParameters();

        TypeBase? returnType = new PrimitiveType(PrimitiveTypeKind.Void);
        if (Matches(TokenType.Punctuation, ":"))
        {
            Advance();
            returnType = ParseType(Advance());
        }
        
        BlockStatement block = ParseBlockStatement();
        
        SourceSpan span = new SourceSpan(first.Line, first.Column, Previous.Line, Previous.Column);

        genericParameters.Pop();
        return new FunctionDeclaration(name, returnType, parameters, block, modifiers, types, span);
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
            if (IsType(Current))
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
        
        TypeBase? variableType = ParseType(Advance());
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
        TypeBase? type = ParseType(Advance());
        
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

    private List<TypeParameterType> ParseGenericTypes()
    {
        Expect(TokenType.Operator, "<");

        List<TypeParameterType> genericTypes = [];
        while (!Matches(TokenType.Punctuation, ">"))
        {
            Token token = Advance();
            if (token.Type == TokenType.Identifier)
                genericTypes.Add(new TypeParameterType(token.Value.ToString()));
            
            if (Matches(TokenType.Punctuation, ","))
                Advance();
            else
                break;
        }
        Advance();
        
        return genericTypes;
    }
    
    private TypeBase? ParseType(Token token, bool throwError = true)
    {
        TypeBase? type = null;
        
        if (token.Type == TokenType.Keyword) 
            type = token.Value switch
            {
                "int" => new PrimitiveType(PrimitiveTypeKind.Int),
                "int8" => new PrimitiveType(PrimitiveTypeKind.Int8),
                "int16" => new PrimitiveType(PrimitiveTypeKind.Int16),
                "int32" => new PrimitiveType(PrimitiveTypeKind.Int32),
                "int64" => new PrimitiveType(PrimitiveTypeKind.Int64),
                "int128" => new PrimitiveType(PrimitiveTypeKind.Int128),
                
                "uint" => new PrimitiveType(PrimitiveTypeKind.UInt),
                "uint8" => new PrimitiveType(PrimitiveTypeKind.UInt8),
                "uint16" => new PrimitiveType(PrimitiveTypeKind.UInt16),
                "uint32" => new PrimitiveType(PrimitiveTypeKind.UInt32),
                "uint64" => new PrimitiveType(PrimitiveTypeKind.UInt64),
                "uint128" => new PrimitiveType(PrimitiveTypeKind.UInt128),
                
                "float32" => new PrimitiveType(PrimitiveTypeKind.Float32),
                "float64" => new PrimitiveType(PrimitiveTypeKind.Float64),
                
                "str" => new PrimitiveType(PrimitiveTypeKind.String),
                "char" => new PrimitiveType(PrimitiveTypeKind.Character),

                "bool" => new PrimitiveType(PrimitiveTypeKind.Boolean),
                "void" => new PrimitiveType(PrimitiveTypeKind.Void),
                
                "byte" => new PrimitiveType(PrimitiveTypeKind.UInt8),
                "sbyte" => new PrimitiveType(PrimitiveTypeKind.Int8),
                
                _ => null
            };
        else if(token.Type == TokenType.Identifier)
            if (knownTypes.Contains(token.Value.ToString()))
                type = new NamedType(token.Value.ToString());
            else if (IsGenericParameter(token.Value.ToString()))
                type = new TypeParameterType(token.Value.ToString());
        
        if (Matches(TokenType.Operator, "<"))
        {
            Advance();

            List<TypeBase> types = [];
            while (!Matches(TokenType.Operator, ">"))
            {
                types.Add(ParseType(Advance()));

                if (Matches(TokenType.Punctuation, ","))
                    Advance();
                else
                    break;
                
            }
            Advance();
            
            type = new GenericType(token.Value.ToString(), types);
        }
        
        while (type != null)
        {
            if (Matches(TokenType.Operator, "*"))
            {
                Advance();
                type = new PointerType(type);
            }
            else if (Matches(TokenType.Punctuation, "["))
            {
                Advance();
                
                ExpressionBase? size = null;
                if (!Matches(TokenType.Punctuation, "]"))
                    size = ParseExpression();
                
                Expect(TokenType.Punctuation, "]");
                
                type = new ArrayType(type, size);
            }
            else break;
        }
        
        if (type != null) return type;
        if (throwError)
            ThrowError($"Error parsing type: Couldn't identify type {token.Value} (Line {token.Line}, Column {token.Column})");
        else
            type = new PrimitiveType(PrimitiveTypeKind.Undefined);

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
            case TokenType.Char:
            case TokenType.String:
                return new LiteralExpression(token.Value.ToString(), span);
            case TokenType.Identifier:
                if (IsType(token))
                    return new TypeExpression(ParseType(token), span);
                return new IdentifierExpression(token.Value.ToString(), span);
            case TokenType.Keyword:
                if (token.Value is "true" or "false" or "null")
                    return new LiteralExpression(token.Value.ToString(), span);
                if (IsType(token))
                    return new TypeExpression(ParseType(token), span);
                break;
            case TokenType.Operator:
                if (token.Value is "-" or "!" or "++" or "--" or "&" or "*")
                    return new UnaryExpression(token, ParseExpression(100), UnaryPosition.Prefix, span);
                break;
            case TokenType.Punctuation:
                if (token.Value.ToString() == "(")
                    return ParseParenthesis(token, span);
                if (token.Value.ToString() == "[")
                    return ParseArrayLiteral(token, span);
                if (token.Value.ToString() == "{")
                    return ParseStructLiteral(token, span);
                break;
        }
        
        ThrowError($"Unexpected token {token.Value} (Line {token.Line}, Column {token.Column})");

        return null!;
    }

    private ExpressionBase ParseParenthesis(Token token, SourceSpan span)
    {
        ExpressionBase expression = ParseExpression();
                    
        Expect(TokenType.Punctuation, ")");

        if (expression is TypeExpression typeExpression)
        {
            ExpressionBase expression2 = ParseExpression();
                        
            return new CastExpression(typeExpression.Type, expression2, span);
        }
                    
        return expression;
    }

    private ExpressionBase ParseArrayLiteral(Token token, SourceSpan span)
    {
        List<ExpressionBase> elements = [];

        while (!Matches(TokenType.Punctuation, "]"))
        {
            elements.Add(ParseExpression());

            if (Matches(TokenType.Punctuation, ","))
            {
                Advance();
                if (Matches(TokenType.Punctuation, "]"))
                    break;
                continue;
            }
            break;
        }
        Advance();
        
        return new ArrayLiteralExpression(elements, span);
    }
    
    private ExpressionBase ParseStructLiteral(Token token, SourceSpan span)
    {
        List<ExpressionBase> elements = [];

        while (!Matches(TokenType.Punctuation, "}"))
        {
            elements.Add(ParseExpression());

            if (Matches(TokenType.Punctuation, ","))
            {
                Advance();
                if (Matches(TokenType.Punctuation, "}"))
                    break;
                continue;
            }
            break;
        }
        Advance();
        
        return new StructLiteralExpression(elements, span);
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

    private HashSet<string> TypeParametersToHashSet(List<TypeParameterType> types)
    {
        HashSet<string> typeParameters = [];
        foreach (TypeParameterType type in types)
            typeParameters.Add(type.Name);
        return typeParameters;
    }
    
    private bool IsGenericParameter(string name)
    {
        foreach (HashSet<string> scope in genericParameters)
            if (scope.Contains(name))
                return true; 
        return false;
    }

    private bool IsRightAssociative(Token token) => token.Value is "=" or "+=" or "-=" or "*=" or "/=" or "**";
    
    private bool IsAssignmentOperator(Token token) => token.Value is "=" or "+=" or "-=" or "*=" or "/=";

    private bool IsType(Token token) => BuiltinTypeNames.Contains(token.Value.ToString()) || 
                                        knownTypes.Contains(token.Value.ToString()) ||
                                        IsGenericParameter(token.Value.ToString());
    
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