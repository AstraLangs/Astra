using Astra.Objects.Compiler;
using Astra.Objects.Enums;
using Astra.Objects.Parser;
using Astra.Objects.Parser.Expression;
using Astra.Objects.Parser.Statement;
using Astra.Objects.Parser.Statement.ControlFlow;
using Astra.Objects.Parser.Statement.Declaration;
using Astra.Objects.Parser.Types;
using Astra.Objects.Parser.Types.SemanticPhase;
using Astra.Objects.Semantic;

namespace Astra.Stages;

public class SemanticAnalyzer(ProgramNode mergedAst, ConsoleLogger logger, CompilerOptions options)
{
    private SemanticResult _result;
    private SymbolTable _modules = new();

    private Scope _currentScope;
    private FunctionSymbol _currentFunction;

    private int _intWidth = options.Target.IntWidth;

    public ProgramNode Analyze()
    {
        Collect(mergedAst);
        ResolveTypes(mergedAst);
        AnalyzeBodies(mergedAst);
        
        return mergedAst;
    }

    #region Collection

    private void Collect(ProgramNode mergedAst)
    {
        foreach (ModuleNode module in mergedAst.Modules)
        {
            ModuleSymbol moduleSymbol = new ModuleSymbol(module.Name, EnterNewScope());
            _modules.Add(moduleSymbol);
            
            CollectDeclarations(module.Declarations);
        }
    }

    private void CollectDeclarations(List<AstNode> nodes)
    {
        foreach (AstNode declaration in nodes)
        {
            switch (declaration)
            {
                case EntityDeclaration entityDecl:
                    CollectEntity(entityDecl);
                    break;
                case StructDeclaration structDecl:
                    CollectStruct(structDecl);
                    break;
                case InterfaceDeclaration interfaceDecl:
                    CollectInterface(interfaceDecl);
                    break;
                case EnumDeclaration enumDecl:
                    CollectEnum(enumDecl);
                    break;
                case BitsetDeclaration bitsetDecl:
                    CollectBitset(bitsetDecl);
                    break;
                case FunctionDeclaration functionDecl:
                    CollectFunction(functionDecl);
                    break;
                case VariableDeclaration variableDecl:
                    CollectVariable(variableDecl);
                    break;
            }
        }
    }

    private void CollectEntity(EntityDeclaration entityDecl)
    {
        Scope parentScope = _currentScope;
        
        EntitySymbol entitySymbol = new EntitySymbol(entityDecl.Name, EnterNewScope(), entityDecl.Modifiers, entityDecl.Span);
        
        parentScope.Declare(entitySymbol);
        
        CollectTypeParameters(entityDecl.TypeParameters);
        CollectDeclarations(entityDecl.Body.Statements);
        
        ExitScope();
    }
    
    private void CollectStruct(StructDeclaration structDecl)
    {
        Scope parentScope = _currentScope;
        
        StructSymbol structSymbol = new StructSymbol(structDecl.Name, EnterNewScope(), structDecl.Modifiers, structDecl.Span);
        
        parentScope.Declare(structSymbol);
        
        CollectTypeParameters(structDecl.TypeParameters);
        CollectDeclarations(structDecl.Fields);
        
        ExitScope();
    }
    
    private void CollectInterface(InterfaceDeclaration interfaceDecl)
    {
        Scope parentScope = _currentScope;
        
        InterfaceSymbol interfaceSymbol = new InterfaceSymbol(interfaceDecl.Name, EnterNewScope(), interfaceDecl.Modifiers, interfaceDecl.Span);
        
        parentScope.Declare(interfaceSymbol);
        
        CollectTypeParameters(interfaceDecl.TypeParameters);
        CollectDeclarations(interfaceDecl.Fields);
        
        ExitScope();
    }
    
    private void CollectEnum(EnumDeclaration enumDecl)
    {
        Scope parentScope = _currentScope;
        
        EnumSymbol enumSymbol = new EnumSymbol(enumDecl.Name, EnterNewScope(), enumDecl.Modifiers, enumDecl.Span);
        
        parentScope.Declare(enumSymbol);
        
        CollectEnumMembers(enumDecl.Members);
        
        ExitScope();
    }

    private void CollectEnumMembers(List<EnumMember> enumMembers)
    {
        foreach (EnumMember member in enumMembers)
        {
            EnumMemberSymbol enumMember = new EnumMemberSymbol(member.Name, member.Value, member.Span);
            
            _currentScope.Declare(enumMember);
        }
    }
    
    private void CollectBitset(BitsetDeclaration bitsetDecl)
    {
        Scope parentScope = _currentScope;
        
        BitsetSymbol bitsetSymbol = new BitsetSymbol(bitsetDecl.Name, EnterNewScope(), bitsetDecl.Modifiers, bitsetDecl.Span);
        
        parentScope.Declare(bitsetSymbol);
        
        CollectBitsetMembers(bitsetDecl.Members);
        
        ExitScope();
    }

