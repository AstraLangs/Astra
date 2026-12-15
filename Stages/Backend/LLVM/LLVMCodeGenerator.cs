using System.Globalization;
using System.Numerics;
using Astra.Objects.Backend;
using Astra.Objects.Backend.LLVM;
using Astra.Objects.Enums;
using Astra.Objects.Interfaces;
using Astra.Objects.Parser;
using Astra.Objects.Parser.Expression;
using Astra.Objects.Parser.Expression.InterpolatedString;
using Astra.Objects.Parser.Statement;
using Astra.Objects.Parser.Statement.ControlFlow;
using Astra.Objects.Parser.Statement.Declaration;
using Astra.Objects.Semantic;
using Astra.Objects.Semantic.Symbols;
using Astra.Objects.TypeSystem;
using Astra.Objects.TypeSystem.SemanticPhase;
using LLVMSharp.Interop;
using BinaryExpression = Astra.Objects.Parser.Expression.BinaryExpression;
using IndexExpression = Astra.Objects.Parser.Expression.IndexExpression;
using MemberExpression = Astra.Objects.Parser.Expression.MemberExpression;
using UnaryExpression = Astra.Objects.Parser.Expression.UnaryExpression;

namespace Astra.Stages.Backend.LLVM;

public sealed class LLVMCodeGenerator(LLVMContextRef _context, BackendContext _backendContext)
{
    private Objects.TypeSystem.TypeSystem _typeSystem;
    
    private LLVMModuleContext _currentModuleContext;
    private Dictionary<SymbolBase, LLVMTypeRef> _types { get; } = [];
    private readonly Dictionary<SymbolBase, List<SymbolBase>> _fields = [];
    private Dictionary<string, (LLVMTypeRef, LLVMValueRef)> _functions { get; } = [];
    private Dictionary<SymbolBase, LLVMValueRef> _variables = [];
    
    private readonly Stack<LLVMBasicBlockRef> _breakTargets = [];
    private readonly Stack<LLVMBasicBlockRef> _continueTargets = [];
    
    private (FunctionDeclaration, LLVMValueRef) _currentFunction;
    
    private LLVMBuilderRef _builder;
    private LLVMBuilderRef _allocaBuilder;
    
    public void Generate(List<LLVMModuleContext> modules)
    {
        _typeSystem = new Objects.TypeSystem.TypeSystem(_backendContext.CompilerOptions);
        
        _builder = _context.CreateBuilder();
        _allocaBuilder = _context.CreateBuilder();
        
        foreach (LLVMModuleContext moduleContext in modules)
            GenerateDeclarations(moduleContext);

        foreach (LLVMModuleContext moduleContext in modules)
            DefineDeclarations(moduleContext);
        
        foreach (LLVMModuleContext moduleContext in modules)
            GenerateFunctions(moduleContext);
        
        foreach (LLVMModuleContext moduleContext in modules)
            GenerateGlobals(moduleContext);
        
        foreach (LLVMModuleContext moduleContext in modules)
            GenerateFunctionBodies(moduleContext);
        
        //DeclareStringRuntime();
    }
    
    #region Declaration Generation

    private void GenerateDeclarations(LLVMModuleContext moduleContext)
    {
        _currentModuleContext = moduleContext;

        GenerateDeclarations(
            moduleContext.Node.Declarations,
            moduleContext.Symbol.Scope);
    }

    private void GenerateDeclarations(List<AstNode> declarations, Scope scope)
    {
        foreach (AstNode decl in declarations)
        {
            switch (decl)
            {
                case EntityDeclaration entityDecl:
                    GenerateEntityDecl(entityDecl, scope);
                    
                    EntitySymbol entitySymbol = GetSymbol<EntitySymbol>(entityDecl.Name, scope);
                    GenerateDeclarations(entityDecl.Body.Statements, entitySymbol.Scope);
                    break;
                case StructDeclaration structDecl:
                    GenerateStructDecl(structDecl, scope);
                    break;
                case EnumDeclaration enumDecl:
                    GenerateEnumDecl(enumDecl, scope);
                    break;
                case BitsetDeclaration bitsetDecl:
                    GenerateBitsetDecl(bitsetDecl, scope);
                    break;
            }
        }
    }
    
    private void GenerateEntityDecl(EntityDeclaration entityDecl, Scope scope)
    {
        EntitySymbol entitySymbol = GetSymbol<EntitySymbol>(entityDecl.Name, scope);

        if (_types.ContainsKey(entitySymbol))
            return;

        string name = GetMangledName(entitySymbol);

        LLVMTypeRef type = _context.CreateNamedStruct(name);

        _types.Add(entitySymbol, type);
    }
    
    private void GenerateStructDecl(StructDeclaration structDecl, Scope scope)
    {
        StructSymbol structSymbol = GetSymbol<StructSymbol>(structDecl.Name, scope);

        if (_types.ContainsKey(structSymbol))
            return;

        string name = GetMangledName(structSymbol);

        LLVMTypeRef type = _context.CreateNamedStruct(name);

        _types.Add(structSymbol, type);
    }
    
    private void GenerateEnumDecl(EnumDeclaration enumDecl, Scope scope)
    {
        EnumSymbol enumSymbol = GetSymbol<EnumSymbol>(enumDecl.Name, scope);

        if (_types.ContainsKey(enumSymbol))
            return;

        uint memberCount = (uint)enumSymbol.MemberCount;
        if (memberCount <= 0) throw new ArgumentOutOfRangeException(nameof(memberCount));
        
        int requiredBits = BitOperations.Log2(memberCount - 1) + 1;
        uint storageWidth = BitOperations.RoundUpToPowerOf2((uint)Math.Max(8, requiredBits));
        
        LLVMTypeRef type = _context.GetIntType(storageWidth);
        _types.Add(enumSymbol, type);
    }
    
    private void GenerateBitsetDecl(BitsetDeclaration bitsetDecl, Scope scope)
    {
        BitsetSymbol bitsetSymbol = GetSymbol<BitsetSymbol>(bitsetDecl.Name, scope);

        if (_types.ContainsKey(bitsetSymbol))
            return;

        int memberCount = bitsetSymbol.MemberCount;
        if (memberCount <= 0) throw new ArgumentOutOfRangeException(nameof(memberCount));
        
        uint storageWidth = BitOperations.RoundUpToPowerOf2((uint)memberCount);
        
        LLVMTypeRef type = _context.GetIntType(storageWidth);
        _types.Add(bitsetSymbol, type);
    }

    #endregion
    
    #region Declaration Definition

    private void DefineDeclarations(LLVMModuleContext moduleContext)
    {
        _currentModuleContext = moduleContext;
        
        DefineDeclarations(_currentModuleContext.Node.Declarations, _currentModuleContext.Symbol.Scope);
    }
    
    private void DefineDeclarations(List<AstNode> declarations, Scope scope)
    {
        foreach (AstNode declaration in declarations)
        {
            switch (declaration)
            {
                case EntityDeclaration entity:
                    DefineEntityDecl(entity, scope);
                    break;

                case StructDeclaration structure:
                    DefineStructDecl(structure, scope);
                    break;
            }
        }
    }

    private void DefineEntityDecl(EntityDeclaration entityDecl, Scope scope)
    {
        EntitySymbol entitySymbol = GetSymbol<EntitySymbol>(entityDecl.Name, scope);

        if (!_types.TryGetValue(entitySymbol, out LLVMTypeRef type))
            throw new InvalidOperationException(
                $"LLVM type for entity '{entitySymbol.Name}' has not been generated.");

        List<VariableDeclaration> declarations = entityDecl.Body.Statements.OfType<VariableDeclaration>().ToList();

        List<SymbolBase> fields = [];
        List<LLVMTypeRef> members = [];

        foreach (VariableDeclaration declaration in declarations)
        {
            VariableSymbol symbol = GetSymbol<VariableSymbol>(declaration.Name, entitySymbol.Scope);

            fields.Add(symbol);
            members.Add(GetLLVMType(symbol.Type));
        }

        _fields.Add(entitySymbol, fields);

        DefineDeclarations(entityDecl.Body.Statements, entitySymbol.Scope);

        type.StructSetBody(members.ToArray(), false);
    }

