using System.Numerics;
using Astra.Objects.Enums;
using Astra.Objects.Parser;
using Astra.Objects.Parser.Expression;
using Astra.Objects.Parser.Statement;
using Astra.Objects.Parser.Statement.ControlFlow;
using Astra.Objects.Parser.Statement.Declaration;
using Astra.Objects.Semantic;
using Astra.Objects.TypeSystem;
using Astra.Objects.TypeSystem.SemanticPhase;
using LLVMSharp.Interop;

namespace Astra.Objects.Backend.LLVM;

public sealed class LLVMCodeGenerator(LLVMContextRef _context, LLVMBuilderRef _builder, BackendContext _backendContext)
{
    private LLVMModuleContext _currentModuleContext;
    private Dictionary<SymbolBase, LLVMTypeRef> _types { get; } = [];
    private Dictionary<string, LLVMValueRef> _functions { get; } = [];
    private Dictionary<SymbolBase, LLVMValueRef> _variables = [];
    
    private readonly Stack<LLVMBasicBlockRef> _breakTargets = [];
    private readonly Stack<LLVMBasicBlockRef> _continueTargets = [];
    private LLVMValueRef _currentFunction;
    
    public void Generate(List<LLVMModuleContext> modules)
    {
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
        
        LLVMTypeRef type = LLVMTypeRef.CreateInt(storageWidth);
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
        
        LLVMTypeRef type = LLVMTypeRef.CreateInt(storageWidth);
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
            throw new InvalidOperationException($"LLVM type for entity '{entitySymbol.Name}' has not been generated.");

        List<LLVMTypeRef> members = entityDecl.Body.Statements.OfType<VariableDeclaration>().Select(v => GetLLVMType(v.Type)).ToList();
        
        DefineDeclarations(entityDecl.Body.Statements, entitySymbol.Scope);

        type.StructSetBody(members.ToArray(), false);
    }

    private void DefineStructDecl(StructDeclaration structDecl, Scope scope)
    {
        StructSymbol structSymbol = GetSymbol<StructSymbol>(structDecl.Name, scope);
        
        if (!_types.TryGetValue(structSymbol, out LLVMTypeRef type))
            throw new InvalidOperationException($"LLVM type for struct '{structSymbol.Name}' has not been generated.");
        
        LLVMTypeRef[] members = structDecl.Fields.OfType<VariableDeclaration>().Select(field => GetLLVMType(field.Type)).ToArray();

        type.StructSetBody(members, false);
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
        
        _functions.Add(name, function);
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
        string name = GetMangledName(functionSymbol);

        if (!_functions.TryGetValue(name, out LLVMValueRef function))
            throw new InvalidOperationException($"LLVM function '{name}' has not been declared.");
        _currentFunction = function;

        LLVMBasicBlockRef entryBlock = _context.AppendBasicBlock(function, "entry");

        _builder.PositionAtEnd(entryBlock);

        for (uint i = 0; i < functionSymbol.Parameters.Count; i++)
        {
            ParameterSymbol parameterSymbol = functionSymbol.Parameters[(int)i];

            LLVMValueRef parameter = function.GetParam(i);
            
            LLVMTypeRef parameterType = GetLLVMType(parameterSymbol.Type);

            LLVMValueRef storage = _builder.BuildAlloca(parameterType, parameterSymbol.Name);

            _builder.BuildStore(parameter, storage);

            _variables.Add(parameterSymbol, storage);
        }

        GenerateBlock(functionDecl.Body, functionSymbol.Scope);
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
            
        LLVMTypeRef variableType = GetLLVMType(variableSymbol.Type);

        LLVMValueRef storage = _builder.BuildAlloca(variableType, variableSymbol.Name);
        
        _variables.Add(variableSymbol, storage);
        
        if (variableDecl.Expression != null)
        {
            LLVMValueRef value = GenerateExpression(variableDecl.Expression);
            _builder.BuildStore(value, storage);
        }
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
        
    }

    private void GenerateIfStatement(IfStatement ifStatement)
    {
        
    }

    private void GenerateReturnStatement(ReturnStatement returnStatement)
    {
        if (returnStatement.Expression == null)
        {
            _builder.BuildRetVoid();
            return;
        }

        LLVMValueRef value = GenerateExpression(returnStatement.Expression);
        _builder.BuildRet(value);
    }

    private void GenerateWhileStatement(WhileStatement whileStatement)
    {
        LLVMBasicBlockRef conditionBlock = _context.AppendBasicBlock(_currentFunction, "while.condition");
        LLVMBasicBlockRef bodyBlock = _context.AppendBasicBlock(_currentFunction, "while.body");
        LLVMBasicBlockRef endBlock = _context.AppendBasicBlock(_currentFunction, "while.end");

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
    
    private LLVMValueRef GenerateExpression(ExpressionBase expression)
    {
        return null;
    }

    #endregion
    
    #region Global Declarations

    private void GenerateGlobals(LLVMModuleContext moduleContext)
    {
        _currentModuleContext = moduleContext;

    }

    #endregion
    
    #region Helpers

    private string GetMangledName(IScopedSymbol symbol)
    {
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

        if (symbol is FunctionSymbol functionSymbol)
            foreach (ParameterSymbol part in functionSymbol.Parameters)
                parts.Add(TypeSystem.TypeSystem.GetMangledTypeName(part.Type));
        
        return string.Join("_", parts);
    }
    
    private T GetSymbol<T>(string name, Scope scope)
    {
        SymbolGroup group = scope.LookupLocal(name);
        
        T? symbol = group.Symbols.OfType<T>().FirstOrDefault();
        
        return symbol;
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
            
            _ => throw new NotSupportedException($"Unsupported type: {type.GetType().Name}")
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

            PrimitiveTypeKind.Float16 => _context.HalfType,
            PrimitiveTypeKind.Float32 => _context.FloatType,
            PrimitiveTypeKind.Float64 => _context.DoubleType,
            PrimitiveTypeKind.Float128 => _context.FP128Type,

            PrimitiveTypeKind.Character => _context.Int8Type,

            PrimitiveTypeKind.Boolean => _context.Int1Type,
            PrimitiveTypeKind.Void => _context.VoidType,

        };
    }

    private LLVMTypeRef GetLLVMPointerType(PointerType pointer) => LLVMTypeRef.CreatePointer(GetLLVMType(pointer.BaseType), 0);

    private LLVMTypeRef GetLLVMArrayType(ArrayType array)
    {
        return null;
    }
    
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