    private void CollectBitsetMembers(List<BitsetMember> enumMembers)
    {
        foreach (BitsetMember member in enumMembers)
        {
            BitsetMemberSymbol bitsetMember = new BitsetMemberSymbol(member.Name, member.Value, member.Span);
            
            _currentScope.Declare(bitsetMember);
        }
    }
    
    private void CollectFunction(FunctionDeclaration functionDecl)
    {
        Scope parentScope = _currentScope;
        Scope newScope = EnterNewScope();
        
        List<ParameterSymbol> parameters = CollectParameters(functionDecl.Parameters);
        
        FunctionSymbol functionSymbol = new FunctionSymbol(functionDecl.Name, newScope, functionDecl.ReturnType, parameters, functionDecl.Modifiers, functionDecl.Span);
        
        parentScope.Declare(functionSymbol);
        
        CollectTypeParameters(functionDecl.TypeParameters);
        CollectDeclarations(functionDecl.Body.Statements);
        
        ExitScope();
    }

    private List<ParameterSymbol> CollectParameters(List<Parameter> parameters)
    {
        List<ParameterSymbol> parameterSymbols = [];

        foreach (Parameter parameter in parameters)
        {
            ParameterSymbol parameterSymbol = new ParameterSymbol(parameter.Identifier, parameter.Type, parameter.Span, parameter.Expression);
            
            parameterSymbols.Add(parameterSymbol);
            _currentScope.Declare(parameterSymbol);
        }
        
        return parameterSymbols;
    }

    private void CollectVariable(VariableDeclaration variableDecl)
    {
        VariableSymbol variableSymbol = new VariableSymbol(variableDecl.Name, variableDecl.Type, variableDecl.Modifiers, variableDecl.Expression, variableDecl.Span);
        
        _currentScope.Declare(variableSymbol);
    }

    private void CollectTypeParameters(List<TypeParameterType> typeParameters)
    {
        foreach (TypeParameterType typeParameter in typeParameters)
        {
            TypeParameterSymbol typeParameterSymbol = new(typeParameter.Name);

            _currentScope.Declare(typeParameterSymbol);
        }
    }
    
    #endregion
    
    #region Resolving

    private void ResolveTypes(ProgramNode program)
    {
        foreach (ModuleNode module in program.Modules)
        {
            ModuleSymbol symbol = _modules.GetModule(module.Name);
        
            _currentScope = symbol.Scope;            
            
            ResolveDeclarations(module.Declarations);
        }
    }

    private void ResolveDeclarations(List<AstNode> nodes)
    {
        foreach (AstNode node in nodes)
        {
            try
            {
                switch (node)
                {
                    case EntityDeclaration entityDecl:
                        ResolveEntity(entityDecl);
                        break;
                    case StructDeclaration structDecl:
                        ResolveStruct(structDecl);
                        break;
                    case InterfaceDeclaration interfaceDecl:
                        ResolveInterface(interfaceDecl);
                        break;
                    case FunctionDeclaration functionDecl:
                        ResolveFunction(functionDecl);
                        break;
                    case VariableDeclaration variableDecl:
                        ResolveVariable(variableDecl);
                        break;
                }
            }
            catch (SemanticException e)
            {
                logger.Report(e.Severity, e.Message, new SourceSpan(0, 0, 0, 0, logger.CurrentFile.Value));
            }
        }
    }

    private void ResolveEntity(EntityDeclaration entityDecl)
    {
        EntitySymbol symbol = GetSymbol<EntitySymbol>(entityDecl.Name);
        
        _currentScope = symbol.Scope;
        
        ResolveDeclarations(entityDecl.Body.Statements);
        ResolveInheritance(entityDecl);
        ResolveParameters(entityDecl.Parameters);
        
        ExitScope();
    }

    private void ResolveInheritance(EntityDeclaration entityDecl)
    {
        List<TypeBase> inheritance = [];
        foreach (TypeBase type in entityDecl.Inherits)
            inheritance.Add(ResolveType(type));

        entityDecl.Inherits = inheritance;
    }

    private void ResolveParameters(List<Parameter> parameters)
    {
        foreach (Parameter parameter in parameters)
        {
            TypeBase parameterType = ResolveType(parameter.Type);
            parameter.Type = parameterType;
        }
    }

    private void ResolveStruct(StructDeclaration structDecl)
    {
        StructSymbol symbol = GetSymbol<StructSymbol>(structDecl.Name);
        
        _currentScope = symbol.Scope;
        
        ResolveDeclarations(structDecl.Fields);
        
        ExitScope();
    }

    private void ResolveInterface(InterfaceDeclaration interfaceDecl)
    {
        InterfaceSymbol symbol = GetSymbol<InterfaceSymbol>(interfaceDecl.Name);
        
        _currentScope = symbol.Scope;
        
        ResolveDeclarations(interfaceDecl.Fields);
        
        ExitScope();
    }