    private void DefineStructDecl(StructDeclaration structDecl, Scope scope)
    {
        StructSymbol structSymbol = GetSymbol<StructSymbol>(structDecl.Name, scope);
        
        if (!_types.TryGetValue(structSymbol, out LLVMTypeRef type))
            throw new InvalidOperationException($"LLVM type for struct '{structSymbol.Name}' has not been generated.");
        
        List<SymbolBase> fields = [];
        List<LLVMTypeRef> members = [];

        foreach (VariableDeclaration declaration in structDecl.Fields.OfType<VariableDeclaration>())
        {
            FieldSymbol symbol = GetSymbol<FieldSymbol>(declaration.Name, structSymbol.Scope);

            fields.Add(symbol);
            members.Add(GetLLVMType(symbol.Type));
        }

        _fields.Add(structSymbol, fields);
        
        type.StructSetBody(members.ToArray(), false);
    }

    #endregion
    
    #region Function Generation

    private void GenerateFunctions(LLVMModuleContext moduleContext)
    {
        _currentModuleContext = moduleContext;
        
        GenerateFunctions(_currentModuleContext.Node.Declarations, _currentModuleContext.Symbol.Scope);
    }
    
    private void GenerateFunctions(List<AstNode> declarations, Scope scope)
    {
        foreach (AstNode decl in declarations)
        {
            switch (decl)
            {
                case EntityDeclaration entityDecl:
                    GenerateFunctions(entityDecl.Body.Statements, ((EntitySymbol)scope.LookupLocal(entityDecl.Name).Symbols.First()).Scope);
                    break;
                case FunctionDeclaration functionDecl:
                    GenerateFunction(functionDecl, scope);
                    break;
            }
        }
    }

    private void GenerateFunction(FunctionDeclaration functionDecl, Scope scope)
    {
        FunctionSymbol functionSymbol = GetSymbol<FunctionSymbol>(functionDecl.Name, scope);
        
        string name = GetMangledName(functionSymbol);
        
        if (_functions.ContainsKey(name))
            return;
        
        LLVMTypeRef returnType = GetLLVMType(functionDecl.ReturnType);
        
        LLVMTypeRef[] parameterTypes = functionDecl.Parameters.Select(p => GetLLVMType(p.Type)).ToArray();
        
        LLVMTypeRef functionType = LLVMTypeRef.CreateFunction(returnType, parameterTypes);
        
        LLVMValueRef function = _currentModuleContext.Module.AddFunction(name, functionType);
        
        _functions.Add(name, (functionType, function));
    }

    private void GenerateFunctionBodies(LLVMModuleContext moduleContext)
    {
        _currentModuleContext = moduleContext;
        
        GenerateFunctionBodies(_currentModuleContext.Node.Declarations, _currentModuleContext.Symbol.Scope);
    }

    private void GenerateFunctionBodies(List<AstNode> declarations, Scope scope)
    {
        foreach (AstNode node in declarations)
        {
            switch (node)
            {
                case FunctionDeclaration functionDecl:
                    FunctionSymbol functionSymbol = GetSymbol<FunctionSymbol>(functionDecl.Name, scope);
                    GenerateFunctionBody(functionDecl, functionSymbol);
                    break;
                case EntityDeclaration entityDecl:
                    EntitySymbol entitySymbol = GetSymbol<EntitySymbol>(entityDecl.Name, scope);
                    GenerateFunctionBodies(entityDecl.Body.Statements, entitySymbol.Scope);
                    break;
            }
        }
    }

    private void GenerateFunctionBody(FunctionDeclaration functionDecl, FunctionSymbol functionSymbol)
    {
        if (functionDecl.Modifiers.Contains(ModifierKind.Extern))
            return;
        
        string name = GetMangledName(functionSymbol);

        if (!_functions.TryGetValue(name, out (LLVMTypeRef, LLVMValueRef) function))
            throw new InvalidOperationException($"LLVM function '{name}' has not been declared.");
        _currentFunction = (functionDecl, function.Item2);

        LLVMBasicBlockRef entryBlock = _context.AppendBasicBlock(function.Item2, "entry");

        _builder.PositionAtEnd(entryBlock);

        for (uint i = 0; i < functionSymbol.Parameters.Count; i++)
        {
            ParameterSymbol parameterSymbol = functionSymbol.Parameters[(int)i];

            LLVMValueRef parameter = function.Item2.GetParam(i);
            
            LLVMTypeRef parameterType = GetLLVMType(parameterSymbol.Type);

            LLVMValueRef storage = _builder.BuildAlloca(parameterType, parameterSymbol.Name);
            
            bool isVolatile = parameterSymbol.Modifiers.Contains(ModifierKind.Volatile);
            BuildStore(parameter, storage, isVolatile);

            _variables.Add(parameterSymbol, storage);
        }

        GenerateBlock(functionDecl.Body, functionSymbol.Scope);
        
        LLVMBasicBlockRef currentBlock = LLVMNative.GetInsertBlock(_builder);
        LLVMValueRef terminator = LLVMNative.GetBasicBlockTerminator(currentBlock);

        if (terminator.Handle == IntPtr.Zero)
        {
            if (functionSymbol.ReturnType is PrimitiveType { TypeKind: PrimitiveTypeKind.Void })
                _builder.BuildRetVoid();
            else
                throw new InvalidOperationException($"Function '{functionSymbol.Name}' has to have a return value.");
        }
    }

    private void GenerateBlock(BlockStatement block, Scope scope)
    {
        foreach (AstNode statement in block.Statements)
        {
            switch (statement)
            {
                case VariableDeclaration variableDecl:
                    GenerateVariableDecl(variableDecl, scope);
                    break;
                case BreakStatement:
                    GenerateBreakStatement();
                    break;
                case ContinueStatement:
                    GenerateContinueStatement();
                    break;
                case ForStatement forStatement:
                    GenerateForStatement(forStatement);
                    break;
                case IfStatement ifStatement:
                    GenerateIfStatement(ifStatement);
                    break;
                case ReturnStatement returnStatement:
                    GenerateReturnStatement(returnStatement);
                    break;
                case WhileStatement whileStatement:
                    GenerateWhileStatement(whileStatement);
                    break;
                case ExpressionStatement expressionStatement:
                    GenerateExpression(expressionStatement.Expression);
                    break;
            }
        }
    }
    
    #endregion

    #region Statements
    
    private void GenerateVariableDecl(VariableDeclaration variableDecl, Scope scope)
    {
        VariableSymbol variableSymbol = GetSymbol<VariableSymbol>(variableDecl.Name, scope);

        LLVMValueRef storage;

        if (variableDecl.Expression is ArrayLiteralExpression arrayLiteral && variableSymbol.Type is ArrayType { ArraySize: not LiteralExpression } arrayType)            
            storage = GenerateRuntimeArrayLiteral(arrayLiteral, arrayType);
        else
        {
            LLVMTypeRef variableType = GetLLVMType(variableSymbol.Type);
            storage = CreateEntryAlloca(variableType, variableSymbol.Name);

            if (variableDecl.Expression != null)
            {
                LLVMValueRef value = GenerateExpression(variableDecl.Expression, variableDecl.Type);
                
                bool isVolatile = variableSymbol.Modifiers.Contains(ModifierKind.Volatile);
                BuildStore(value, storage, isVolatile);
            }
        }

        _variables.Add(variableSymbol, storage);
    }

    private void GenerateBreakStatement()
    {
        if (_breakTargets.Count == 0)
            throw new InvalidOperationException("Break outside a loop.");

        _builder.BuildBr(_breakTargets.Peek());
    }

    private void GenerateContinueStatement()
    {
        if (_continueTargets.Count == 0)
            throw new InvalidOperationException("Continue outside a loop.");

        _builder.BuildBr(_continueTargets.Peek());
    }

    private void GenerateForStatement(ForStatement forStatement)
    {
        if (forStatement.Initializer != null)
            GenerateVariableDecl((VariableDeclaration)forStatement.Initializer, forStatement.Scope);

        LLVMBasicBlockRef conditionBlock = _context.AppendBasicBlock(_currentFunction.Item2, "ForCondition");
        LLVMBasicBlockRef bodyBlock = _context.AppendBasicBlock(_currentFunction.Item2, "ForBody");
        LLVMBasicBlockRef incrementBlock = _context.AppendBasicBlock(_currentFunction.Item2, "ForIncrement");
        LLVMBasicBlockRef endBlock = _context.AppendBasicBlock(_currentFunction.Item2, "ForEnd");

        _builder.BuildBr(conditionBlock);

        _builder.PositionAtEnd(conditionBlock);

        if (forStatement.Condition != null)
        {
            LLVMValueRef condition = GenerateExpression(forStatement.Condition);
            _builder.BuildCondBr(condition, bodyBlock, endBlock);
        }
        else
            _builder.BuildBr(bodyBlock);

        _builder.PositionAtEnd(bodyBlock);

        GenerateBlock(forStatement.Body, forStatement.Body.Scope);

        if (_builder.InsertBlock.Terminator.Handle == IntPtr.Zero)
            _builder.BuildBr(incrementBlock);

        _builder.PositionAtEnd(incrementBlock);

        if (forStatement.Increment != null)
            GenerateExpression(forStatement.Increment);

        if (_builder.InsertBlock.Terminator.Handle == IntPtr.Zero)
            _builder.BuildBr(conditionBlock);

        _builder.PositionAtEnd(endBlock);
    }

