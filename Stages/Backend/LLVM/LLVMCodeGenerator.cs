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
    private TypeSystem _typeSystem;
    
    private LLVMModuleContext _currentModuleContext;
    private Dictionary<SymbolBase, LLVMTypeRef> _types { get; } = [];
    private readonly Dictionary<SymbolBase, List<SymbolBase>> _fields = [];
    
    private readonly Dictionary<BitsetMemberSymbol, uint> _bitsetMemberIndices = [];
    private readonly Dictionary<EnumMemberSymbol, int> _enumMemberValues = [];
    private Dictionary<string, (LLVMTypeRef, LLVMValueRef)> _functions { get; } = [];
    private Dictionary<SymbolBase, LLVMValueRef> _variables = [];
    
    private readonly Stack<LLVMBasicBlockRef> _breakTargets = [];
    private readonly Stack<LLVMBasicBlockRef> _continueTargets = [];
    
    private (FunctionDeclaration, LLVMValueRef) _currentFunction;
    
    private LLVMBuilderRef _builder;
    private LLVMBuilderRef _allocaBuilder;
    
    public void Generate(List<LLVMModuleContext> modules)
    {
        _typeSystem = new TypeSystem(_backendContext.CompilerOptions);
        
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

        int nextValue = 0;

        foreach (EnumMember declaration in enumDecl.Members)
        {
            EnumMemberSymbol memberSymbol = GetSymbol<EnumMemberSymbol>(declaration.Name, enumSymbol.Scope);

            int value = memberSymbol.Value ?? nextValue;

            _enumMemberValues[memberSymbol] = value;

            nextValue = checked(value + 1);
        }
        
        _types.Add(enumSymbol, GetLLVMType(_typeSystem.ResolveSizedType(new PrimitiveType(PrimitiveTypeKind.Int))));
    }
    
    private void GenerateBitsetDecl(BitsetDeclaration bitsetDecl, Scope scope)
    {
        BitsetSymbol bitsetSymbol = GetSymbol<BitsetSymbol>(bitsetDecl.Name, scope);

        if (_types.ContainsKey(bitsetSymbol))
            return;

        int memberCount = bitsetSymbol.MemberCount;

        if (memberCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(memberCount));

        if (bitsetDecl.Members.Count != memberCount)
            throw new InvalidOperationException($"Bitset '{bitsetDecl.Name}' has an inconsistent member count.");

        for (uint i = 0; i < bitsetDecl.Members.Count; i++)
        {
            BitsetMember declaration = bitsetDecl.Members[(int)i];

            BitsetMemberSymbol memberSymbol = GetSymbol<BitsetMemberSymbol>(declaration.Name, bitsetSymbol.Scope);

            _bitsetMemberIndices[memberSymbol] = i;
        }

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
            
            BuildStore(parameter, storage, IsVolatileSymbol(parameterSymbol));

            _variables.Add(parameterSymbol, storage);
        }

        FlowResult result = GenerateBlock(functionDecl.Body, functionSymbol.Scope);

        if (result.HasFlag(FlowResult.Fallthrough))
        {
            if (functionSymbol.ReturnType is PrimitiveType { TypeKind: PrimitiveTypeKind.Void })
                _builder.BuildRetVoid();
            else
                throw new InvalidOperationException($"Function '{functionSymbol.Name}' has to have a return value.");
        }
    }

    private FlowResult GenerateBlock(BlockStatement block, Scope scope)
    {
        FlowResult result = FlowResult.Fallthrough;

        foreach (AstNode statement in block.Statements)
        {
            if (!result.HasFlag(FlowResult.Fallthrough))
                break;

            FlowResult statementResult = statement switch
            {
                VariableDeclaration variableDecl => GenerateVariableDecl(variableDecl, scope),
                BreakStatement => GenerateBreakStatement(),
                ContinueStatement => GenerateContinueStatement(),
                ForStatement forStatement => GenerateForStatement(forStatement),
                IfStatement ifStatement => GenerateIfStatement(ifStatement),
                ReturnStatement returnStatement => GenerateReturnStatement(returnStatement),
                WhileStatement whileStatement => GenerateWhileStatement(whileStatement),
                ExpressionStatement expressionStatement => GenerateExpressionStatement(expressionStatement),
                _ => FlowResult.Fallthrough
            };

            result = (result & ~FlowResult.Fallthrough) | statementResult;
        }

        return result;
    }
    
    #endregion

    #region Statements
    
    private FlowResult GenerateVariableDecl(VariableDeclaration variableDecl, Scope scope)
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
                
                BuildStore(value, storage, IsVolatileSymbol(variableSymbol));
            }
        }

        _variables.Add(variableSymbol, storage);
        
        return FlowResult.Fallthrough;
    }

    private FlowResult GenerateBreakStatement()
    {
        if (_breakTargets.Count == 0)
            throw new InvalidOperationException("Break outside a loop.");

        _builder.BuildBr(_breakTargets.Peek());
        
        return FlowResult.Break;
    }

    private FlowResult GenerateContinueStatement()
    {
        if (_continueTargets.Count == 0)
            throw new InvalidOperationException("Continue outside a loop.");

        _builder.BuildBr(_continueTargets.Peek());
        
        return FlowResult.Continue;
    }

    private FlowResult GenerateForStatement(ForStatement forStatement)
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


        _breakTargets.Push(endBlock);
        _continueTargets.Push(incrementBlock);

        _builder.PositionAtEnd(bodyBlock);

        FlowResult bodyResult = GenerateBlock(forStatement.Body, forStatement.Body.Scope);

        _breakTargets.Pop();
        _continueTargets.Pop();

        if (bodyResult.HasFlag(FlowResult.Fallthrough))
            _builder.BuildBr(incrementBlock);

        _builder.PositionAtEnd(incrementBlock);

        if (forStatement.Increment != null)
            GenerateExpression(forStatement.Increment);

        if (_builder.InsertBlock.Terminator.Handle == IntPtr.Zero)
            _builder.BuildBr(conditionBlock);

        _builder.PositionAtEnd(endBlock);

        return FlowResult.Fallthrough;
    }

    private FlowResult GenerateIfStatement(IfStatement ifStatement)
    {
        LLVMBasicBlockRef thenBlock = _context.AppendBasicBlock(_currentFunction.Item2, "IfThen");

        LLVMBasicBlockRef elseBlock = _context.AppendBasicBlock(_currentFunction.Item2, "IfElse");

        LLVMValueRef condition = GenerateExpression(ifStatement.Condition);

        _builder.BuildCondBr(condition, thenBlock, elseBlock);

        _builder.PositionAtEnd(thenBlock);

        FlowResult thenResult = GenerateBlock(ifStatement.Body, ifStatement.Body.Scope);

        _builder.PositionAtEnd(elseBlock);

        FlowResult elseResult = FlowResult.Fallthrough;

        if (ifStatement.ElseStatement != null)
        {
            elseResult = ifStatement.ElseStatement switch
            {
                IfStatement elseIf => GenerateIfStatement(elseIf),
                BlockStatement block => GenerateBlock(block, block.Scope),
                _ => FlowResult.Fallthrough
            };
        }

        bool thenFallsThrough = thenResult.HasFlag(FlowResult.Fallthrough);

        bool elseFallsThrough = elseResult.HasFlag(FlowResult.Fallthrough);

        if (!thenFallsThrough && !elseFallsThrough)
            return (thenResult | elseResult) & ~FlowResult.Fallthrough;

        LLVMBasicBlockRef endBlock = _context.AppendBasicBlock(_currentFunction.Item2, "IfEnd");

        if (thenFallsThrough)
        {
            _builder.PositionAtEnd(thenBlock);
            _builder.BuildBr(endBlock);
        }

        if (elseFallsThrough)
        {
            LLVMBasicBlockRef currentBlock = _builder.InsertBlock;

            if (currentBlock.Terminator.Handle == IntPtr.Zero)
                _builder.BuildBr(endBlock);
        }

        _builder.PositionAtEnd(endBlock);

        return ((thenResult | elseResult) & ~FlowResult.Fallthrough) | FlowResult.Fallthrough;
    }

    private FlowResult GenerateReturnStatement(ReturnStatement returnStatement)
    {
        if (returnStatement.Expression == null)
        {
            _builder.BuildRetVoid();
            return  FlowResult.Return;
        }

        LLVMValueRef value = GenerateExpression(returnStatement.Expression, _currentFunction.Item1.ReturnType);
        _builder.BuildRet(value);
        
        return FlowResult.Return;

    }

    private FlowResult GenerateWhileStatement(WhileStatement whileStatement)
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

        FlowResult bodyResult = GenerateBlock(whileStatement.Body, whileStatement.Body.Scope);

        _breakTargets.Pop();
        _continueTargets.Pop();

        if (_builder.InsertBlock.Terminator.Handle == IntPtr.Zero)
            _builder.BuildBr(conditionBlock);

        _builder.PositionAtEnd(endBlock);

        return FlowResult.Fallthrough;
    }

    private FlowResult GenerateExpressionStatement(ExpressionStatement expressionStatement)
    {
        GenerateExpression(expressionStatement.Expression);
        return FlowResult.Fallthrough;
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
        
        return BuildLoad(GetLLVMType(identifierExpression.ResolvedType), storage, IsVolatileSymbol(symbol), identifierExpression.Name);
    }

    private LLVMValueRef GenerateMemberExpression(MemberExpression memberExpression)
    {
        SymbolBase symbol = memberExpression.ResolvedSymbol?.Symbols.FirstOrDefault() ?? throw new InvalidOperationException("Unresolved member expression.");

        switch (symbol)
        {
            case EnumMemberSymbol enumMember:
            {
                if (!_enumMemberValues.TryGetValue(enumMember, out int value))
                    throw new InvalidOperationException($"Enum member '{enumMember.Name}' has no generated value.");

                return LLVMValueRef.CreateConstInt(GetLLVMType(memberExpression.ResolvedType), unchecked((ulong)value), true);
            }
            case BitsetMemberSymbol bitsetMember:
                return GenerateBitsetMemberExpression(memberExpression, bitsetMember);
            default:
            {
                LLVMValueRef address = GenerateAddress(memberExpression);
                
                return BuildLoad(GetLLVMType(memberExpression.ResolvedType), address, IsVolatileSymbol(symbol), memberExpression.Member);
            }
        }
    }
    
    private LLVMValueRef GenerateBitsetMemberExpression(MemberExpression expression, BitsetMemberSymbol member)
    {
        if (!_bitsetMemberIndices.TryGetValue(member, out uint index))
            throw new InvalidOperationException($"Bitset member '{member.Name}' has no generated index.");

        LLVMValueRef storage = GenerateExpression(expression.Object);

        LLVMTypeRef storageType = storage.TypeOf;

        LLVMValueRef shifted = _builder.BuildLShr(storage, LLVMValueRef.CreateConstInt(storageType, index), "bitset.shift");

        LLVMValueRef extracted = _builder.BuildAnd(shifted, LLVMValueRef.CreateConstInt(storageType, 1), "bitset.extract");

        return _builder.BuildTrunc(extracted, _context.Int1Type, "bitset.member");
    }

    private LLVMValueRef GenerateBinaryExpression(BinaryExpression binary)
    {
        TypeBase commonType = _typeSystem.PromoteTypes(GetExpressionType(binary.Left),  GetExpressionType(binary.Right));
        
        LLVMValueRef left = GenerateExpression(binary.Left, commonType);
        LLVMValueRef right = GenerateExpression(binary.Right, commonType);
        
        bool isFloat = TypeSystem.IsFloatingType(commonType);
        bool isSigned = TypeSystem.IsSignedIntegerType(commonType);
        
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
        
        bool isFloat = TypeSystem.IsFloatingType(commonType);
        bool isSigned = TypeSystem.IsSignedIntegerType(commonType);
        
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
                if (TypeSystem.IsFloatingType(GetExpressionType(expression.Operand)))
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
                return BuildLoad(GetLLVMType(((PointerType)GetExpressionType(expression.Operand)).BaseType), GenerateExpression(expression.Operand), IsVolatile(expression.Operand), "deref");
            default:
                throw new NotSupportedException($"Unsupported unary operator: {expression.Operator}");
        }
    }

    private LLVMValueRef GenerateIncrement(ExpressionBase operand)
    {        
        LLVMValueRef address = GenerateAddress(operand);
        TypeBase operandType = GetExpressionType(operand);
        
        bool isFloat = TypeSystem.IsFloatingType(operandType);
        bool isVolatile = IsVolatile(operand);

        LLVMValueRef value = BuildLoad(GetLLVMType(operandType), address, isVolatile);

        LLVMValueRef one = isFloat ? LLVMValueRef.CreateConstReal(GetLLVMType(operandType), 1.0) : LLVMValueRef.CreateConstInt(GetLLVMType(operandType), 1);

        LLVMValueRef result = isFloat ? _builder.BuildFAdd(value, one, "inc") : _builder.BuildAdd(value, one, "inc");

        BuildStore(result, address, isVolatile);
        return result;
    }
    
    private LLVMValueRef GenerateDecrement(ExpressionBase operand)
    {
        LLVMValueRef address = GenerateAddress(operand);
        TypeBase operandType = GetExpressionType(operand);
        
        bool isFloat = TypeSystem.IsFloatingType(operandType);
        bool isVolatile = IsVolatile(operand);

        LLVMValueRef value = BuildLoad(GetLLVMType(operandType), address, isVolatile);

        LLVMValueRef one = isFloat ? LLVMValueRef.CreateConstReal(GetLLVMType(operandType), 1.0) : LLVMValueRef.CreateConstInt(GetLLVMType(operandType), 1);

        LLVMValueRef result = isFloat ? _builder.BuildFSub(value, one, "inc") : _builder.BuildSub(value, one, "inc");

        BuildStore(result, address, isVolatile);
        return result;
    }

    private LLVMValueRef GenerateAssignmentExpression(AssignmentExpression expression)
    {
        if (expression.Object is MemberExpression memberExpression && memberExpression.ResolvedSymbol?.Symbols.FirstOrDefault() is BitsetMemberSymbol bitsetMember)
            return GenerateBitsetMemberAssignment(expression, memberExpression, bitsetMember);
        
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

        LLVMValueRef left = BuildLoad(GetLLVMType(targetType), address, IsVolatile(expression.Object));

        LLVMValueRef result = GenerateCompoundOperation(expression.Operator, left, right, targetType);

        result = ConvertValue(result, GetExpressionType(expression.Object), targetType);
        
        BuildStore(result, address, IsVolatile(expression.Object));

        return result;
    }
    
    private LLVMValueRef GenerateBitsetMemberAssignment(AssignmentExpression assignment, MemberExpression memberExpression, BitsetMemberSymbol member)
    {
        if (assignment.Operator != AssignmentOperator.Assign)
            throw new NotSupportedException("Only direct assignment is currently supported for bitset members.");

        if (!_bitsetMemberIndices.TryGetValue(member, out uint index))
            throw new InvalidOperationException($"Bitset member '{member.Name}' has no generated index.");

        bool isVolatile = IsVolatile(assignment.Object);

        LLVMValueRef parentAddress = GenerateAddress(memberExpression.Object);

        LLVMTypeRef storageType = GetLLVMType(memberExpression.ObjectType);

        LLVMValueRef current = BuildLoad(storageType, parentAddress, isVolatile, "bitset.current");

        LLVMValueRef value = GenerateExpression(assignment.Value, memberExpression.ResolvedType);

        LLVMValueRef shift = LLVMValueRef.CreateConstInt(storageType, index);
        
        LLVMValueRef mask = _builder.BuildShl(LLVMValueRef.CreateConstInt(storageType, 1), shift, "bitset.mask");

        LLVMValueRef invertedMask = _builder.BuildNot(mask, "bitset.inverted.mask");

        LLVMValueRef cleared = _builder.BuildAnd(current, invertedMask, "bitset.cleared");

        LLVMValueRef extended = _builder.BuildZExt(value, storageType, "bitset.value.extended");

        LLVMValueRef shiftedValue = _builder.BuildShl(extended, shift, "bitset.value.shifted");

        LLVMValueRef updated = _builder.BuildOr(cleared, shiftedValue, "bitset.updated");

        BuildStore(updated, parentAddress, isVolatile);

        return value;
    }

    private LLVMValueRef GenerateCompoundOperation(AssignmentOperator assignmentOperator, LLVMValueRef left, LLVMValueRef right, TypeBase targetType)
    {
        bool isFloat = TypeSystem.IsFloatingType(targetType);
        bool isSigned = TypeSystem.IsSignedIntegerType(targetType);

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

        return BuildLoad(GetLLVMType(indexExpression.ResolvedType), elementAddress, IsVolatile(indexExpression.Object), "element.value");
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

        bool sourceInt = TypeSystem.IsIntegerType(sourceType) || TypeSystem.IsCharacterType(sourceType);
        bool targetInt = TypeSystem.IsIntegerType(targetType) || TypeSystem.IsCharacterType(targetType);
        
        bool sourceUInt = TypeSystem.IsUnsignedIntegerType(sourceType);
        bool targetUInt = TypeSystem.IsUnsignedIntegerType(targetType);

        bool sourceFloat = TypeSystem.IsFloatingType(sourceType);
        bool targetFloat = TypeSystem.IsFloatingType(targetType);

        bool sourceBool = TypeSystem.IsBooleanType(sourceType);
        bool targetBool = TypeSystem.IsBooleanType(targetType);

        bool sourcePointer = TypeSystem.IsPointerType(sourceType);
        bool targetPointer = TypeSystem.IsPointerType(targetType);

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

        throw new InvalidOperationException($"Unsupported cast from {TypeSystem.GetTypeName(sourceType)} to {TypeSystem.GetTypeName(targetType)}.");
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
            TypeSystem typeSystem = new(_backendContext.CompilerOptions);
            type = literal.Kind switch
            {
                LiteralKind.Integer => GetLLVMPrimitiveType((PrimitiveType)typeSystem.ResolveSizedType(new PrimitiveType(PrimitiveTypeKind.Int))),
                LiteralKind.Float => GetLLVMPrimitiveType((PrimitiveType)typeSystem.ResolveSizedType(new PrimitiveType(PrimitiveTypeKind.Float))),
                LiteralKind.Hexadecimal => GetLLVMPrimitiveType((PrimitiveType)typeSystem.ResolveSizedType(new PrimitiveType(PrimitiveTypeKind.UInt))),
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
                BitsetType bitsetType => GetLLVMBitsetType(bitsetType),
                _ => throw new NotSupportedException($"Unsupported literal target type: {TypeSystem.GetTypeName(targetType)}")
            };
        }
        
        if (targetType is PointerType && literal.Kind is LiteralKind.Integer or LiteralKind.Hexadecimal)
        {
            ulong address = literal.Kind switch
            {
                LiteralKind.Integer => unchecked((ulong)Convert.ToInt64(literal.Value)),
                LiteralKind.Hexadecimal => Convert.ToUInt64(literal.Value.ToString()[2..], 16),
                _ => throw new InvalidOperationException()
            };

            LLVMTypeRef integerType = _context.Int64Type;
            LLVMValueRef integerValue = LLVMValueRef.CreateConstInt(integerType, address);

            return _builder.BuildIntToPtr(integerValue, GetLLVMType(targetType), "inttoptr");
        }
        
        return literal.Kind switch
        {
            LiteralKind.Integer => LLVMValueRef.CreateConstInt(type, unchecked((ulong)Convert.ToInt64(literal.Value)), true),
            LiteralKind.Float => LLVMValueRef.CreateConstReal(type, Convert.ToDouble(literal.Value, CultureInfo.InvariantCulture)),
            LiteralKind.Hexadecimal => LLVMValueRef.CreateConstInt(type, unchecked((ulong)Convert.ToUInt64(literal.Value.ToString()[2..], 16))),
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
        
        if (symbol is BitsetMemberSymbol)
            throw new InvalidOperationException("Bitset members are packed bits and cannot be addressed directly.");
                
        if (symbol is not VariableSymbol && symbol is not FieldSymbol)
            throw new InvalidOperationException($"Member '{symbol.Name}' is not an instance field.");

        TypeBase objectType = memberAccess.ObjectType ?? throw new InvalidOperationException("Missing member object type.");

        SymbolBase objectSymbol = objectType switch
        {
            EntityType entityType => entityType.Symbol,
            StructType structType => structType.Symbol,
            _ => throw new InvalidOperationException($"Type '{TypeSystem.GetTypeName(objectType)}' cannot contain instance fields.")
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
                throw new NotSupportedException($"Cannot index type '{TypeSystem.GetTypeName(arrayType)}'.");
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
        if (value.TypeOf == GetLLVMType(targetType))
            return value;
        
        if (valueType.Equals(targetType))
            return value;
        
        if (TypeSystem.IsVoidType(valueType) && TypeSystem.IsPointerType(targetType))
            return LLVMValueRef.CreateConstNull(GetLLVMType(targetType));

        LLVMTypeRef sourceLLVMType = GetLLVMType(valueType);
        LLVMTypeRef targetLLVMType = GetLLVMType(targetType);

        if (TypeSystem.IsPrimitiveKind(valueType, out PrimitiveTypeKind valueKind) && TypeSystem.IsPrimitiveKind(targetType, out PrimitiveTypeKind targetKind))
        {
            if (valueKind == targetKind)
                return value;
            
            bool sourceFloat = TypeSystem.IsFloatingType(valueType);
            bool targetFloat = TypeSystem.IsFloatingType(targetType);
            
            uint sourceWidth = value.TypeOf.IntWidth;
            uint targetWidth = targetLLVMType.IntWidth;
            
            if (sourceFloat && targetFloat)
                return sourceWidth > targetWidth ? _builder.BuildFPTrunc(value, targetLLVMType, "fptrunc") : _builder.BuildFPExt(value, targetLLVMType, "fpext");

            if (!sourceFloat && !targetFloat)
            {
                if (sourceWidth > targetWidth)
                    return _builder.BuildTrunc(value, targetLLVMType, "trunc");

                if (sourceWidth < targetWidth)
                    return TypeSystem.IsSignedIntegerType(valueType) ? _builder.BuildSExt(value, targetLLVMType, "sext") : _builder.BuildZExt(value, targetLLVMType, "zext");

                return value;
            }

            if (!sourceFloat && targetFloat)
                return TypeSystem.IsSignedIntegerType(valueType) ? _builder.BuildSIToFP(value, targetLLVMType, "sitofp") : _builder.BuildUIToFP(value, targetLLVMType, "uitofp");

            if (sourceFloat && !targetFloat)
                return TypeSystem.IsSignedIntegerType(targetType) ? _builder.BuildFPToSI(value, targetLLVMType, "fptosi") : _builder.BuildFPToUI(value, targetLLVMType, "fptoui");
        }
        
        if (TypeSystem.IsArrayType(valueType, out ArrayType sourceArray) && TypeSystem.IsPointerType(targetType, out PointerType targetPointer))
        {
            TypeBase elementType = sourceArray.BaseType;

            if(!TypeSystem.AreTypesCompatible(targetPointer, elementType))
                throw new NotSupportedException($"Cannot convert '{TypeSystem.GetTypeName(valueType)}' to '{TypeSystem.GetTypeName(targetType)}'.");

            return value;
        }
        
        if (TypeSystem.IsPointerType(valueType) && TypeSystem.IsPointerType(targetType))
            return value;
        
        if (TypeSystem.IsIntegerType(valueType) && TypeSystem.IsPointerType(targetType))
            return _builder.BuildIntToPtr(value, targetLLVMType, "inttoptr");
        
        if (TypeSystem.IsStringType(valueType) && TypeSystem.IsPointerType(targetType, out PointerType targetPointer1) && TypeSystem.IsCharacterType(targetPointer1.BaseType))
            return value;
        
        if (TypeSystem.IsPointerType(valueType, out PointerType sourcePointer) && TypeSystem.IsCharacterType(sourcePointer.BaseType) && TypeSystem.IsStringType(targetType))
            return value;
        
        if (TypeSystem.IsIntegerType(valueType) && TypeSystem.IsBitsetType(targetType))
            return value;
        
        if (TypeSystem.IsEnumType(targetType, out EnumType expectedEnum) && TypeSystem.IsEnumType(valueType, out EnumType actualEnum) && expectedEnum.Symbol == actualEnum.Symbol)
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
                parts.Add(TypeSystem.GetMangledTypeName(part.Type));
        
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

        return IsVolatileSymbol(symbol);
    }

    private bool IsVolatileSymbol(SymbolBase symbol)
    {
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
            
            _ => throw new NotSupportedException($"Unsupported type: {TypeSystem.GetTypeName(type)}")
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