    private void ResolveFunction(FunctionDeclaration functionDecl)
    {
        FunctionSymbol symbol = GetSymbol<FunctionSymbol>(functionDecl.Name);
        
        TypeBase returnType = ResolveType(functionDecl.ReturnType);
        functionDecl.ReturnType = returnType;
        symbol.ReturnType = returnType;
        
        _currentScope = symbol.Scope;
        
        ResolveDeclarations(functionDecl.Body.Statements);
        ResolveParameters(functionDecl.Parameters);
        
        ExitScope();
    }

    private void ResolveVariable(VariableDeclaration variableDecl)
    {
        VariableSymbol symbol = GetSymbol<VariableSymbol>(variableDecl.Name);
        
        variableDecl.Type = ResolveType(variableDecl.Type);
    }

    private TypeBase ResolveType(TypeBase type)
    {
        switch (type)
        {
            case NamedType namedType:
                return ResolveNamedType(namedType);
            case ArrayType arrayType:
                arrayType.BaseType = ResolveType(arrayType.BaseType);
                return arrayType;
            case PointerType pointerType:
                pointerType.BaseType = ResolveType(pointerType.BaseType);
                return pointerType;
            case GenericType genericType:
                genericType.BaseType = ResolveType(genericType.BaseType);
                
                for (int i = 0; i < genericType.TypeArguments.Count; i++)
                    genericType.TypeArguments[i] = ResolveType(genericType.TypeArguments[i]);
                
                return genericType;
            case PrimitiveType primitiveType:
                return ResolveSizedType(primitiveType);
            default:
                return type;
        }
    }

    private TypeBase ResolveSizedType(PrimitiveType primitiveType)
    {
        switch (_intWidth)
        {
            case 32:
                return primitiveType.TypeKind switch
                {
                    PrimitiveTypeKind.Int => new PrimitiveType(PrimitiveTypeKind.Int32),
                    PrimitiveTypeKind.UInt => new PrimitiveType(PrimitiveTypeKind.UInt32),
                    PrimitiveTypeKind.Float => new PrimitiveType(PrimitiveTypeKind.Float32),
                    _ => primitiveType
                };
            case 64:
                return primitiveType.TypeKind switch
                {
                    PrimitiveTypeKind.Int => new PrimitiveType(PrimitiveTypeKind.Int64),
                    PrimitiveTypeKind.UInt => new PrimitiveType(PrimitiveTypeKind.UInt64),
                    PrimitiveTypeKind.Float => new PrimitiveType(PrimitiveTypeKind.Float64),
                    _ => primitiveType
                };
        }
        
        return primitiveType;
    }

    private TypeBase ResolveNamedType(NamedType namedType)
    {
        SymbolBase symbol = GetSymbol<SymbolBase>(namedType.Name);
        
        return symbol switch
        {
            EntitySymbol entitySymbol => new EntityType(entitySymbol),
            StructSymbol structSymbol => new StructType(structSymbol),
            InterfaceSymbol interfaceSymbol => new InterfaceType(interfaceSymbol),
            EnumSymbol enumSymbol => new EnumType(enumSymbol),
            BitsetSymbol bitsetSymbol => new BitsetType(bitsetSymbol),
            _ => throw new SemanticException(DiagnosticSeverity.Error, "Symbol not found")
        };
    }
    
    #endregion
    
    #region Analysis

    private void AnalyzeBodies(ProgramNode program)
    {
        foreach (ModuleNode module in program.Modules)
        {
            ModuleSymbol symbol = _modules.GetModule(module.Name);

            _currentScope = symbol.Scope;

            AnalyzeDeclarations(module.Declarations);
        }
    }

    private void AnalyzeDeclarations(List<AstNode> nodes)
    {
        foreach (AstNode node in nodes)
        {
            try
            {
                switch (node)
                {
                    case EntityDeclaration entityDecl:
                        AnalyzeEntity(entityDecl);
                        break;
                    case StructDeclaration structDecl:
                        AnalyzeStruct(structDecl);
                        break;
                    case InterfaceDeclaration interfaceDecl:
                        AnalyzeInterface(interfaceDecl);
                        break;
                    case FunctionDeclaration functionDecl:
                        AnalyzeFunction(functionDecl);
                        break;
                    case VariableDeclaration variableDecl:
                        AnalyzeVariable(variableDecl);
                        break;
                    case ExpressionStatement expressionStatement:
                        AnalyzeExpression(expressionStatement.Expression, expressionStatement.Span);
                        break;
                }
            }
            catch (SemanticException e)
            {
                logger.Report(e.Severity, e.Message, e.Span ?? new SourceSpan(0, 0, 0, 0, logger.CurrentFile.Value));
            }
        }
    }

    private void AnalyzeEntity(EntityDeclaration entityDecl)
    {
        EntitySymbol symbol = GetSymbol<EntitySymbol>(entityDecl.Name);
        
        _currentScope = symbol.Scope;
        
        AnalyzeInheritance(entityDecl);
        AnalyzeParameters(entityDecl.Parameters);
        AnalyzeDeclarations(entityDecl.Body.Statements);
        
        ExitScope();
    }
    