    private void GenerateIfStatement(IfStatement ifStatement)
    {
        LLVMBasicBlockRef thenBlock =  _context.AppendBasicBlock(_currentFunction.Item2, "IfThen");
        LLVMBasicBlockRef endBlock = _context.AppendBasicBlock(_currentFunction.Item2, "IfEnd");
        LLVMBasicBlockRef elseBlock = ifStatement.ElseStatement != null ? _context.AppendBasicBlock(_currentFunction.Item2, "IfElse") : endBlock;
        
        LLVMValueRef condition = GenerateExpression(ifStatement.Condition);
        
        _builder.BuildCondBr(condition, thenBlock, elseBlock);
        _builder.PositionAtEnd(thenBlock);

        GenerateBlock(ifStatement.Body, ifStatement.Body.Scope);

        if (_builder.InsertBlock.Terminator.Handle == IntPtr.Zero)
            _builder.BuildBr(endBlock);
        
        if (ifStatement.ElseStatement != null)
        {
            _builder.PositionAtEnd(elseBlock);

            if (ifStatement.ElseStatement is IfStatement elseIfStatement)
                GenerateIfStatement(elseIfStatement);
            else if (ifStatement.ElseStatement is BlockStatement blockStatement)
                GenerateBlock(blockStatement,  blockStatement.Scope);

            if (_builder.InsertBlock.Terminator.Handle == IntPtr.Zero)
                _builder.BuildBr(endBlock);
        }

        _builder.PositionAtEnd(endBlock);
    }

    private void GenerateReturnStatement(ReturnStatement returnStatement)
    {
        if (returnStatement.Expression == null)
        {
            _builder.BuildRetVoid();
            return;
        }

        LLVMValueRef value = GenerateExpression(returnStatement.Expression, _currentFunction.Item1.ReturnType);
        _builder.BuildRet(value);
    }

    private void GenerateWhileStatement(WhileStatement whileStatement)
    {
        LLVMBasicBlockRef conditionBlock = _context.AppendBasicBlock(_currentFunction.Item2, "WhileCondition");
        LLVMBasicBlockRef bodyBlock = _context.AppendBasicBlock(_currentFunction.Item2, "WhileBody");
        LLVMBasicBlockRef endBlock = _context.AppendBasicBlock(_currentFunction.Item2, "WhileEnd");

        _builder.BuildBr(conditionBlock);
        _builder.PositionAtEnd(conditionBlock);

        LLVMValueRef condition = GenerateExpression(whileStatement.Condition);

        _builder.BuildCondBr(condition, bodyBlock, endBlock);

        _breakTargets.Push(endBlock);
        _continueTargets.Push(conditionBlock);

        _builder.PositionAtEnd(bodyBlock);
        GenerateBlock(whileStatement.Body, whileStatement.Body.Scope);

        _breakTargets.Pop();
        _continueTargets.Pop();

        if (_builder.InsertBlock.Terminator.Handle == IntPtr.Zero)
            _builder.BuildBr(conditionBlock);

        _builder.PositionAtEnd(endBlock);
    }

    #endregion
    
    #region Expressions
    
    private LLVMValueRef GenerateExpression(ExpressionBase expression, TypeBase expectedType = null)
    {
        LLVMValueRef value = expression switch
        {
            CallExpression call => GenerateCallExpression(call),
            IdentifierExpression identifier => GenerateIdentifierExpression(identifier),
            MemberExpression member => GenerateMemberExpression(member),
            BinaryExpression binary => GenerateBinaryExpression(binary),
            ComparisonExpression comparison => GenerateComparisonExpression(comparison),
            UnaryExpression unary => GenerateUnaryExpression(unary),
            AssignmentExpression assignment => GenerateAssignmentExpression(assignment),
            IndexExpression index => GenerateIndexExpression(index),
            //InterpolatedStringExpression interpolatedString => GenerateInterpolatedStringExpression(interpolatedString),
            CastExpression cast => GenerateCastExpression(cast),
            ArrayLiteralExpression array => GenerateArrayLiteralExpression(array),
            StructLiteralExpression structure => GenerateStructLiteralExpression(structure),
            LiteralExpression literal => GenerateLiteralExpression(literal, expectedType),
            //TypeExpression type => GenerateTypeExpression(type),
            _ => throw new NotSupportedException($"Unsupported expression: {expression.GetType().Name}")
        };

        if (expectedType != null)
            value = ConvertValue(value, GetExpressionType(expression), expectedType);

        return value;
    }

    private LLVMValueRef GenerateCallExpression(CallExpression call)
    {
        FunctionSymbol functionSymbol = (FunctionSymbol)call.ResolvedSymbol ?? throw new InvalidOperationException("Unresolved function call.");

        string name = GetMangledName(functionSymbol);

        if (!_functions.TryGetValue(name, out (LLVMTypeRef, LLVMValueRef) function))
            throw new InvalidOperationException($"Function '{name}' was not declared.");

        List<LLVMValueRef> arguments = [];

        for (int i = 0; i < call.Args.Count; i++)
        {
            TypeBase sourceType = GetExpressionType(call.Args[i]);
            TypeBase targetType = functionSymbol.Parameters[i].Type;

            LLVMValueRef argument = GenerateExpression(call.Args[i], sourceType);
            argument = ConvertValue(argument, sourceType, targetType);

            arguments.Add(argument);
        }

        return _builder.BuildCall2(function.Item1, function.Item2, arguments.ToArray(), functionSymbol.ReturnType is PrimitiveType { TypeKind: PrimitiveTypeKind.Void } ? "" : "call");
    }

    private LLVMValueRef GenerateIdentifierExpression(IdentifierExpression identifierExpression)
    {
        SymbolBase symbol = identifierExpression.ResolvedSymbol.Symbols.FirstOrDefault();

        if (!_variables.TryGetValue(symbol, out LLVMValueRef storage))
            throw new InvalidOperationException("Variable storage not found.");

        if (symbol is VariableSymbol { Type: ArrayType arrayType } && arrayType.ArraySize is not LiteralExpression)
            return storage;

        return _builder.BuildLoad2(GetLLVMType(identifierExpression.ResolvedType), storage, identifierExpression.Name);
    }

    private LLVMValueRef GenerateMemberExpression(MemberExpression memberExpression)
    {
        LLVMValueRef address = GenerateAddress(memberExpression);

        TypeBase type = memberExpression.ResolvedType ?? throw new InvalidOperationException($"Member '{memberExpression.Member}' has no resolved type.");

        return _builder.BuildLoad2(GetLLVMType(type), address, memberExpression.Member);
    }