    private void AnalyzeStruct(StructDeclaration structDecl)
    {
        StructSymbol symbol = GetSymbol<StructSymbol>(structDecl.Name);
        
        _currentScope = symbol.Scope;
        
        AnalyzeFields(structDecl.Fields);
        
        ExitScope();
    }
    
    private void AnalyzeInterface(InterfaceDeclaration interfaceDecl)
    {
        InterfaceSymbol symbol = GetSymbol<InterfaceSymbol>(interfaceDecl.Name);
        
        AnalyzeFields(interfaceDecl.Fields, true);
    }

    private void AnalyzeFunction(FunctionDeclaration functionDecl)
    {
        FunctionSymbol symbol = GetSymbol<FunctionSymbol>(functionDecl.Name);
        
        _currentScope = symbol.Scope;
        _currentFunction = symbol;
        
        AnalyzeParameters(functionDecl.Parameters);
        AnalyzeStatement(functionDecl.Body.Statements);
        
        ExitScope();
        _currentFunction = null;
    }

    private void AnalyzeVariable(VariableDeclaration variableDecl)
    {
        VariableSymbol symbol = GetSymbol<VariableSymbol>(variableDecl.Name);
        
        AnalyzeExpression(variableDecl.Expression, variableDecl.Span);
    }

    private void AnalyzeStatement(List<AstNode> statement)
    {
        foreach (AstNode statementNode in statement)
        {
            try
            {
                switch (statementNode)
                {
                    case ExpressionStatement expressionStatement:
                        AnalyzeExpression(expressionStatement.Expression, expressionStatement.Span);
                        break;
                    case VariableDeclaration variableDeclaration:
                        AnalyzeVariable(variableDeclaration);
                        break;
                    case ReturnStatement returnStatement:
                        AnalyzeReturnStatement(returnStatement);
                        break;
                }
            }
            catch (SemanticException e)
            {
                logger.Report(e.Severity, e.Message, e.Span ?? new SourceSpan(0, 0, 0, 0, logger.CurrentFile.Value));
            }
        }
    }
    
    private TypeBase AnalyzeExpression(ExpressionBase expression, SourceSpan span = null)
    {
        if (expression == null)
            throw new SemanticException(DiagnosticSeverity.Error, $"Expression cannot be null", span);

        return expression switch
        {
            ArrayLiteralExpression arrayLiteral => AnalyzeArrayLiteral(arrayLiteral),
            AssignmentExpression assignment => AnalyzeAssignment(assignment),
            BinaryExpression binary => AnalyzeBinary(binary),
            CallExpression call => AnalyzeCall(call),
            CastExpression cast => AnalyzeCast(cast),
            IdentifierExpression identifier => AnalyzeIdentifier(identifier),
            IndexExpression index => AnalyzeIndex(index),
            LiteralExpression literal => AnalyzeLiteral(literal),
            MemberExpression member => AnalyzeMember(member),
            StructLiteralExpression structLiteral => AnalyzeStructLiteral(structLiteral),
            TypeExpression type => AnalyzeType(type),
            UnaryExpression unary => AnalyzeUnary(unary),
            _ => throw new SemanticException(DiagnosticSeverity.Error, $"Unsupported expression: {expression.GetType().Name}", span)
        };
    }

    private TypeBase AnalyzeLiteral(LiteralExpression literal)
    {
        return literal.Kind switch
        {
            LiteralKind.Integer => ResolveSizedType(new PrimitiveType(PrimitiveTypeKind.Int)),
            LiteralKind.Float => ResolveSizedType(new PrimitiveType(PrimitiveTypeKind.Float)),
            LiteralKind.String => new PrimitiveType(PrimitiveTypeKind.String),
            LiteralKind.Character => new PrimitiveType(PrimitiveTypeKind.Character),
            LiteralKind.Boolean => new PrimitiveType(PrimitiveTypeKind.Boolean),
            LiteralKind.Null => new NullType(),
            _ => throw new ArgumentOutOfRangeException()
        };
    }

    private TypeBase AnalyzeIdentifier(IdentifierExpression identifier)
    {
        SymbolBase symbol = GetSymbol<SymbolBase>(identifier.Name);
        
        return symbol switch
        {
            VariableSymbol variable => variable.Type,
            ParameterSymbol parameter => parameter.Type,
            FieldSymbol field => field.Type,
            _ => throw new SemanticException(DiagnosticSeverity.Error, $"'{identifier.Name}' is not a value.", identifier.Span)
        };
    }

    private TypeBase AnalyzeBinary(BinaryExpression binary)
    {
        TypeBase leftType = AnalyzeExpression(binary.Left, binary.Span);
        TypeBase rightType = AnalyzeExpression(binary.Right, binary.Span);
        
        return binary.Operator switch
        {
            BinaryOperator.Add
                or BinaryOperator.Subtract
                or BinaryOperator.Multiply
                or BinaryOperator.Divide
                or BinaryOperator.Modulo
                => AnalyzeArithmetic(leftType, rightType, binary),
            BinaryOperator.Equal
                or BinaryOperator.NotEqual
                or BinaryOperator.Less
                or BinaryOperator.Greater
                or BinaryOperator.LessOrEqual
                or BinaryOperator.GreaterOrEqual
                => AnalyzeComparison(leftType, rightType, binary),
            BinaryOperator.BitwiseOr
                or BinaryOperator.BitwiseXor
                or BinaryOperator.BitwiseAnd
                => AnalyzeBitwise(leftType, rightType, binary),
            BinaryOperator.ShiftLeft
                or BinaryOperator.ShiftRight
                => AnalyzeShift(leftType, rightType, binary),
            BinaryOperator.LogicalAnd
                or BinaryOperator.LogicalOr
                => AnalyzeLogical(leftType, rightType, binary),
            _ => throw new InvalidOperationException()
        };
    }

    private TypeBase AnalyzeUnary(UnaryExpression unary)
    {
        TypeBase operand = AnalyzeExpression(unary.Operand);

        return unary.Operator switch
        {
            UnaryOperator.Negate => AnalyzeNegate(operand, unary),
            UnaryOperator.Not => AnalyzeNot(operand, unary),
            UnaryOperator.BitwiseNot => AnalyzeBitwiseNot(operand, unary),
            UnaryOperator.Increment => AnalyzeIncrement(operand, unary),
            UnaryOperator.Decrement => AnalyzeDecrement(operand, unary),
            UnaryOperator.AddressOf => AnalyzeAddressOf(operand, unary),
            UnaryOperator.Dereference => AnalyzeDereference(operand, unary),
        };
    }

    private TypeBase AnalyzeArithmetic(TypeBase leftType, TypeBase rightType, BinaryExpression expression)
    {
        if (!IsNumericType(leftType) || !IsNumericType(rightType))
            throw new SemanticException(DiagnosticSeverity.Error, "Arithmetic requires numeric operands.",  expression.Span);
        
        if (!AreTypesCompatible(leftType, rightType))
            throw new SemanticException(DiagnosticSeverity.Error, "Incompatible numeric types.",  expression.Span);
        
        return PromoteNumericTypes(leftType, rightType, expression);
    }

    private TypeBase AnalyzeComparison(TypeBase leftType, TypeBase rightType, BinaryExpression expression)
    {
        switch (expression.Operator)
        {
            case BinaryOperator.Equal:
            case BinaryOperator.NotEqual:
                AnalyzeEquality(leftType, rightType, expression);
                break;
            case BinaryOperator.Greater:
            case BinaryOperator.GreaterOrEqual:
            case BinaryOperator.Less:
            case BinaryOperator.LessOrEqual:
                AnalyzeOrdering(leftType, rightType, expression);
                break;
            default:
                throw new SemanticException(DiagnosticSeverity.Error, $"Unknown operator '{expression.Operator}'.", expression.Span);
        }
        
        return new PrimitiveType(PrimitiveTypeKind.Boolean);
    }

    private void AnalyzeEquality(TypeBase leftType, TypeBase rightType, ExpressionBase expression)
    {
        if (!AreTypesCompatible(leftType, rightType))
            throw new SemanticException(DiagnosticSeverity.Error, $"Types {GetTypeName(leftType)} and {GetTypeName(rightType)} are not compatible.", expression.Span);
    }

    private void AnalyzeOrdering(TypeBase leftType, TypeBase rightType, ExpressionBase expression)
    {
        if (!IsNumericType(leftType) || !IsNumericType(rightType))
            throw new SemanticException(DiagnosticSeverity.Error, "Ordering requires numeric operands.", expression.Span);
        
        PromoteNumericTypes(leftType, rightType, expression);
    }

    private TypeBase AnalyzeBitwise(TypeBase leftType, TypeBase rightType, BinaryExpression expression)
    {
        if (!IsIntegerType(GetPrimitiveKind(leftType)) || !IsIntegerType(GetPrimitiveKind(rightType)))
            throw new SemanticException(DiagnosticSeverity.Error, "Bitwise operators require integer operands.", expression.Span);
        return PromoteNumericTypes(leftType, rightType, expression);
    }

    private TypeBase AnalyzeShift(TypeBase leftType, TypeBase rightType, BinaryExpression expression)
    {
        if (!IsIntegerType(GetPrimitiveKind(leftType)) || !IsIntegerType(GetPrimitiveKind(rightType)))
            throw new SemanticException(DiagnosticSeverity.Error, "Bitwise operators require integer operands.", expression.Span);
        return leftType;
    }