    private LLVMValueRef GenerateBinaryExpression(BinaryExpression binary)
    {
        TypeBase commonType = _typeSystem.PromoteTypes(GetExpressionType(binary.Left),  GetExpressionType(binary.Right));
        
        LLVMValueRef left = GenerateExpression(binary.Left, commonType);
        LLVMValueRef right = GenerateExpression(binary.Right, commonType);
        
        bool isFloat = Objects.TypeSystem.TypeSystem.IsFloatingType(commonType);
        bool isSigned = Objects.TypeSystem.TypeSystem.IsSignedIntegerType(commonType);
        
        bool shouldWiden = !isFloat && binary.Operator is
            BinaryOperator.Add or
            BinaryOperator.Subtract or
            BinaryOperator.Multiply;

        if (shouldWiden)
        {
            LLVMTypeRef widerType = GetWiderIntegerType(left.TypeOf);

            left = ExtendInteger(left, widerType, isSigned);
            right = ExtendInteger(right, widerType, isSigned);
        }

        switch (binary.Operator)
        {
            case BinaryOperator.Add:
                if (isFloat)
                    return _builder.BuildFAdd(left, right, "fadd");
                return _builder.BuildAdd(left, right, "add");
            case BinaryOperator.Subtract:
                if (isFloat)
                    return _builder.BuildFSub(left, right, "fsub");
                return _builder.BuildSub(left, right, "sub");
            case BinaryOperator.Multiply:
                if (isFloat)
                    return _builder.BuildFMul(left, right, "fmul");
                return _builder.BuildMul(left, right, "mul");
            case BinaryOperator.Divide:
                if (isFloat)
                    return _builder.BuildFDiv(left, right, "fdiv");
                if (isSigned)
                    return _builder.BuildSDiv(left, right, "sdiv");
                return _builder.BuildUDiv(left, right, "udiv");
            case BinaryOperator.Modulo:
                if (isFloat)
                    return _builder.BuildFRem(left, right, "frem");
                if (isSigned)
                    return _builder.BuildSRem(left, right, "srem");
                return _builder.BuildURem(left, right, "urem");
            case BinaryOperator.BitwiseAnd or BinaryOperator.LogicalAnd:
                return _builder.BuildAnd(left, right, "and");
            case BinaryOperator.BitwiseOr or  BinaryOperator.LogicalOr:
                return _builder.BuildOr(left, right, "or");
            case BinaryOperator.BitwiseXor or BinaryOperator.LogicalXor:
                return _builder.BuildXor(left, right, "xor");
            case BinaryOperator.ShiftLeft:
                return _builder.BuildShl(left, right, "shl");
            case BinaryOperator.ShiftRight:
                if (isSigned)
                    return _builder.BuildAShr(left, right, "ashr");
                return _builder.BuildLShr(left, right, "lshr");
            default:
                throw new NotSupportedException($"Unsupported binary operator: {binary.Operator}");
        }
    }
    
    private LLVMValueRef GenerateComparisonExpression(ComparisonExpression comparison)
    {
        TypeBase commonType = comparison.CommonType;

        LLVMValueRef left = GenerateExpression(comparison.Left, commonType);
        LLVMValueRef right = GenerateExpression(comparison.Right, commonType);
        
        bool isFloat = Objects.TypeSystem.TypeSystem.IsFloatingType(commonType);
        bool isSigned = Objects.TypeSystem.TypeSystem.IsSignedIntegerType(commonType);
        
        if (!isFloat)
            (left, right) = NormalizeIntegerOperands(left, right, isSigned);
        
        LLVMTypeRef leftType = left.TypeOf;
        LLVMTypeRef rightType = right.TypeOf;

        switch (comparison.Operator)
        {
            case ComparisonOperator.Equal:
                if (isFloat)
                    return _builder.BuildFCmp(LLVMRealPredicate.LLVMRealOEQ, left, right, "fcmp");
                return _builder.BuildICmp(LLVMIntPredicate.LLVMIntEQ, left, right, "icmp");
            case ComparisonOperator.NotEqual:
                if (isFloat)
                    return _builder.BuildFCmp(LLVMRealPredicate.LLVMRealONE, left, right, "fcmp");
                return _builder.BuildICmp(LLVMIntPredicate.LLVMIntNE, left, right, "icmp");
            case ComparisonOperator.Less:
                if (isFloat)
                    return _builder.BuildFCmp(LLVMRealPredicate.LLVMRealOLT, left, right, "fcmp");
                if (isSigned)
                    return _builder.BuildICmp(LLVMIntPredicate.LLVMIntSLT, left, right, "icmp");
                return _builder.BuildICmp(LLVMIntPredicate.LLVMIntULT, left, right, "icmp");
            case ComparisonOperator.Greater:
                if (isFloat)
                    return _builder.BuildFCmp(LLVMRealPredicate.LLVMRealOGT, left, right, "fcmp");
                if (isSigned)
                    return _builder.BuildICmp(LLVMIntPredicate.LLVMIntSGT, left, right, "icmp");
                return _builder.BuildICmp(LLVMIntPredicate.LLVMIntUGT, left, right, "icmp");
            case ComparisonOperator.LessOrEqual:
                if (isFloat)
                    return _builder.BuildFCmp(LLVMRealPredicate.LLVMRealOLE, left, right, "fcmp");
                if (isSigned)
                    return _builder.BuildICmp(LLVMIntPredicate.LLVMIntSLE, left, right, "icmp");
                return _builder.BuildICmp(LLVMIntPredicate.LLVMIntULE, left, right, "icmp");
            case ComparisonOperator.GreaterOrEqual:
                if (isFloat)
                    return _builder.BuildFCmp(LLVMRealPredicate.LLVMRealOGE, left, right, "fcmp");
                if (isSigned)
                    return _builder.BuildICmp(LLVMIntPredicate.LLVMIntSGE, left, right, "icmp");
                return _builder.BuildICmp(LLVMIntPredicate.LLVMIntUGE, left, right, "icmp");
            default:
                throw new NotSupportedException($"Unsupported binary operator: {comparison.Operator}");
        }
    }

    private LLVMValueRef GenerateUnaryExpression(UnaryExpression expression)
    {
        switch (expression.Operator)
        {
            case UnaryOperator.Negate:
                if (Objects.TypeSystem.TypeSystem.IsFloatingType(GetExpressionType(expression.Operand)))
                    return _builder.BuildFNeg(GenerateExpression(expression.Operand), "fneg");
                return _builder.BuildNeg(GenerateExpression(expression.Operand), "neg");
            case UnaryOperator.Not or UnaryOperator.BitwiseNot:
                return _builder.BuildNot(GenerateExpression(expression.Operand), "not");
            case UnaryOperator.Increment:
                return GenerateIncrement(expression.Operand);
            case UnaryOperator.Decrement:
                return GenerateDecrement(expression.Operand);
            case UnaryOperator.AddressOf:
                return GenerateAddress(expression.Operand);
            case UnaryOperator.Dereference:
                return _builder.BuildLoad2(GetLLVMType(((PointerType)GetExpressionType(expression.Operand)).BaseType), GenerateExpression(expression.Operand), "deref");
            default:
                throw new NotSupportedException($"Unsupported unary operator: {expression.Operator}");
        }
    }

    private LLVMValueRef GenerateIncrement(ExpressionBase operand)
    {        
        LLVMValueRef address = GenerateAddress(operand);
        TypeBase operandType = GetExpressionType(operand);
        
        bool isFloat = Objects.TypeSystem.TypeSystem.IsFloatingType(operandType);

        LLVMValueRef value = _builder.BuildLoad2(GetLLVMType(operandType), address, "load");

        LLVMValueRef one = isFloat ? LLVMValueRef.CreateConstReal(GetLLVMType(operandType), 1.0) : LLVMValueRef.CreateConstInt(GetLLVMType(operandType), 1);

        LLVMValueRef result = isFloat ? _builder.BuildFAdd(value, one, "inc") : _builder.BuildAdd(value, one, "inc");

        BuildStore(result, address, IsVolatile(operand));
        return result;
    }
    
    private LLVMValueRef GenerateDecrement(ExpressionBase operand)
    {
        LLVMValueRef address = GenerateAddress(operand);
        TypeBase operandType = GetExpressionType(operand);
        
        bool isFloat = Objects.TypeSystem.TypeSystem.IsFloatingType(operandType);

        LLVMValueRef value = _builder.BuildLoad2(GetLLVMType(operandType), address, "load");

        LLVMValueRef one = isFloat ? LLVMValueRef.CreateConstReal(GetLLVMType(operandType), 1.0) : LLVMValueRef.CreateConstInt(GetLLVMType(operandType), 1);

        LLVMValueRef result = isFloat ? _builder.BuildFSub(value, one, "inc") : _builder.BuildSub(value, one, "inc");

        BuildStore(result, address, IsVolatile(operand));
        return result;
    }