    private TypeBase AnalyzeLogical(TypeBase leftType, TypeBase rightType, BinaryExpression expression)
    {
        if (!IsBoolean(GetPrimitiveKind(leftType)) ||  !IsBoolean(GetPrimitiveKind(rightType)))
            throw new SemanticException(DiagnosticSeverity.Error, $"Logical operation requires boolean operands.", expression.Span);
        
        return new PrimitiveType(PrimitiveTypeKind.Boolean);
    }

    private TypeBase AnalyzeNegate(TypeBase operand, UnaryExpression expression)
    {
        if (IsIntegerType(GetPrimitiveKind(operand)))
            return operand;
        
        throw new SemanticException(DiagnosticSeverity.Error, $"{expression.Operator} requires numeric operands.", expression.Span);
    }

    private TypeBase AnalyzeNot(TypeBase operand, UnaryExpression expression)
    {
        if (IsBoolean(GetPrimitiveKind(operand)))
            return operand;
        
        throw new SemanticException(DiagnosticSeverity.Error,  $"{expression.Operator} requires boolean operands.", expression.Span);
    }

    private TypeBase AnalyzeBitwiseNot(TypeBase operand, UnaryExpression expression)
    {
        PrimitiveTypeKind operandKind = GetPrimitiveKind(operand);
        if (IsIntegerType(operandKind) || IsBitsetType(operand))
            return operand;
            
        throw new SemanticException(DiagnosticSeverity.Error, $"{expression.Operator} requires integer or bitset operand.", expression.Span);
    }

    private TypeBase AnalyzeIncrement(TypeBase operand, UnaryExpression expression)
    {
        
    }

    private TypeBase AnalyzeDecrement(TypeBase operand, UnaryExpression expression)
    {
        
    }

    private TypeBase AnalyzeAddressOf(TypeBase operand, UnaryExpression expression)
    {
        
    }

    private TypeBase AnalyzeDereference(TypeBase operand, UnaryExpression expression)
    {
        
    }

    private void AnalyzeReturnStatement(ReturnStatement returnStatement)
    {
        FunctionSymbol function = _currentFunction;

        if (returnStatement.Expression == null && !IsVoid(function.ReturnType))
        {
            logger.Report(DiagnosticSeverity.Error, $"Function {function.Name} must return a value.", returnStatement.Span);
            return;
        }

        if (returnStatement.Expression != null && IsVoid(function.ReturnType))
        {
            logger.Report(DiagnosticSeverity.Error, $"Void function {function.Name} cannot return a value.", returnStatement.Span);
            return;
        }
        
        if (returnStatement.Expression == null)
            return;

        TypeBase expectedType = ResolveType(function.ReturnType);
        TypeBase actualType = AnalyzeExpression(returnStatement.Expression, returnStatement.Span);
        
        if (!AreTypesCompatible(expectedType, actualType))
            logger.Report(DiagnosticSeverity.Error, $"Cannot return {GetTypeName(actualType)} from a function returning {GetTypeName(expectedType)}.", returnStatement.Span);
    }

    private void AnalyzeInheritance(EntityDeclaration entityDecl)
    {
        if (entityDecl.Inherits.Count == 0) return;
        
        List<EntityType> baseEntities = [];
        HashSet<InterfaceSymbol> interfaces = [];
        
        foreach (TypeBase inherit in entityDecl.Inherits)
        {
            if (inherit == null)
                throw new SemanticException(DiagnosticSeverity.Error, "Cannot inherit from null", entityDecl.Span);
            Type type = inherit.GetType();
            
            if (type != typeof(EntityType) && type != typeof(InterfaceType))
                throw new SemanticException(DiagnosticSeverity.Error, $"Cannot inherit from a {type.Name}", entityDecl.Span);

            switch (inherit)
            {
                case EntityType entityType:
                    baseEntities.Add(entityType);
                    break;
                case InterfaceType interfaceType:
                    if (!interfaces.Add(interfaceType.Symbol))
                        logger.Report(DiagnosticSeverity.Error, $"Interface '{interfaceType.Symbol.Name}' is inherited more than once.", entityDecl.Span);
                    break;
            }
        }
        
        EntitySymbol symbol = GetSymbol<EntitySymbol>(entityDecl.Name);
        switch (baseEntities.Count)
        {
            case > 1:
                logger.Report(DiagnosticSeverity.Warning, $"Entity '{entityDecl.Name}' cannot inherit from multiple entities.", entityDecl.Span);
                break;
            case 1:
            {
                symbol.BaseEntity = baseEntities[0].Symbol;
                break;
            }
        }
        
        symbol.Interfaces.AddRange(interfaces);
    }

    private void AnalyzeParameters(List<Parameter> parameters)
    {
        foreach (Parameter parameter in parameters)
        {
            if (parameter.Expression == null)
                continue;
            
            TypeBase expectedType = ResolveType(parameter.Type);
            TypeBase actualType = AnalyzeExpression(parameter.Expression);
            
            if (!AreTypesCompatible(expectedType, actualType))
                logger.Report(DiagnosticSeverity.Error, $"Cannot assign {GetTypeName(actualType)} to parameter '{parameter.Identifier}' of type {GetTypeName(expectedType)}.", parameter.Span);
        }
    }

    private void AnalyzeFields(List<AstNode> fields, bool isInterface = false)
    {
        foreach (AstNode field in fields)
        {
            if (field is VariableDeclaration variableDecl)
            {
                if (variableDecl.Expression == null)
                    continue;
            
                TypeBase expectedType = ResolveType(variableDecl.Type);
                TypeBase actualType = AnalyzeExpression(variableDecl.Expression);
            
                if (!AreTypesCompatible(expectedType, actualType))
                    logger.Report(DiagnosticSeverity.Error, $"Cannot assign {GetTypeName(actualType)} to parameter '{variableDecl.Name}' of type {GetTypeName(expectedType)}.", variableDecl.Span);
            }
            else if (field is not FunctionDeclaration || !isInterface)
                logger.Report(DiagnosticSeverity.Error, $"Struct cannot contain a {field.GetType().Name}", field.Span);
        }
    }
    
    #endregion
    
    #region Validation
    
    private void ValidateInheritanceCycle(EntityDeclaration entityDecl)
    {
        HashSet<EntityType> visited = [];
        
        
    }
    
    #endregion
    
    #region Promotion

    private TypeBase PromoteNumericTypes(TypeBase leftType,  TypeBase rightType, ExpressionBase expression)
    {
        if (!IsNumericType(leftType) || !IsNumericType(rightType))
            throw new SemanticException(DiagnosticSeverity.Error, "Types are not numeric.", expression.Span);

        PrimitiveTypeKind promoted = PromoteNumericKinds(GetPrimitiveKind(leftType), GetPrimitiveKind(rightType));

        return new PrimitiveType(promoted);
    }

    private PrimitiveTypeKind PromoteNumericKinds(PrimitiveTypeKind leftKind, PrimitiveTypeKind rightKind)
    {
        if (leftKind == rightKind)
            return leftKind;

        if (IsFloatingType(leftKind) && IsFloatingType(rightKind))
            return PromoteFloatingKinds(leftKind, rightKind);
        if (IsFloatingType(leftKind) || IsFloatingType(rightKind))
            return PromoteMixedKinds(leftKind, rightKind);
            
        return PromoteIntegerKinds(leftKind, rightKind);
    }

    private PrimitiveTypeKind PromoteFloatingKinds(PrimitiveTypeKind left, PrimitiveTypeKind right) => GetWidth(left) >= GetWidth(right) ? left : right;

    private PrimitiveTypeKind PromoteMixedKinds(PrimitiveTypeKind left, PrimitiveTypeKind right)
    {
        PrimitiveTypeKind integer = IsFloatingType(left) ? right : left;
        PrimitiveTypeKind floating = IsFloatingType(left) ? left : right;
            
        int intBits = GetWidth(integer);

        if (IsSignedIntegerType(integer))
            intBits--;
        
        if (intBits <= GetWidth(floating))
            return floating;
        
        if (floating == PrimitiveTypeKind.Float16)
            return PrimitiveTypeKind.Float32;
        
        if (floating == PrimitiveTypeKind.Float32)
            return PrimitiveTypeKind.Float64;
        
        return floating;
    }

    private PrimitiveTypeKind PromoteIntegerKinds(PrimitiveTypeKind left, PrimitiveTypeKind right) => GetWidth(left) >= GetWidth(right) ? left : right;
    
    #endregion

    #region Helpers
    
    private int GetWidth(PrimitiveTypeKind type)
    {
        return type switch
        {
            PrimitiveTypeKind.Int or PrimitiveTypeKind.UInt or PrimitiveTypeKind.Float => _intWidth,
            PrimitiveTypeKind.Int8 or PrimitiveTypeKind.UInt8  => 8,
            PrimitiveTypeKind.Int16 or PrimitiveTypeKind.UInt16 or PrimitiveTypeKind.Float16 => 16,
            PrimitiveTypeKind.Int32 or PrimitiveTypeKind.UInt32 or PrimitiveTypeKind.Float32 => 32,
            PrimitiveTypeKind.Int64 or PrimitiveTypeKind.UInt64 or PrimitiveTypeKind.Float64 => 64,
            PrimitiveTypeKind.Int128 or PrimitiveTypeKind.UInt128 => 128
        };
    }

    private bool IsNumericType(TypeBase typeBase)
    {
        PrimitiveTypeKind kind = GetPrimitiveKind(typeBase);
        
        return IsIntegerType(kind) || IsFloatingType(kind);
    }

    private bool IsIntegerType(PrimitiveTypeKind kind) => IsSignedIntegerType(kind) || IsUnsignedIntegerType(kind);

    private bool IsSignedIntegerType(PrimitiveTypeKind kind)
    {
        return kind is 
            PrimitiveTypeKind.Int or
            PrimitiveTypeKind.Int8 or
            PrimitiveTypeKind.Int16 or
            PrimitiveTypeKind.Int32 or
            PrimitiveTypeKind.Int64 or
            PrimitiveTypeKind.Int128;
    }