    private LLVMValueRef GenerateAssignmentExpression(AssignmentExpression expression)
    {
        LLVMValueRef address = GenerateAddress(expression.Object);

        TypeBase targetType = GetExpressionType(expression.Object);

        LLVMValueRef right = GenerateExpression(expression.Value, targetType);

        if (expression.Operator == AssignmentOperator.Assign)
        {
            right = ConvertValue(right, GetExpressionType(expression.Value), targetType);
            BuildStore(right, address, IsVolatile(expression.Object));
            return right;
        }

        if (expression.Operator == AssignmentOperator.Swap)
        {
            LLVMValueRef leftAddress = GenerateAddress(expression.Object);
            LLVMValueRef rightAddress = GenerateAddress(expression.Value);

            TypeBase leftType = GetExpressionType(expression.Object);
            TypeBase rightType = GetExpressionType(expression.Value);

            LLVMTypeRef leftLLVMType = GetLLVMType(leftType);
            LLVMTypeRef rightLLVMType = GetLLVMType(rightType);
            
            bool isVolatileLeft = IsVolatile(expression.Object);
            bool isVolatileRight = IsVolatile(expression.Value);

            LLVMValueRef leftValue = BuildLoad(leftLLVMType, leftAddress, isVolatileLeft, "swap.left");
            LLVMValueRef rightValue = BuildLoad(rightLLVMType, rightAddress, isVolatileRight, "swap.right");

            LLVMValueRef newLeftValue = ConvertValue(rightValue, rightType, leftType);
            LLVMValueRef newRightValue = ConvertValue(leftValue, leftType, rightType);

            BuildStore(newLeftValue, leftAddress, isVolatileLeft);
            BuildStore(newRightValue, rightAddress, isVolatileRight);

            return newLeftValue;
        }

        LLVMValueRef left = _builder.BuildLoad2(GetLLVMType(targetType), address, "load");

        LLVMValueRef result = GenerateCompoundOperation(expression.Operator, left, right, targetType);

        result = ConvertValue(result, GetExpressionType(expression.Object), targetType);

        _builder.BuildStore(result, address);

        return result;
    }

    private LLVMValueRef GenerateCompoundOperation(AssignmentOperator assignmentOperator, LLVMValueRef left, LLVMValueRef right, TypeBase targetType)
    {
        bool isFloat = Objects.TypeSystem.TypeSystem.IsFloatingType(targetType);
        bool isSigned = Objects.TypeSystem.TypeSystem.IsSignedIntegerType(targetType);

        return assignmentOperator switch
        {
            AssignmentOperator.AddAssign => isFloat
                ? _builder.BuildFAdd(left, right, "fadd")
                : _builder.BuildAdd(left, right, "add"),
            AssignmentOperator.SubtractAssign => isFloat
                ? _builder.BuildFSub(left, right, "fsub")
                : _builder.BuildSub(left, right, "sub"),
            AssignmentOperator.MultiplyAssign => isFloat
                ? _builder.BuildFMul(left, right, "fmul")
                : _builder.BuildMul(left, right, "mul"),
            AssignmentOperator.DivideAssign => isFloat
                ? _builder.BuildFDiv(left, right, "fdiv")
                : isSigned
                    ? _builder.BuildSDiv(left, right, "sdiv")
                    : _builder.BuildUDiv(left, right, "udiv"),
            AssignmentOperator.ModuloAssign => isFloat
                ? _builder.BuildFRem(left, right, "frem")
                : isSigned
                    ? _builder.BuildSRem(left, right, "srem")
                    : _builder.BuildURem(left, right, "urem"),
            AssignmentOperator.AndAssign =>
                _builder.BuildAnd(left, right, "and"),
            AssignmentOperator.OrAssign =>
                _builder.BuildOr(left, right, "or"),
            AssignmentOperator.XorAssign =>
                _builder.BuildXor(left, right, "xor"),
            AssignmentOperator.ShiftLeftAssign =>
                _builder.BuildShl(left, right, "shl"),
            AssignmentOperator.ShiftRightAssign => isSigned
                ? _builder.BuildAShr(left, right, "ashr")
                : _builder.BuildLShr(left, right, "lshr"),
            _ => throw new NotSupportedException($"Unsupported compound assignment operator: {assignmentOperator}")
        };
    }

    private LLVMValueRef GenerateIndexExpression(IndexExpression indexExpression)
    {
        LLVMValueRef elementAddress = GenerateIndexAddress(indexExpression);

        return _builder.BuildLoad2(GetLLVMType(indexExpression.ResolvedType), elementAddress, "element.value");
    }
    
    private LLVMValueRef GenerateInterpolatedStringExpression(InterpolatedStringExpression interpolatedStringExpression)
    {
        LLVMValueRef result = default;
        bool hasValue = false;

        foreach (InterpolatedStringSegment segment in interpolatedStringExpression.Segments)
        {
            LLVMValueRef value = segment switch
            {
                StringSegment stringSegment => _builder.BuildGlobalStringPtr(stringSegment.Value, "StringSegment"),
                ExpressionSegment expressionSegment => GenerateStringConversion(GenerateExpression(expressionSegment.Expression), GetExpressionType(expressionSegment.Expression)),
                _ => throw new NotSupportedException($"Unsupported interpolated string segment: {segment.GetType().Name}")
            };

            if (!hasValue)
            {
                result = value;
                hasValue = true;
                continue;
            }

            //result = CallStringConcat(result, value);
        }

        return hasValue ? result : _builder.BuildGlobalStringPtr(string.Empty, "EmptyString");
    }
    
    private LLVMValueRef GenerateStringConversion(LLVMValueRef value, TypeBase type)
    {
        if (type is PrimitiveType primitive)
        {
            return primitive.TypeKind switch
            {/*
                PrimitiveTypeKind.String => value,
                PrimitiveTypeKind.Int8 or
                    PrimitiveTypeKind.UInt8 or
                    PrimitiveTypeKind.Int16 or
                    PrimitiveTypeKind.UInt16 or
                    PrimitiveTypeKind.Int32 or
                    PrimitiveTypeKind.UInt32 or
                    PrimitiveTypeKind.Int64 or
                    PrimitiveTypeKind.UInt64 =>
                    CallStringConversion("String_FromInt", value),
                PrimitiveTypeKind.Float16 or
                    PrimitiveTypeKind.Float32 or
                    PrimitiveTypeKind.Float64 or
                    PrimitiveTypeKind.Float128 =>
                    CallStringConversion("String_FromFloat", value),
                PrimitiveTypeKind.Boolean =>
                    CallStringConversion("String_FromBool", value),
                PrimitiveTypeKind.Character =>
                    CallStringConversion("String_FromChar", value),*/
                _ => throw new NotSupportedException($"Cannot convert {primitive.TypeKind} to string.")
            };
        }

        throw new NotSupportedException($"Cannot convert {type.GetType().Name} to string.");
    }

    private LLVMValueRef GenerateCastExpression(CastExpression castExpression)
    {
        TypeBase sourceType = castExpression.Value.ResolvedType ?? throw new InvalidOperationException("Missing source type.");

        TypeBase targetType = castExpression.Type ?? throw new InvalidOperationException("Missing target type.");

        LLVMValueRef value = GenerateExpression(castExpression.Value);
        LLVMTypeRef llvmTargetType = GetLLVMType(targetType);

        bool sourceInt = Objects.TypeSystem.TypeSystem.IsIntegerType(sourceType) || Objects.TypeSystem.TypeSystem.IsCharacterType(sourceType);
        bool targetInt = Objects.TypeSystem.TypeSystem.IsIntegerType(targetType) || Objects.TypeSystem.TypeSystem.IsCharacterType(targetType);
        
        bool sourceUInt = Objects.TypeSystem.TypeSystem.IsUnsignedIntegerType(sourceType);
        bool targetUInt = Objects.TypeSystem.TypeSystem.IsUnsignedIntegerType(targetType);

        bool sourceFloat = Objects.TypeSystem.TypeSystem.IsFloatingType(sourceType);
        bool targetFloat = Objects.TypeSystem.TypeSystem.IsFloatingType(targetType);

        bool sourceBool = Objects.TypeSystem.TypeSystem.IsBooleanType(sourceType);
        bool targetBool = Objects.TypeSystem.TypeSystem.IsBooleanType(targetType);

        bool sourcePointer = Objects.TypeSystem.TypeSystem.IsPointerType(sourceType);
        bool targetPointer = Objects.TypeSystem.TypeSystem.IsPointerType(targetType);

        if (sourceInt && targetInt)
            return _builder.BuildIntCast(value, llvmTargetType, "intcast");

        if (sourceFloat && targetFloat)
            return _builder.BuildFPCast(value, llvmTargetType, "fpcast");

        if (sourceInt && targetFloat)
        {
            return sourceUInt
                ? _builder.BuildUIToFP(value, llvmTargetType, "uitofp")
                : _builder.BuildSIToFP(value, llvmTargetType, "sitofp");
        }

        if (sourceFloat && targetInt)
        {
            return targetUInt
                ? _builder.BuildFPToUI(value, llvmTargetType, "fptoui")
                : _builder.BuildFPToSI(value, llvmTargetType, "fptosi");
        }

        if (sourceInt && targetBool)
            return _builder.BuildIsNotNull(value, "inttobool");

        if (sourceFloat && targetBool)
        {
            LLVMValueRef zero = LLVMValueRef.CreateConstReal(GetLLVMType(sourceType), 0.0);
            return _builder.BuildFCmp(LLVMRealPredicate.LLVMRealONE, value, zero, "fptobool");
        }

        if (sourceBool && targetInt)
            return _builder.BuildIntCast(value, llvmTargetType, "booltoint");

        if (sourceBool && targetFloat)
            return _builder.BuildUIToFP(value, llvmTargetType, "booltofloat");

        if (sourcePointer && targetPointer)
            return _builder.BuildBitCast(value, llvmTargetType, "ptrcast");

        if (sourcePointer && targetInt)
            return _builder.BuildPtrToInt(value, llvmTargetType, "ptrtoint");

        if (sourceInt && targetPointer)
            return _builder.BuildIntToPtr(value, llvmTargetType, "inttoptr");

        if (sourcePointer && targetBool)
            return _builder.BuildIsNotNull(value, "ptrtobool");

        throw new InvalidOperationException($"Unsupported cast from {Objects.TypeSystem.TypeSystem.GetTypeName(sourceType)} to {Objects.TypeSystem.TypeSystem.GetTypeName(targetType)}.");
    }

    private LLVMValueRef GenerateArrayLiteralExpression(ArrayLiteralExpression arrayLiteral)
    {
        TypeBase expressionType = GetExpressionType(arrayLiteral);

        if (expressionType is not ArrayType arrayType)
            throw new InvalidOperationException("Array literal does not have an array type.");
        
        if (arrayType.ArraySize is not LiteralExpression)
            return GenerateRuntimeArrayLiteral(arrayLiteral, arrayType);

        LLVMTypeRef llvmArrayType = GetLLVMType(arrayType);

        LLVMValueRef result = LLVMValueRef.CreateConstNull(llvmArrayType);

        for (uint i = 0; i < arrayLiteral.Elements.Count; i++)
        {
            LLVMValueRef elementValue = GenerateExpression(arrayLiteral.Elements[(int)i], arrayType.BaseType);

            result = _builder.BuildInsertValue(result, elementValue, i, "array.element");
        }

        return result;
    }
    
    private LLVMValueRef GenerateRuntimeArrayLiteral(ArrayLiteralExpression arrayLiteral, ArrayType arrayType)
    {
        LLVMTypeRef elementType = GetLLVMType(arrayType.BaseType);

        LLVMValueRef size = GenerateExpression(arrayType.ArraySize);

        LLVMValueRef arrayPointer = _builder.BuildArrayAlloca(elementType, size, "runtime.array");

        for (uint i = 0; i < arrayLiteral.Elements.Count; i++)
        {
            LLVMValueRef index = LLVMValueRef.CreateConstInt(_context.Int64Type, i);

            LLVMValueRef address = _builder.BuildGEP2(elementType, arrayPointer, new[] { index }, "element.address");

            LLVMValueRef value = GenerateExpression(arrayLiteral.Elements[(int)i], arrayType.BaseType);

            BuildStore(value, address, false);
        }

        return arrayPointer;
    }

    private LLVMValueRef GenerateStructLiteralExpression(StructLiteralExpression structLiteral)
    {
        TypeBase expressionType = GetExpressionType(structLiteral);

        if (expressionType is not StructType structType)
            throw new InvalidOperationException("Struct literal does not have a struct type.");
        
        LLVMTypeRef llvmStructType = GetLLVMType(structType);

        LLVMValueRef result = LLVMValueRef.CreateConstNull(llvmStructType);

        foreach (ExpressionBase element in structLiteral.Elements)
        {
            if (element is not AssignmentExpression assignment)
                throw new InvalidOperationException("Invalid struct initializer.");
            
            if (!_fields.TryGetValue(structType.Symbol, out List<SymbolBase>? fields))
                throw new InvalidOperationException("Fields not found.");
            
            FieldSymbol fieldSymbol = GetSymbol<FieldSymbol>(((IdentifierExpression)assignment.Object).Name, structType.Symbol.Scope);
            uint fieldIndex = (uint)fields.IndexOf(fieldSymbol);

            LLVMValueRef fieldValue = GenerateExpression(assignment.Value, fieldSymbol.Type);

            result = _builder.BuildInsertValue(result, fieldValue, fieldIndex, "struct.field");
        }

        return result;
    }

    private LLVMValueRef GenerateLiteralExpression(LiteralExpression literal, TypeBase targetType)
    {
        LLVMTypeRef type;
        if (targetType == null)
        {
            Objects.TypeSystem.TypeSystem typeSystem = new(_backendContext.CompilerOptions);
            type = literal.Kind switch
            {
                LiteralKind.Integer => GetLLVMPrimitiveType((PrimitiveType)typeSystem.ResolveSizedType(new PrimitiveType(PrimitiveTypeKind.Int))),
                LiteralKind.Float => GetLLVMPrimitiveType((PrimitiveType)typeSystem.ResolveSizedType(new PrimitiveType(PrimitiveTypeKind.Float))),
                LiteralKind.Boolean => GetLLVMPrimitiveType(new PrimitiveType(PrimitiveTypeKind.Boolean)),
                LiteralKind.Character => GetLLVMPrimitiveType(new PrimitiveType(PrimitiveTypeKind.Character)),
                LiteralKind.String => GetLLVMPrimitiveType(new PrimitiveType(PrimitiveTypeKind.String)),
                _ => null
            };
        }
        else
        {
            type = targetType switch
            {
                PrimitiveType primitiveType => GetLLVMPrimitiveType(primitiveType),
                PointerType pointerType => GetLLVMPointerType(pointerType),
                _ => throw new NotSupportedException($"Unsupported literal target type: {Objects.TypeSystem.TypeSystem.GetTypeName(targetType)}")
            };
        }
        
        return literal.Kind switch
        {
            LiteralKind.Integer => Objects.TypeSystem.TypeSystem.IsFloatingType(targetType)
                ? LLVMValueRef.CreateConstReal(type, Convert.ToDouble(literal.Value))
                : LLVMValueRef.CreateConstInt(type, unchecked((ulong)Convert.ToInt64(literal.Value)), true),
            LiteralKind.Float => LLVMValueRef.CreateConstReal(type, Convert.ToDouble(literal.Value, CultureInfo.InvariantCulture)),
            LiteralKind.Boolean => LLVMValueRef.CreateConstInt(_context.Int1Type, Convert.ToBoolean(literal.Value) ? 1UL : 0UL, false),
            LiteralKind.Character => LLVMValueRef.CreateConstInt(_context.Int8Type, Convert.ToChar(literal.Value), false),
            LiteralKind.String => _builder.BuildGlobalStringPtr(Convert.ToString(literal.Value) ?? string.Empty, "StringLiteral"),
            LiteralKind.Null => targetType is PointerType ? LLVMValueRef.CreateConstNull(GetLLVMType(targetType)) : throw new InvalidOperationException("Null literals require a contextual pointer type."),
            _ => throw new NotSupportedException($"Unsupported literal kind: {literal.Kind}")
        };
    }

    /*private LLVMValueRef GenerateTypeExpression(TypeExpression expression)
    {
        TypeBase targetType = expression.Type ?? throw new InvalidOperationException("Missing resolved type.");
        return GetLLVMType(targetType);
    }*/

    #endregion
    
    #region Global Declarations

    private void GenerateGlobals(LLVMModuleContext moduleContext)
    {
        _currentModuleContext = moduleContext;

        //foreach (VariableDeclaration variable in moduleContext.Node.Declarations.OfType<VariableDeclaration>())
            //GenerateGlobalDeclaration(variable);

        //foreach (VariableDeclaration variable in moduleContext.Node.Declarations.OfType<VariableDeclaration>())
            //GenerateGlobalInitializer(variable);
    }

    #endregion
    
    #region Address Generation
    
    private LLVMValueRef GenerateAddress(ExpressionBase expression)
    {
        switch (expression)
        {
            case IdentifierExpression identifier:
                return GenerateIdentifierAddress(identifier);
            case UnaryExpression { Operator: UnaryOperator.Dereference } unary:
                return GenerateExpression(unary.Operand);
            case MemberExpression memberAccess:
                return GenerateMemberAccessAddress(memberAccess);
            case IndexExpression indexExpression:
                return GenerateIndexAddress(indexExpression);
            default:
                throw new NotSupportedException($"Cannot generate address for {expression.GetType().Name}.");
        }
    }
    