    private bool IsUnsignedIntegerType(PrimitiveTypeKind kind)
    {
        return kind is 
            PrimitiveTypeKind.UInt or
            PrimitiveTypeKind.UInt8 or
            PrimitiveTypeKind.UInt16 or
            PrimitiveTypeKind.UInt32 or
            PrimitiveTypeKind.UInt64 or
            PrimitiveTypeKind.UInt128;
    }

    private bool IsFloatingType(PrimitiveTypeKind kind)
    {
        return kind is
            PrimitiveTypeKind.Float or
            PrimitiveTypeKind.Float16 or
            PrimitiveTypeKind.Float32 or
            PrimitiveTypeKind.Float64;
    }

    private bool IsBitsetType(TypeBase typeBase) => typeBase is BitsetType;

    private bool IsBoolean(PrimitiveTypeKind kind) => kind == PrimitiveTypeKind.Boolean;

    private string GetTypeName(TypeBase type)
    {
        switch (type)
        {
            case PrimitiveType primitiveType:
                return primitiveType.TypeKind.ToString().ToLower();
            case NamedType namedType:
                return namedType.Name;
            case EntityType entityType:
                return entityType.Symbol.Name;
            case StructType structType:
                return structType.Symbol.Name;
            case InterfaceType interfaceType:
                return interfaceType.Symbol.Name;
            case EnumType enumType:
                return enumType.Symbol.Name;
            case BitsetType bitsetType:
                return bitsetType.Symbol.Name;
            case ArrayType arrayType:
                return $"Array({GetTypeName(arrayType.BaseType)})";
            case PointerType pointerType:
                return $"Array({GetTypeName(pointerType.BaseType)})";
            default:
                return "null";
        }
    }
    
    private bool IsVoid(TypeBase type) => IsPrimitiveKind(type, out PrimitiveTypeKind primitiveType) && primitiveType == PrimitiveTypeKind.Void;

    private PrimitiveTypeKind GetPrimitiveKind(TypeBase type)
    {
        IsPrimitiveKind(type, out PrimitiveTypeKind primitiveType);
        return primitiveType;
    }

    private bool IsPrimitiveKind(TypeBase type, out PrimitiveTypeKind kind)
    {
        if (type is PrimitiveType primitiveType)
        {
            kind = primitiveType.TypeKind;
            return true;
        }
        
        kind = PrimitiveTypeKind.Undefined;
        return false;
    }

    private SymbolGroup GetSymbolGroup(string name)
    {
        SymbolGroup? group = _currentScope.Lookup(name);
        
        if (group == null)
            throw new SemanticException(DiagnosticSeverity.Error, "SymbolGroup not found");
        
        return group;
    }
    
    private T GetSymbol<T>(string name)
    {
        SymbolGroup group = GetSymbolGroup(name);
        T? symbol = group.Symbols.OfType<T>().FirstOrDefault();
        
        if (symbol == null)
            throw new  SemanticException(DiagnosticSeverity.Error, $"{typeof(T).Name} {name} not found");
        
        return symbol;
    }

    private bool AreTypesCompatible(TypeBase expectedType, TypeBase actualType)
    {
        if (expectedType is PrimitiveType expectedPrimitive && actualType is PrimitiveType actualPrimitive &&
            expectedPrimitive.TypeKind == actualPrimitive.TypeKind)
            return true;
        
        if (IsNumericType(expectedType) && IsNumericType(actualType))
            return true;
        
        if (actualType is NullType)
            return expectedType is PointerType or ArrayType or EntityType or InterfaceType;
        
        if (actualType is EntityType actualEntity1 && expectedType is EntityType expectedEntity)
            return IsDerivedFrom(actualEntity1.Symbol, expectedEntity.Symbol);
        
        if (actualType is EntityType actualEntity2 && expectedType is InterfaceType expectedInterface)
            return ImplementsInterface(actualEntity2.Symbol, expectedInterface.Symbol);
        
        return false;
    }

    private bool IsDerivedFrom(EntitySymbol symbol, EntitySymbol baseEntity)
    {
        EntitySymbol? current = symbol.BaseEntity;

        while (current != null)
        {
            if (current == baseEntity)
                return true;
            current = current.BaseEntity;
        }
        
        return false;
    }

    private bool ImplementsInterface(EntitySymbol entitySymbol, InterfaceSymbol interfaceSymbol)
    {
        if (entitySymbol.Interfaces.Contains(interfaceSymbol))
            return true;

        return entitySymbol.BaseEntity != null && ImplementsInterface(entitySymbol.BaseEntity, interfaceSymbol);
    }
    
    private Scope EnterNewScope() => _currentScope = new Scope(_currentScope, logger);
    
    private void ExitScope() => _currentScope = _currentScope.Parent ?? throw new InvalidOperationException("Cannot exit root scope");
    
    #endregion
}