    private LLVMValueRef GenerateIdentifierAddress(IdentifierExpression identifier)
    {
        if (identifier.ResolvedSymbol == null)
            throw new InvalidOperationException($"Identifier '{identifier.Name}' was not resolved during semantic analysis.");

        SymbolBase symbol = identifier.ResolvedSymbol.Symbols.FirstOrDefault();
        if (!_variables.TryGetValue(symbol, out LLVMValueRef storage))
            throw new InvalidOperationException($"Variable '{symbol.Name}' has no storage.");

        return storage;
    }
    
    private LLVMValueRef GenerateMemberAccessAddress(MemberExpression memberAccess)
    {
        LLVMValueRef parentAddress = GenerateAddress(memberAccess.Object);

        SymbolBase symbol = memberAccess.ResolvedSymbol?.Symbols.FirstOrDefault() ?? throw new InvalidOperationException("Member is not a variable.");
                
        if (symbol is not VariableSymbol && symbol is not FieldSymbol)
            throw new InvalidOperationException($"Member '{symbol.Name}' is not an instance field.");

        TypeBase objectType = memberAccess.ObjectType ?? throw new InvalidOperationException("Missing member object type.");

        SymbolBase objectSymbol = objectType switch
        {
            EntityType entityType => entityType.Symbol,
            StructType structType => structType.Symbol,
            _ => throw new InvalidOperationException($"Type '{Objects.TypeSystem.TypeSystem.GetTypeName(objectType)}' cannot contain instance fields.")
        };

        LLVMTypeRef llvmStructType = GetLLVMType(objectType);

        if (!_fields.TryGetValue(objectSymbol, out List<SymbolBase>? fields))
            throw new InvalidOperationException("Fields not found.");

        int index = fields.IndexOf(symbol);

        if (index < 0)
            throw new InvalidOperationException($"Field '{symbol.Name}' not found.");

        return _builder.BuildStructGEP2(llvmStructType, parentAddress, (uint)index, symbol.Name);
    }
    
    private LLVMValueRef GenerateIndexAddress(IndexExpression indexExpression)
    {
        LLVMValueRef arrayAddress = GenerateAddress(indexExpression.Object);
        LLVMValueRef index = GenerateExpression(indexExpression.Index);

        TypeBase arrayType = GetExpressionType(indexExpression.Object);

        switch (arrayType)
        {
            case ArrayType array:
            {
                if (array.ArraySize is not LiteralExpression)
                {
                    LLVMValueRef arrayPointer = GenerateExpression(indexExpression.Object);
                    LLVMTypeRef arrayElementType = GetLLVMType(array.BaseType);
                    return _builder.BuildGEP2(arrayElementType, arrayPointer, new[] { index }, "element.address");
                }

                LLVMTypeRef llvmArrayType = GetLLVMType(arrayType);
                return _builder.BuildGEP2(llvmArrayType, arrayAddress, new[] { LLVMValueRef.CreateConstInt(_context.Int32Type, 0), index }, "element.address");
            }
            case PointerType pointerType:
                LLVMValueRef pointer = GenerateExpression(indexExpression.Object);
                LLVMTypeRef pointerElementType = GetLLVMType(pointerType.BaseType);
                return _builder.BuildGEP2(pointerElementType, pointer, new[] { index }, "element.address");
            default:
                throw new NotSupportedException($"Cannot index type '{Objects.TypeSystem.TypeSystem.GetTypeName(arrayType)}'.");
        }
    }
    
    #endregion

    #region Runtime Declarations

    /*private unsafe LLVMValueRef DeclareRuntimeFunction(string name, LLVMTypeRef returnType, params LLVMTypeRef[] parameterTypes)
    {
        LLVMValueRef existing = _currentModuleContext.Module.GetNamedFunction(name);

        if (!existing.IsNull)
            return existing;

        LLVMOpaqueType*[] parameters = parameterTypes
            .Select(type => type.Handle)
            .ToArray();

        LLVMOpaqueType* functionType = LLVMSharp.Interop.LLVM.FunctionType(
            returnType.Handle,
            parameters,
            (uint)parameters.Length,
            0
        );
        return _currentModuleContext.Module.AddFunction(name, functionType);
    }

    private void DeclareStringRuntime()
    {
        LLVMTypeRef stringType = GetLLVMPrimitiveType(new PrimitiveType(PrimitiveTypeKind.String));

        DeclareRuntimeFunction("String_Concat", stringType, stringType, stringType);
        DeclareRuntimeFunction("String_FromInt64", stringType, _context.Int64Type);
        DeclareRuntimeFunction("String_FromFloat64", stringType, _context.DoubleType);
        DeclareRuntimeFunction("String_FromBool", stringType, _context.Int1Type);
        DeclareRuntimeFunction("String_FromChar", stringType, _context.Int8Type);
    }*/

    #endregion
    
    #region Helpers
    
    private unsafe LLVMValueRef BuildLoad(LLVMTypeRef type, LLVMValueRef pointer, bool isVolatile, string name = "load")
    {
        LLVMValueRef instruction = _builder.BuildLoad2(type, pointer, name);

        if (isVolatile)
            LLVMSharp.Interop.LLVM.SetVolatile(instruction, 1);

        return instruction;
    }
    
    private unsafe LLVMValueRef BuildStore(LLVMValueRef value, LLVMValueRef pointer, bool isVolatile)
    {
        LLVMValueRef instruction = _builder.BuildStore(value, pointer);

        if (isVolatile)
            LLVMSharp.Interop.LLVM.SetVolatile(instruction, 1);

        return instruction;
    }
    
    private unsafe LLVMValueRef CreateEntryAlloca(LLVMTypeRef type, string name)
    {
        LLVMBasicBlockRef entryBlock = LLVMSharp.Interop.LLVM.GetEntryBasicBlock(_currentFunction.Item2);
        
        LLVMValueRef firstInstruction = LLVMSharp.Interop.LLVM.GetFirstInstruction(entryBlock);

        if (firstInstruction.IsNull)
            _allocaBuilder.PositionAtEnd(entryBlock);
        else
            _allocaBuilder.PositionBefore(firstInstruction);

        return _allocaBuilder.BuildAlloca(type, name);
    }
    
    private TypeBase GetExpressionType(ExpressionBase expression) => expression.ResolvedType ?? throw new InvalidOperationException($"Expression type has not been resolved at {expression.Span}.");
    
    private LLVMValueRef ConvertValue(LLVMValueRef value, TypeBase valueType, TypeBase targetType)
    {
        if (valueType.Equals(targetType))
            return value;
        
        if (valueType is NullType && targetType is PointerType)
            return LLVMValueRef.CreateConstNull(GetLLVMType(targetType));

        LLVMTypeRef sourceLLVMType = GetLLVMType(valueType);
        LLVMTypeRef targetLLVMType = GetLLVMType(targetType);

        if (valueType is PrimitiveType source && targetType is PrimitiveType target)
        {
            if (source.TypeKind == target.TypeKind)
                return value;
            
            bool sourceFloat = Objects.TypeSystem.TypeSystem.IsFloatingType(valueType);
            bool targetFloat = Objects.TypeSystem.TypeSystem.IsFloatingType(targetType);
            
            uint sourceWidth = value.TypeOf.IntWidth;
            uint targetWidth = targetLLVMType.IntWidth;
            
            if (sourceFloat && targetFloat)
                return sourceWidth > targetWidth ? _builder.BuildFPTrunc(value, targetLLVMType, "fptrunc") : _builder.BuildFPExt(value, targetLLVMType, "fpext");

            if (!sourceFloat && !targetFloat)
            {
                if (sourceWidth > targetWidth)
                    return _builder.BuildTrunc(value, targetLLVMType, "trunc");

                if (sourceWidth < targetWidth)
                    return Objects.TypeSystem.TypeSystem.IsSignedIntegerType(valueType) ? _builder.BuildSExt(value, targetLLVMType, "sext") : _builder.BuildZExt(value, targetLLVMType, "zext");

                return value;
            }

            if (!sourceFloat && targetFloat)
                return Objects.TypeSystem.TypeSystem.IsSignedIntegerType(valueType) ? _builder.BuildSIToFP(value, targetLLVMType, "sitofp") : _builder.BuildUIToFP(value, targetLLVMType, "uitofp");

            if (sourceFloat && !targetFloat)
                return Objects.TypeSystem.TypeSystem.IsSignedIntegerType(targetType) ? _builder.BuildFPToSI(value, targetLLVMType, "fptosi") : _builder.BuildFPToUI(value, targetLLVMType, "fptoui");
        }
        
        if (valueType is ArrayType sourceArray && targetType is PointerType targetPointer)
        {
            TypeBase elementType = sourceArray.BaseType;

            if(!Objects.TypeSystem.TypeSystem.AreTypesCompatible(targetPointer, elementType))
                throw new NotSupportedException($"Cannot convert '{Objects.TypeSystem.TypeSystem.GetTypeName(valueType)}' to '{Objects.TypeSystem.TypeSystem.GetTypeName(targetType)}'.");

            return value;
        }
        
        if (valueType is PointerType && targetType is PointerType)
            return value;
        
        if (Objects.TypeSystem.TypeSystem.IsStringType(valueType) && targetType is PointerType targetPointer1 && Objects.TypeSystem.TypeSystem.IsCharacterType(targetPointer1.BaseType))
            return value;
        
        if (valueType is PointerType sourcePointer && Objects.TypeSystem.TypeSystem.IsCharacterType(sourcePointer.BaseType) && Objects.TypeSystem.TypeSystem.IsStringType(targetType))
            return value;

        throw new NotSupportedException($"Cannot convert '{valueType}' to '{targetType}'.");
    }

    private string GetMangledName(IScopedSymbol symbol)
    {
        if (symbol is FunctionSymbol functionSymbol && (functionSymbol.Modifiers.Contains(ModifierKind.Extern) || functionSymbol.Modifiers.Contains(ModifierKind.Export)))
            return functionSymbol.Name;
        
        List<string> parts = [];
        
        parts.Add(((SymbolBase)symbol).Name);
        
        Scope parent = symbol.Scope.Parent;
        while (parent != null)
        {
            if (parent.Name != null)
                parts.Add(parent.Name);
            
            parent = parent.Parent;
        }

        parts.Reverse();

        if (symbol is FunctionSymbol functionSymbol1)
            foreach (ParameterSymbol part in functionSymbol1.Parameters)
                parts.Add(Objects.TypeSystem.TypeSystem.GetMangledTypeName(part.Type));
        
        return string.Join("_", parts);
    }
    
    private T GetSymbol<T>(string name, Scope scope)
    {
        SymbolGroup group = scope.LookupLocal(name);
        
        T? symbol = group.Symbols.OfType<T>().FirstOrDefault();
        
        return symbol;
    }

    private bool IsVolatile(ExpressionBase expression)
    {
        var symbol = expression switch
        {
            IdentifierExpression identifier => identifier.ResolvedSymbol.Symbols.First(),
            MemberExpression member => member.ResolvedSymbol.Symbols.First(),
            _ => null
        };

        return symbol switch
        {
            VariableSymbol variable => variable.Modifiers.Contains(ModifierKind.Volatile),
            FieldSymbol field => field.Modifiers.Contains(ModifierKind.Volatile),
            ParameterSymbol parameter => parameter.Modifiers.Contains(ModifierKind.Volatile),
            _ => false
        };
    }
    
    private ulong GetConstantArraySize(ExpressionBase expression)
    {
        if (expression is not LiteralExpression literal)
            throw new InvalidOperationException("Array size is not a constant expression.");

        if (!ulong.TryParse(literal.Value.ToString(), out ulong size))
            throw new InvalidOperationException("Array size must be a non-negative integer.");

        return size;
    }
    
    private LLVMTypeRef GetWiderIntegerType(LLVMTypeRef type)
    {
        uint width = type.IntWidth;

        return width switch
        {
            8 => _context.Int16Type,
            16 => _context.Int32Type,
            32 => _context.Int64Type,
            64 => _context.GetIntType(128),
            _ => type
        };
    }
    
    private (LLVMValueRef Left, LLVMValueRef Right) NormalizeIntegerOperands(LLVMValueRef left, LLVMValueRef right, bool isSigned)
    {
        LLVMTypeRef leftType = left.TypeOf;
        LLVMTypeRef rightType = right.TypeOf;

        if (leftType.IntWidth == rightType.IntWidth)
            return (left, right);

        if (leftType.IntWidth < rightType.IntWidth)
            left = ExtendInteger(left, rightType, isSigned);
        else
            right = ExtendInteger(right, leftType, isSigned);

        return (left, right);
    }

    private LLVMValueRef ExtendInteger(LLVMValueRef value, LLVMTypeRef targetType, bool isSigned)
    {
        if (value.TypeOf == targetType)
            return value;

        return isSigned ? _builder.BuildSExt(value, targetType, "sext") : _builder.BuildZExt(value, targetType, "zext");
    }

    private LLVMTypeRef GetLLVMType(TypeBase type)
    {
        return type switch
        {
            PrimitiveType primitive => GetLLVMPrimitiveType(primitive),
            PointerType pointer => GetLLVMPointerType(pointer),
            ArrayType array => GetLLVMArrayType(array),

            EntityType entityType => GetLLVMEntityType(entityType),
            StructType structType => GetLLVMStructType(structType),
            EnumType enumType => GetLLVMEnumType(enumType),
            BitsetType bitsetType => GetLLVMBitsetType(bitsetType),
            
            _ => throw new NotSupportedException($"Unsupported type: {Objects.TypeSystem.TypeSystem.GetTypeName(type)}")
        };
    }

    private LLVMTypeRef GetLLVMPrimitiveType(PrimitiveType primitive)
    {
        return primitive.TypeKind switch
        {
            PrimitiveTypeKind.Int8 or PrimitiveTypeKind.UInt8 => _context.Int8Type,
            PrimitiveTypeKind.Int16 or PrimitiveTypeKind.UInt16 => _context.Int16Type,
            PrimitiveTypeKind.Int32 or PrimitiveTypeKind.UInt32 => _context.Int32Type,
            PrimitiveTypeKind.Int64 or PrimitiveTypeKind.UInt64 => _context.Int64Type,
            PrimitiveTypeKind.Int128 or PrimitiveTypeKind.UInt128 => _context.GetIntType(128),

            PrimitiveTypeKind.Float16 => _context.HalfType,
            PrimitiveTypeKind.Float32 => _context.FloatType,
            PrimitiveTypeKind.Float64 => _context.DoubleType,
            PrimitiveTypeKind.Float128 => _context.FP128Type,

            PrimitiveTypeKind.Character => _context.Int8Type,
            PrimitiveTypeKind.String => LLVMTypeRef.CreatePointer(_context.Int8Type, 0),

            PrimitiveTypeKind.Boolean => _context.Int1Type,
            PrimitiveTypeKind.Void => _context.VoidType,

        };
    }

    private LLVMTypeRef GetLLVMPointerType(PointerType pointer) => LLVMTypeRef.CreatePointer(GetLLVMType(pointer.BaseType), 0);

    private LLVMTypeRef GetLLVMArrayType(ArrayType array)
    {
        if (array.ArraySize is not LiteralExpression)
            return GetLLVMArrayPointerType(array);

        LLVMTypeRef elementType = GetLLVMType(array.BaseType);
        ulong size = GetConstantArraySize(array.ArraySize);

        return LLVMTypeRef.CreateArray2(elementType, size);
    }
    
    private LLVMTypeRef GetLLVMArrayPointerType(ArrayType array) => LLVMTypeRef.CreatePointer(GetLLVMType(array.BaseType), 0);
    
    private LLVMTypeRef GetLLVMEntityType(EntityType entityType)
    {
        if (!_types.TryGetValue(entityType.Symbol, out LLVMTypeRef type))
            throw new InvalidOperationException($"LLVM type for entity '{entityType.Symbol.Name}' has not been generated.");

        return type;
    }
    
    private LLVMTypeRef GetLLVMStructType(StructType structType)
    {
        if (!_types.TryGetValue(structType.Symbol, out LLVMTypeRef type))
            throw new InvalidOperationException($"LLVM type for struct '{structType.Symbol.Name}' has not been generated.");

        return type;
    }
    
    private LLVMTypeRef GetLLVMEnumType(EnumType enumType)
    {
        if (!_types.TryGetValue(enumType.Symbol, out LLVMTypeRef type))
            throw new InvalidOperationException($"LLVM type for enum '{enumType.Symbol.Name}' has not been generated.");

        return type;
    }

    private LLVMTypeRef GetLLVMBitsetType(BitsetType bitsetType)
    {
        if (!_types.TryGetValue(bitsetType.Symbol, out LLVMTypeRef type))
            throw new InvalidOperationException($"LLVM type for bitset '{bitsetType.Symbol.Name}' has not been generated.");

        return type;
    }

    #endregion
}