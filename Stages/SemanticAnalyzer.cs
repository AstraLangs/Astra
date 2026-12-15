using Astra.Objects.Compiler;
using Astra.Objects.Enums;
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
using BinaryExpression = Astra.Objects.Parser.Expression.BinaryExpression;
using IndexExpression = Astra.Objects.Parser.Expression.IndexExpression;
using MemberExpression = Astra.Objects.Parser.Expression.MemberExpression;
using Parameter = Astra.Objects.Parser.Parameter;
using UnaryExpression = Astra.Objects.Parser.Expression.UnaryExpression;

namespace Astra.Stages;

public class SemanticAnalyzer(ProgramNode mergedAst, ConsoleLogger logger, CompilerOptions options)
{
    private readonly SymbolTable _modules = new();

    private ModuleSymbol _globalModule;
    private ModuleSymbol _currentModule;
    private Scope _currentScope = new Scope(null, null, logger);
    private FunctionSymbol _currentFunction;
    private VariableSymbol _currentVariable;
    
    private TypeSystem _typeSystem;
    private int _loopDepth = 0;
    
    public SemanticResult Analyze()
    {
        _typeSystem = new TypeSystem(options);
        
        Collect(mergedAst);
        ResolveImports(mergedAst);
        ResolveTypes(mergedAst);
        AnalyzeBodies(mergedAst);
        ValidateAst(mergedAst);
        
        return new SemanticResult(mergedAst, _modules);
    }

    #region Declaration Collection

    private void Collect(ProgramNode mergedAst)
    {
        foreach (ModuleNode module in mergedAst.Modules)
        {
            ModuleSymbol moduleSymbol = new(module.Name, EnterNewScope(module.Name));
            _modules.Add(moduleSymbol);
            _currentModule = moduleSymbol;
            
            if (module.Name == "global")
                _globalModule = moduleSymbol;
            
            CollectDeclarations(module.Declarations);
            
            ExitScope();
        }
    }

    private void CollectDeclarations(List<AstNode> nodes)
    {
        if (nodes.Count == 0)
            return;
        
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
                case IfStatement ifStatement:
                    CollectIf(ifStatement);
                    break;
                case WhileStatement whileStatement:
                    CollectWhile(whileStatement);
                    break;
                case ForStatement forStatement:
                    CollectFor(forStatement);
                    break;
            }
        }
    }

    private void CollectEntity(EntityDeclaration entityDecl)
    {
        Scope parentScope = _currentScope;
        
        EntitySymbol entitySymbol = new(entityDecl.Name, EnterNewScope(entityDecl.Name), entityDecl.Modifiers, entityDecl.Span);
        
        parentScope.Declare(entitySymbol);
        
        CollectTypeParameters(entityDecl.TypeParameters);
        CollectDeclarations(entityDecl.Body.Statements);
        
        ExitScope();
    }
    
    private void CollectStruct(StructDeclaration structDecl)
    {
        Scope parentScope = _currentScope;
        
        StructSymbol structSymbol = new(structDecl.Name, EnterNewScope(structDecl.Name), structDecl.Modifiers, structDecl.Span);
        
        parentScope.Declare(structSymbol);
        
        CollectTypeParameters(structDecl.TypeParameters);
        CollectFields(structDecl.Fields);
        
        ExitScope();
    }
    
    private void CollectInterface(InterfaceDeclaration interfaceDecl)
    {
        Scope parentScope = _currentScope;
        
        InterfaceSymbol interfaceSymbol = new(interfaceDecl.Name, EnterNewScope(interfaceDecl.Name), interfaceDecl.Modifiers, interfaceDecl.Span);
        
        parentScope.Declare(interfaceSymbol);
        
        CollectTypeParameters(interfaceDecl.TypeParameters);
        CollectDeclarations(interfaceDecl.Fields);
        
        ExitScope();
    }
    
    private void CollectEnum(EnumDeclaration enumDecl)
    {
        Scope parentScope = _currentScope;
        
        EnumSymbol enumSymbol = new(enumDecl.Name, EnterNewScope(enumDecl.Name), enumDecl.Members.Count, enumDecl.Modifiers, enumDecl.Span);
        
        parentScope.Declare(enumSymbol);
        
        CollectEnumMembers(enumDecl.Members, enumSymbol);
        
        ExitScope();
    }

    private void CollectEnumMembers(List<EnumMember> enumMembers, EnumSymbol enumSymbol)
    {
        foreach (EnumMember member in enumMembers)
        {
            EnumMemberSymbol enumMember = new(member.Name, member.Value, enumSymbol, member.Span);
            
            _currentScope.Declare(enumMember);
        }
    }
    
    private void CollectBitset(BitsetDeclaration bitsetDecl)
    {
        Scope parentScope = _currentScope;
        
        BitsetSymbol bitsetSymbol = new(bitsetDecl.Name, EnterNewScope(bitsetDecl.Name), bitsetDecl.Members.Count, bitsetDecl.Modifiers, bitsetDecl.Span);
        
        parentScope.Declare(bitsetSymbol);
        
        CollectBitsetMembers(bitsetDecl.Members);
        
        ExitScope();
    }

    private void CollectBitsetMembers(List<BitsetMember> bitsetMembers)
    {
        foreach (BitsetMember member in bitsetMembers)
        {
            BitsetMemberSymbol bitsetMember = new(member.Name, member.Value, member.Span);
            
            _currentScope.Declare(bitsetMember);
        }
    }
    
    private void CollectFunction(FunctionDeclaration functionDecl)
    {
        Scope parentScope = _currentScope;
        Scope newScope = EnterNewScope(functionDecl.Name);
        
        List<ParameterSymbol> parameters = CollectParameters(functionDecl.Parameters);
        
        FunctionSymbol functionSymbol = new(functionDecl.Name, newScope, functionDecl.ReturnType, parameters, functionDecl.Modifiers, functionDecl.Span);
        
        parentScope.Declare(functionSymbol);
        
        if (functionDecl.TypeParameters.Count > 0)
            CollectTypeParameters(functionDecl.TypeParameters);
        if (functionDecl.Body != null)
            CollectDeclarations(functionDecl.Body.Statements);
        
        ExitScope();
    }

    private List<ParameterSymbol> CollectParameters(List<VariableDeclaration> parameters)
    {
        List<ParameterSymbol> parameterSymbols = [];

        foreach (VariableDeclaration parameter in parameters)
        {
            ParameterSymbol parameterSymbol = new(parameter.Name, parameter.Type, parameter.Modifiers, parameter.Span, parameter.Expression);
            
            parameterSymbols.Add(parameterSymbol);
            _currentScope.Declare(parameterSymbol);
        }
        
        return parameterSymbols;
    }
    
    private void CollectFields(List<AstNode> nodes)
    {
        foreach (VariableDeclaration variableDecl in nodes)
        {
            FieldSymbol fieldSymbol = new(variableDecl.Name, variableDecl.Type, variableDecl.Modifiers, variableDecl.Expression, variableDecl.Span);
        
            _currentScope.Declare(fieldSymbol);
        }
    }

    private void CollectVariable(VariableDeclaration variableDecl)
    {
        VariableSymbol variableSymbol = new(variableDecl.Name, variableDecl.Type, variableDecl.Modifiers, variableDecl.Expression, variableDecl.Span, _currentScope);
        
        _currentScope.Declare(variableSymbol);
    }

    private void CollectIf(IfStatement ifStatement)
    {
        ifStatement.Body.Scope = EnterNewScope("IfBody");
        CollectDeclarations(ifStatement.Body.Statements);
        ExitScope();
        
        if (ifStatement.ElseStatement != null)
            if (ifStatement.ElseStatement is BlockStatement elseBlock)
            {
                elseBlock.Scope = EnterNewScope("ElseBody");
                CollectDeclarations(elseBlock.Statements);
                ExitScope();
            }
            else if(ifStatement.ElseStatement is IfStatement elseIfStatement)
                CollectIf(elseIfStatement);
    }
    
    private void CollectFor(ForStatement forStatement)
    {
        forStatement.Scope = EnterNewScope("ForStatement");
        CollectVariable((VariableDeclaration)forStatement.Initializer);
        
        forStatement.Body.Scope = EnterNewScope("ForBody");
        CollectDeclarations(forStatement.Body.Statements);
        ExitScope();
        
        ExitScope();
    }

    private void CollectWhile(WhileStatement whileStatement)
    {
        whileStatement.Body.Scope = EnterNewScope("WhileBody");
        CollectDeclarations(whileStatement.Body.Statements);
        ExitScope();
    }

    private void CollectTypeParameters(List<TypeParameterType> typeParameters)
    {
        if (typeParameters.Count == 0)
            return;
        
        foreach (TypeParameterType typeParameter in typeParameters)
        {
            TypeParameterSymbol typeParameterSymbol = new(typeParameter.Name);

            _currentScope.Declare(typeParameterSymbol);
        }
    }
    
    #endregion
    
    #region Type Resolution
    
    private void ResolveImports(ProgramNode program)
    {
        foreach (ModuleNode module in program.Modules)
        {
            try
            {
                ModuleSymbol symbol = _modules.GetModule(module.Name);
            
                if (symbol == null)
                    throw new SemanticException(DiagnosticSeverity.Error, $"Could not resolve module {module.Name}");
                
                _currentScope = symbol.Scope;            
            
                ResolveModuleImports(symbol, module.Imports);
            }
            catch (SemanticException e)
            {
                logger.Report(e.Severity, e.Message, e.Span ?? new SourceSpan(0, 0, 0, 0, logger.CurrentFile.Value));
                throw;
            }
        }
    }

    private void ResolveModuleImports(ModuleSymbol module, List<ImportDeclaration> imports)
    {
        List<ImportSymbol> importSymbols = [];
        foreach (ImportDeclaration import in imports)
        {
            ModuleSymbol symbol = _modules.GetModule(import.ModulePath);
            if (symbol == null)
                throw new SemanticException(DiagnosticSeverity.Error, $"Could not resolve module {module.Name}");

            ImportSymbol importSymbol = new(import.ModulePath, symbol);

            HashSet<string> visited = [];
            foreach (string selectiveImport in import.Imports)
            {
                if (!visited.Add(selectiveImport))
                    throw new SemanticException(DiagnosticSeverity.Error, $"Import already contains selective import: {selectiveImport}", import.Span);
                
                SymbolGroup selectiveSymbol = symbol.Scope.LookupLocal(selectiveImport);
                
                if (selectiveSymbol == null)
                    throw new SemanticException(DiagnosticSeverity.Error, $"Could not resolve symbol {selectiveSymbol}");
                
                importSymbol.Imports.Add(selectiveImport, selectiveSymbol);
            }

            importSymbols.Add(importSymbol);
        }
        
        module.Imports = importSymbols;
    }

    private void ResolveTypes(ProgramNode program)
    {
        foreach (ModuleNode module in program.Modules)
        {
            ModuleSymbol symbol = _modules.GetModule(module.Name);
            
            _currentModule = symbol;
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
                    case ExpressionStatement expressionStatement:
                        ResolveExpression(expressionStatement.Expression, node.Span);
                        break;
                    case IfStatement ifStatement:
                        ResolveIf(ifStatement);
                        break;
                    case ForStatement forStatement:
                        ResolveFor(forStatement);
                        break;
                    case WhileStatement whileStatement:
                        ResolveWhile(whileStatement);
                        break;
                    case ReturnStatement returnStatement:
                        ResolveReturn(returnStatement);
                        break;
                }
            }
            catch (SemanticException e)
            {
                logger.Report(e.Severity, e.Message, e.Span ?? new SourceSpan(0, 0, 0, 0, logger.CurrentFile.Value));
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

    private void ResolveParameters(List<VariableDeclaration> parameters)
    {
        foreach (VariableDeclaration parameter in parameters)
        {
            ParameterSymbol symbol = GetSymbol<ParameterSymbol>(parameter.Name);

            parameter.Type = ResolveType(parameter.Type);
            symbol.Type = parameter.Type;
            if (parameter.Expression != null)
                ResolveExpression(parameter.Expression, parameter.Span);
        }
    }

    private void ResolveStruct(StructDeclaration structDecl)
    {
        StructSymbol symbol = GetSymbol<StructSymbol>(structDecl.Name);
        
        _currentScope = symbol.Scope;
        
        ResolveFields(structDecl.Fields);
        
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
        _currentVariable = symbol;
        
        variableDecl.Type = ResolveType(variableDecl.Type);
        symbol.Type = variableDecl.Type;
        ResolveExpression(variableDecl.Expression, variableDecl.Span, variableDecl.Type);
        
        _currentVariable = null;
    }
    
    private void ResolveFields(List<AstNode> nodes)
    {
        foreach (VariableDeclaration fieldDecl in nodes)
        {
            FieldSymbol symbol = GetSymbol<FieldSymbol>(fieldDecl.Name);
        
            fieldDecl.Type = ResolveType(fieldDecl.Type);
            symbol.Type = fieldDecl.Type;
            if (fieldDecl.Expression != null)
                ResolveExpression(fieldDecl.Expression, fieldDecl.Span, symbol.Type);
        }
    }

    private void ResolveIf(IfStatement ifStatement)
    {
        ResolveExpression(ifStatement.Condition, ifStatement.Span);
        
        _currentScope = ifStatement.Body.Scope;
        ResolveDeclarations(ifStatement.Body.Statements);
        ExitScope();
        
        if (ifStatement.ElseStatement is IfStatement ifElseStatement)
            ResolveIf(ifElseStatement);
        else if (ifStatement.ElseStatement is BlockStatement blockStatement)
        {
            _currentScope = blockStatement.Scope;
            ResolveDeclarations(blockStatement.Statements);
            ExitScope();
        }
    }

    private void ResolveFor(ForStatement forStatement)
    {
        _currentScope = forStatement.Scope;
        
        ResolveVariable((VariableDeclaration)forStatement.Initializer);
        ResolveExpression(forStatement.Condition, forStatement.Span);
        ResolveExpression(forStatement.Increment, forStatement.Span);
        
        _currentScope = forStatement.Body.Scope;
        ResolveDeclarations(forStatement.Body.Statements);
        ExitScope();
        
        ExitScope();
    }

    private void ResolveWhile(WhileStatement whileStatement)
    {
        _currentScope = whileStatement.Body.Scope;
        ResolveExpression(whileStatement.Condition, whileStatement.Span);
        ResolveDeclarations(whileStatement.Body.Statements);
        ExitScope();
    }

    private void ResolveReturn(ReturnStatement returnStatement)
    {
        if (returnStatement.Expression != null)
            ResolveExpression(returnStatement.Expression, returnStatement.Span);
    }
    
    private void ResolveExpression(ExpressionBase expression, SourceSpan span, TypeBase? expected = null)
    {
        if (expression == null)
            throw new SemanticException(DiagnosticSeverity.Error, $"Expression cannot be null", span);
        
        switch (expression)
        {
            case CallExpression callExpression:
                foreach (ExpressionBase argument in callExpression.Args)
                    ResolveExpression(argument, expression.Span);
                ResolveCall(callExpression);
                break;
            case IdentifierExpression identifierExpression:
                ResolveIdentifier(identifierExpression);
                break;
            case MemberExpression memberExpression:
                ResolveMember(memberExpression);
                break;
            case BinaryExpression binary:
                ResolveExpression(binary.Left, binary.Span);
                ResolveExpression(binary.Right, binary.Span);
                break;
            case ComparisonExpression comparison:
                ResolveExpression(comparison.Left, comparison.Span);
                ResolveExpression(comparison.Right, comparison.Span);
                break;
            case UnaryExpression unary:
                ResolveExpression(unary.Operand, unary.Span);
                break;
            case AssignmentExpression assignment:
                ResolveExpression(assignment.Object, assignment.Span);
                ResolveExpression(assignment.Value, assignment.Span, expected);
                break;
            case IndexExpression index:
                ResolveExpression(index.Object, index.Span);
                ResolveExpression(index.Index, index.Span);
                break;
            case CastExpression cast:
                ResolveExpression(cast.Value, cast.Span);
                break;
            case InterpolatedStringExpression interpolatedString:
                foreach (InterpolatedStringSegment segment in interpolatedString.Segments)
                {
                    switch (segment)
                    {
                        case StringSegment:
                            continue;
                        case ExpressionSegment expressionSegment:
                            ResolveExpression(expressionSegment.Expression, expressionSegment.Expression.Span);
                            break;
                    }
                }
                break;
            case ArrayLiteralExpression arrayLiteral:
                if (arrayLiteral.Elements.Count > 0)
                    foreach (ExpressionBase item in arrayLiteral.Elements)
                        if (item != null)
                            ResolveExpression(item, item.Span);
                break;
            case StructLiteralExpression structLiteral:
                Scope previousScope = _currentScope;
                if (expected is not StructType structType)
                    throw new SemanticException(DiagnosticSeverity.Error, $"Cannot assign a struct literal to {TypeSystem.GetTypeName(expected)}", span);
                _currentScope = structType.Symbol.Scope;
                if (structLiteral.Elements.Count > 0)
                    foreach (AssignmentExpression item in structLiteral.Elements)
                        if (item != null)
                        {
                            TypeBase expectedItemType = _currentScope.LookupLocal(((IdentifierExpression)item.Object).Name).Symbols.OfType<FieldSymbol>().First().Type;
                            ResolveExpression(item, item.Span, expectedItemType);
                        }
                _currentScope = previousScope;
                break;
            case TypeExpression:
            case LiteralExpression:
                break;
            default:
                throw new NotSupportedException($"Expression resolution not implemented for '{expression.GetType().Name}'.");
        }
    }

    private void ResolveCall(CallExpression callExpression)
    {
        SymbolGroup symbolGroup;
        switch (callExpression.Object)
        {
            case IdentifierExpression identifierExpression:
                ResolveIdentifier(identifierExpression);
                symbolGroup = identifierExpression.ResolvedSymbol;
                
                if (symbolGroup == null)
                    throw new SemanticException(DiagnosticSeverity.Error, $"Cannot resolve method '{identifierExpression.Name}'.");
                break;
            case MemberExpression memberExpression:
                ResolveMember(memberExpression);
                symbolGroup = memberExpression.ResolvedSymbol;
                
                if (symbolGroup == null)
                    throw new SemanticException(DiagnosticSeverity.Error, $"Cannot resolve method '{memberExpression.Member}'.");
                break;
            default:
                throw new SemanticException(DiagnosticSeverity.Error, $"Cannot resolve call expression for '{callExpression.Object.GetType().Name}'.");
        }
        
        callExpression.ResolvedSymbol = ResolveOverload(symbolGroup, callExpression);
    }

    private FunctionSymbol ResolveOverload(SymbolGroup symbolGroup, CallExpression callExpression)
    {
        List<TypeBase> argTypes = [];
        foreach (ExpressionBase argType in callExpression.Args)
            argTypes.Add(AnalyzeExpression(argType, null, argType.Span));

        IEnumerable<FunctionSymbol>? functionSymbols = symbolGroup.Symbols.OfType<FunctionSymbol>();
            
        if (functionSymbols != null)
            foreach (FunctionSymbol symbol in functionSymbols)
            {
                if (symbol.Parameters.Count != callExpression.Args.Count)
                    continue;

                bool matches = true;

                for (int i = 0; i < argTypes.Count; i++)
                {
                    if (!TypeSystem.AreTypesCompatible(ResolveType(symbol.Parameters[i].Type), ResolveType(argTypes[i])))
                    {
                        matches = false;
                        break;
                    }
                }
                
                if (matches)
                    return symbol;
            }
        
        throw new SemanticException(DiagnosticSeverity.Error, $"No method to overload found for '{symbolGroup.Symbols.FirstOrDefault()?.Name ?? "<unknown>"}'.", callExpression.Span);
    }

    private void ResolveIdentifier(IdentifierExpression identifierExpression)
    {
        if (identifierExpression.ResolvedSymbol != null)
            return;

        if (_currentVariable != null && _currentVariable.Name == identifierExpression.Name)
        {
            logger.Report(DiagnosticSeverity.Error, $"Self initialization of variable '{identifierExpression.Name}' is now allowed.", identifierExpression.Span);
            return;
        }
        
        SymbolGroup? symbolGroup = GetSymbolGroup(identifierExpression.Name, false);
        
        if (symbolGroup == null)
        {
            logger.Report(DiagnosticSeverity.Error, $"Undefined identifier '{identifierExpression.Name}'.", identifierExpression.Span);
            return;
        }
        
        
        SymbolBase? symbol = symbolGroup.Symbols.FirstOrDefault();

        if (symbol == null)
            return;
        
        identifierExpression.ResolvedType = symbol switch
        {
            VariableSymbol variable => variable.Type,
            ParameterSymbol parameter => parameter.Type,
            FieldSymbol field => field.Type,
            FunctionSymbol function => function.ReturnType,
            _ => null
        };
        identifierExpression.ResolvedSymbol = symbolGroup;
    }

    private void ResolveMember(MemberExpression memberExpression)
    {
        ResolveExpression(memberExpression.Object, memberExpression.Span);

        if (memberExpression.ResolvedSymbol != null)
            return;
        
        TypeBase? objectType = ResolveType(AnalyzeExpression(memberExpression.Object, null, memberExpression.Object.Span));
        memberExpression.ObjectType = objectType;
        
        Scope? memberScope = objectType switch
        {
            EntityType entityType => entityType.Symbol.Scope,
            StructType structType => structType.Symbol.Scope,
            BitsetType bitsetType => bitsetType.Symbol.Scope,
            EnumType enumType => enumType.Symbol.Scope,
            _ => null
        };
        
        if (memberScope == null)
        {
            logger.Report(DiagnosticSeverity.Error, $"Type does not support member access '{memberExpression.Member}'.", memberExpression.Span);
            return;
        }
        
        SymbolGroup symbolGroup = memberScope.LookupLocal(memberExpression.Member);

        if (symbolGroup == null)
        { 
            logger.Report(DiagnosticSeverity.Error, $"Undefined member '{memberExpression.Member}'.", memberExpression.Span);
            return;
        }
        
        memberExpression.ResolvedSymbol = symbolGroup;
    }

    private TypeBase ResolveType(TypeBase type)
    {
        switch (type)
        {
            case NamedType namedType:
                return ResolveNamedType(namedType);
            case ArrayType arrayType:
                arrayType.BaseType = ResolveType(arrayType.BaseType);
                ResolveExpression(arrayType.ArraySize, arrayType.ArraySize.Span);
                return arrayType;
            case PointerType pointerType:
                pointerType.BaseType = ResolveType(pointerType.BaseType);
                return pointerType;
            case ReferenceType referenceType:
                referenceType.BaseType = ResolveType(referenceType.BaseType);
                return referenceType;
            case GenericType genericType:
                genericType.BaseType = ResolveType(genericType.BaseType);
                for (int i = 0; i < genericType.TypeArguments.Count; i++)
                    genericType.TypeArguments[i] = ResolveType(genericType.TypeArguments[i]);
                return genericType;
            case PrimitiveType primitiveType:
                return _typeSystem.ResolveSizedType(primitiveType);
            default:
                return type;
        }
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
            _ => throw new SemanticException(DiagnosticSeverity.Error, $"Symbol '{namedType.Name}' not found")
        };
    }
    
    #endregion
    
    #region Body Analysis

    private void AnalyzeBodies(ProgramNode program)
    {
        foreach (ModuleNode module in program.Modules)
        {
            ModuleSymbol symbol = _modules.GetModule(module.Name);

            _currentModule = symbol;
            _currentScope = symbol.Scope;

            AnalyzeStatements(module.Declarations);
        }
    }

    private void AnalyzeEntity(EntityDeclaration entityDecl)
    {
        EntitySymbol symbol = GetSymbol<EntitySymbol>(entityDecl.Name);
        
        _currentScope = symbol.Scope;
        
        AnalyzeInheritance(entityDecl);
        AnalyzeParameters(entityDecl.Parameters);
        AnalyzeStatements(entityDecl.Body.Statements);
        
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
        AnalyzeStatements(functionDecl.Body.Statements);
        
        ExitScope();
        _currentFunction = null;
    }

    private void AnalyzeVariable(VariableDeclaration variableDecl)
    {
        VariableSymbol symbol = GetSymbol<VariableSymbol>(variableDecl.Name);
        
        TypeBase valueType = AnalyzeExpression(variableDecl.Expression, variableDecl.Type, variableDecl.Span);
        
        if (valueType == null)
            return;
        
        if (!TypeSystem.AreTypesCompatible(variableDecl.Type, valueType))
            throw new SemanticException(DiagnosticSeverity.Error, $"Cannot assign '{TypeSystem.GetTypeName(valueType)}' to '{TypeSystem.GetTypeName(variableDecl.Type)}'.", variableDecl.Span);
    }

    private void AnalyzeStatements(List<AstNode> statement)
    {
        foreach (AstNode statementNode in statement)
        {
            try
            {
                switch (statementNode)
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
                        AnalyzeExpression(expressionStatement.Expression, null, expressionStatement.Span);
                        break;
                    case ReturnStatement returnStatement:
                        AnalyzeReturnStatement(returnStatement);
                        break;
                    case BreakStatement breakStatement:
                        AnalyzeBreakStatement(breakStatement);
                        break;
                    case ContinueStatement continueStatement:
                        AnalyzeContinueStatement(continueStatement);
                        break;
                    case IfStatement ifStatement:
                        AnalyzeIfStatement(ifStatement);
                        break;
                    case ForStatement forStatement:
                        AnalyzeForStatement(forStatement);
                        break;
                    case WhileStatement whileStatement:
                        AnalyzeWhileStatement(whileStatement);
                        break;
                }
            }
            catch (SemanticException e)
            {
                logger.Report(e.Severity, e.Message, e.Span ?? new SourceSpan(0, 0, 0, 0, logger.CurrentFile.Value));
            }
        }
    }
    
    private void AnalyzeIfStatement(IfStatement ifStatement)
    {
        if (!TypeSystem.IsBooleanType(AnalyzeExpression(ifStatement.Condition)))
            throw new SemanticException(DiagnosticSeverity.Error, "Condition must be boolean.", ifStatement.Condition.Span);
        
        _currentScope = ifStatement.Body.Scope;
        AnalyzeStatements(ifStatement.Body.Statements);
        ExitScope();

        if (ifStatement.ElseStatement != null)
            if (ifStatement.ElseStatement is BlockStatement elseBlock)
            {
                _currentScope = elseBlock.Scope;
                AnalyzeStatements(elseBlock.Statements);
                ExitScope();
            }
            else if (ifStatement.ElseStatement is IfStatement elseIfStatement)
                AnalyzeIfStatement(elseIfStatement);
            else
                throw new SemanticException(DiagnosticSeverity.Error, "ElseStatement must be a statement.", ifStatement.ElseStatement.Span);
    }
    
    private void AnalyzeForStatement(ForStatement forStatement)
    {
        _currentScope = forStatement.Scope;

        try
        {
            AnalyzeVariable((VariableDeclaration)forStatement.Initializer);

            if (!TypeSystem.IsBooleanType(AnalyzeExpression(forStatement.Condition)))
                throw new SemanticException(DiagnosticSeverity.Error, "Condition must be boolean.", forStatement.Condition.Span);

            AnalyzeExpression(forStatement.Increment);

            _currentScope = forStatement.Body.Scope;
            _loopDepth++;

            try
            {
                AnalyzeStatements(forStatement.Body.Statements);
            }
            finally
            {
                _loopDepth--;
                ExitScope();
            }
        }
        finally
        {
            ExitScope();
        }
    }
    
    private void AnalyzeWhileStatement(WhileStatement whileStatement)
    {
        if (!TypeSystem.IsBooleanType(AnalyzeExpression(whileStatement.Condition)))
            throw new SemanticException(DiagnosticSeverity.Error, "Condition must be boolean.", whileStatement.Condition.Span);

        _currentScope = whileStatement.Body.Scope;
        _loopDepth++;
        
        AnalyzeStatements(whileStatement.Body.Statements);
        
        _loopDepth--;
        ExitScope();
    }

    private void AnalyzeBreakStatement(BreakStatement breakStatement)
    {
        if (_loopDepth == 0)
            throw new SemanticException(DiagnosticSeverity.Error, "Break must be inside a loop.", breakStatement.Span);
    }

    private void AnalyzeContinueStatement(ContinueStatement continueStatement)
    {
        if (_loopDepth == 0)
            throw new SemanticException(DiagnosticSeverity.Error, "Continue must be inside a loop.", continueStatement.Span);
    }

    private void AnalyzeReturnStatement(ReturnStatement returnStatement)
    {
        FunctionSymbol function = _currentFunction;

        if (returnStatement.Expression == null && !TypeSystem.IsVoidType(function.ReturnType))
        {
            logger.Report(DiagnosticSeverity.Error, $"Function '{function.Name}' must return a value.", returnStatement.Span);
            return;
        }

        if (returnStatement.Expression != null && TypeSystem.IsVoidType(function.ReturnType))
        {
            logger.Report(DiagnosticSeverity.Error, $"Void function '{function.Name}' cannot return a value.", returnStatement.Span);
            return;
        }
        
        if (returnStatement.Expression == null)
            return;

        TypeBase expectedType = ResolveType(function.ReturnType);
        TypeBase actualType = AnalyzeExpression(returnStatement.Expression, expectedType, returnStatement.Span);
        
        if (!TypeSystem.AreTypesCompatible(expectedType, actualType))
            logger.Report(DiagnosticSeverity.Error, $"Cannot return '{TypeSystem.GetTypeName(actualType)}' from a function returning '{TypeSystem.GetTypeName(expectedType)}'.", returnStatement.Span);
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
                throw new SemanticException(DiagnosticSeverity.Error, $"Cannot inherit from a '{type.Name}'", entityDecl.Span);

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

    private void AnalyzeParameters(List<VariableDeclaration> parameters)
    {
        foreach (VariableDeclaration parameter in parameters)
        {
            if (parameter.Expression == null)
                continue;
            
            TypeBase expectedType = ResolveType(parameter.Type);
            TypeBase actualType = AnalyzeExpression(parameter.Expression, parameter.Type);
            
            if (!TypeSystem.AreTypesCompatible(expectedType, actualType))
                logger.Report(DiagnosticSeverity.Error, $"Cannot assign '{TypeSystem.GetTypeName(actualType)}' to parameter '{parameter.Name}' of type '{TypeSystem.GetTypeName(expectedType)}'.", parameter.Span);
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
                TypeBase actualType = AnalyzeExpression(variableDecl.Expression, variableDecl.Type);
            
                if (!TypeSystem.AreTypesCompatible(expectedType, actualType))
                    logger.Report(DiagnosticSeverity.Error, $"Cannot assign '{TypeSystem.GetTypeName(actualType)}' to field '{variableDecl.Name}' of type '{TypeSystem.GetTypeName(expectedType)}'.", variableDecl.Span);
            }
            else if (field is not FunctionDeclaration || !isInterface)
                logger.Report(DiagnosticSeverity.Error, $"Struct cannot contain a '{field.GetType().Name}'", field.Span);
        }
    }
    
    #endregion
    
    #region Expression Analysis
    
    private TypeBase AnalyzeExpression(ExpressionBase expression, TypeBase expectedType = null, SourceSpan span = null)
    {
        if (expression == null)
            throw new SemanticException(DiagnosticSeverity.Error, $"Expression cannot be null", span);

        TypeBase resolvedType = expression switch
        {
            ArrayLiteralExpression arrayLiteral => AnalyzeArrayLiteral(arrayLiteral, expectedType),
            AssignmentExpression assignment => AnalyzeAssignment(assignment),
            BinaryExpression binary => AnalyzeBinary(binary),
            ComparisonExpression comparison => AnalyzeComparison(comparison),
            CallExpression call => AnalyzeCall(call),
            CastExpression cast => AnalyzeCast(cast),
            IdentifierExpression identifier => AnalyzeIdentifier(identifier),
            IndexExpression index => AnalyzeIndex(index),
            InterpolatedStringExpression interpolatedString => AnalyzeInterpolatedString(interpolatedString),
            LiteralExpression literal => AnalyzeLiteral(literal),
            MemberExpression member => AnalyzeMember(member),
            StructLiteralExpression structLiteral => AnalyzeStructLiteral(structLiteral, expectedType),
            TypeExpression type => AnalyzeType(type),
            UnaryExpression unary => AnalyzeUnary(unary),
            _ => throw new SemanticException(DiagnosticSeverity.Error, $"Unsupported expression '{expression.GetType().Name}", span)
        };

        expression.ResolvedType = resolvedType;

        return resolvedType;
    }

    private TypeBase AnalyzeLiteral(LiteralExpression literal)
    {
        return literal.Kind switch
        {
            LiteralKind.Integer => _typeSystem.ResolveSizedType(new PrimitiveType(PrimitiveTypeKind.Int)),
            LiteralKind.Float => _typeSystem.ResolveSizedType(new PrimitiveType(PrimitiveTypeKind.Float)),
            LiteralKind.Hexadecimal => _typeSystem.ResolveSizedType(new PrimitiveType(PrimitiveTypeKind.UInt)),
            LiteralKind.String => new PrimitiveType(PrimitiveTypeKind.String),
            LiteralKind.Character => new PrimitiveType(PrimitiveTypeKind.Character),
            LiteralKind.Boolean => new PrimitiveType(PrimitiveTypeKind.Boolean),
            LiteralKind.Null => new NullType(),
            _ => throw new SemanticException(DiagnosticSeverity.Error, $"Unsupported literal kind '{literal.Kind}'", literal.Span)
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

    private TypeBase AnalyzeInterpolatedString(InterpolatedStringExpression interpolatedString)
    {
        foreach (InterpolatedStringSegment segment in interpolatedString.Segments)
        {
            switch (segment)
            {
                case StringSegment:
                    continue;
                case ExpressionSegment expressionSegment:
                    AnalyzeExpression(expressionSegment.Expression);
                    ValidateStringConversion(expressionSegment.Expression.ResolvedType);
                    break;
            }
        }
        
        return new PrimitiveType(PrimitiveTypeKind.String);
    }

    private TypeBase AnalyzeMember(MemberExpression member)
    {
        if (member.ResolvedSymbol == null || member.ResolvedSymbol.Symbols.Count == 0)
            return null;
        
        return member.ResolvedSymbol.Symbols[0] switch
        {
            FieldSymbol field => field.Type,
            BitsetMemberSymbol => new PrimitiveType(PrimitiveTypeKind.Boolean),
            EnumMemberSymbol enumMember => new EnumType(enumMember.EnumSymbol),            
            VariableSymbol variable => variable.Type,
            FunctionSymbol function => function.ReturnType,
            EntitySymbol entity => new EntityType(entity),
            StructSymbol structSymbol => new StructType(structSymbol),
            InterfaceSymbol interfaceSymbol => new InterfaceType(interfaceSymbol),
            EnumSymbol enumSymbol => new EnumType(enumSymbol),
            BitsetSymbol bitsetSymbol => new BitsetType(bitsetSymbol),
            _ => throw new SemanticException(DiagnosticSeverity.Error, $"Cannot determine the type of symbol '{member.Member}'.", member.Span)
        };
    }

    private TypeBase AnalyzeIndex(IndexExpression index)
    {
        TypeBase operand = AnalyzeExpression(index.Index);
        
        if (!TypeSystem.IsIntegerType(operand))
            throw new SemanticException(DiagnosticSeverity.Error, $"The type '{TypeSystem.GetTypeName(operand)}' cannot be used in index.");

        TypeBase objectType = AnalyzeExpression(index.Object);
        if (objectType is not ArrayType type)
            throw new SemanticException(DiagnosticSeverity.Error, $"cannot index the type '{TypeSystem.GetTypeName(objectType)}' as its not an array.");
        
        index.ResolvedType = type.BaseType;
        
        return type.BaseType;
    }

    private TypeBase AnalyzeType(TypeExpression type) => type.Type;

    private TypeBase AnalyzeCast(CastExpression cast)
    {
        TypeBase operand = AnalyzeExpression(cast.Value);

        if (!TypeSystem.AreTypesCompatible(cast.Type, operand))
            throw new SemanticException(DiagnosticSeverity.Error, $"Cannot cast '{TypeSystem.GetTypeName(operand)}' to '{TypeSystem.GetTypeName(cast.Type)}'.");
        
        return cast.Type;
    }

    private TypeBase AnalyzeArrayLiteral(ArrayLiteralExpression arrayLiteral, TypeBase? expectedType = null)
    {
        if (arrayLiteral.Elements.Count == 0)
        {
            if (expectedType is ArrayType expectedArray)
                return expectedArray;

            throw new SemanticException(DiagnosticSeverity.Error, "Cannot infer the element type of an empty array literal.", arrayLiteral.Span);
        }

        TypeBase first = AnalyzeExpression(arrayLiteral.Elements[0]);

        for (int i = 1; i < arrayLiteral.Elements.Count; i++)
        {
            TypeBase current = AnalyzeExpression(arrayLiteral.Elements[i]);

            if (!TypeSystem.AreTypesCompatible(first, current))
                throw new SemanticException(DiagnosticSeverity.Error, "Array literal elements types don't match.", arrayLiteral.Span);
        }

        if (expectedType is ArrayType expected)
        {
            if (!TypeSystem.AreTypesCompatible(expected.BaseType, first))
                throw new SemanticException(DiagnosticSeverity.Error, "Array literal element type doesn't match the expected array type.", arrayLiteral.Span);

            return expected;
        }

        return new ArrayType(first);
    }

    private TypeBase AnalyzeStructLiteral(StructLiteralExpression structLiteral, TypeBase expectedType)
    {
        Scope previousScope = _currentScope;
        if (expectedType is not StructType structType)
            throw new SemanticException(DiagnosticSeverity.Error, $"'{TypeSystem.GetTypeName(expectedType)}' is not a struct.", structLiteral.Span);

        HashSet<string> members = [];
        foreach (ExpressionBase element in structLiteral.Elements)
        {
            if (element is AssignmentExpression { Object: IdentifierExpression identifier } assignment)
            {
                _currentScope = structType.Symbol.Scope;

                SymbolGroup? group = GetSymbolGroup(identifier.Name, true);
                if (group == null)
                {
                    _currentScope = previousScope;
                    throw new SemanticException(DiagnosticSeverity.Error, $"Invalid field '{identifier.Name}' on type {TypeSystem.GetTypeName(expectedType)}.");
                }
                _currentScope = previousScope;

                TypeBase field = group.Symbols.OfType<FieldSymbol>().First().Type;
                TypeBase value = AnalyzeExpression(assignment.Value, field);
                
                if (!TypeSystem.AreTypesCompatible(value, field))
                    throw new SemanticException(DiagnosticSeverity.Error, $"Cannot assign type '{TypeSystem.GetTypeName(value)}' to '{TypeSystem.GetTypeName(field)}'.");
                    
                if (!members.Add(identifier.Name))
                    throw new SemanticException(DiagnosticSeverity.Error, $"Struct field already declared",  element.Span);
                    
                continue;
            }

            throw new SemanticException(DiagnosticSeverity.Error, $"Invalid expression in struct literal.", element.Span);
        }

        List<string> missingFields = structType.Symbol.Scope._symbols.Keys.Where(e => !members.Contains(e)).ToList();
        if (missingFields.Count > 0)
            foreach (string missing in missingFields)
                throw new SemanticException(DiagnosticSeverity.Error, $"Missing struct literal field declaration '{missing}'", structLiteral.Span);
        
        return expectedType;
    }
    
    private TypeBase AnalyzeAssignment(AssignmentExpression assignment)
    {
        TypeBase targetType = AnalyzeExpression(assignment.Object);
        TypeBase valueType = AnalyzeExpression(assignment.Value);

        if (targetType == null || valueType == null)
            return null;

        if (assignment.Operator == AssignmentOperator.Swap)
        {
            if (!IsAssignable(assignment.Value) || !IsAssignable(assignment.Object))
                throw new SemanticException(DiagnosticSeverity.Error, "Expression is not swappable.", assignment.Span);

            if (!TypeSystem.AreTypesCompatible(targetType, valueType))
                throw new SemanticException(DiagnosticSeverity.Error, $"Cannot swap '{TypeSystem.GetTypeName(targetType)}' with '{TypeSystem.GetTypeName(valueType)}'.", assignment.Span);

            return targetType;
        }

        if (!IsAssignable(assignment.Object))
            throw new SemanticException(DiagnosticSeverity.Error, "Expression is not assignable.", assignment.Span);

        if (assignment.Operator == AssignmentOperator.Assign)
        {
            if (!TypeSystem.AreTypesCompatible(valueType, targetType))
                throw new SemanticException(DiagnosticSeverity.Error, $"Cannot assign '{TypeSystem.GetTypeName(valueType)}' to '{TypeSystem.GetTypeName(targetType)}'.", assignment.Span);

            return targetType;
        }

        AnalyzeCompoundAssignment(assignment.Operator, targetType, valueType, assignment.Span);

        return targetType;
    }
    
    private void AnalyzeCompoundAssignment(AssignmentOperator op, TypeBase targetType, TypeBase valueType, SourceSpan span)
    {
        switch (op)
        {
            case AssignmentOperator.AddAssign:
            case AssignmentOperator.SubtractAssign:
            case AssignmentOperator.MultiplyAssign:
            case AssignmentOperator.DivideAssign:
                if (!TypeSystem.IsNumericType(targetType) || !TypeSystem.IsNumericType(valueType))
                    throw new SemanticException(DiagnosticSeverity.Error, "Arithmetic assignment requires numeric operands.", span);
                break;
            case AssignmentOperator.ModuloAssign:
                if (!TypeSystem.IsIntegerType(targetType) || !TypeSystem.IsIntegerType(valueType))
                    throw new SemanticException(DiagnosticSeverity.Error, "Modulo assignment requires integer operands.", span);
                break;
            case AssignmentOperator.AndAssign:
            case AssignmentOperator.OrAssign:
            case AssignmentOperator.XorAssign:
                if (!TypeSystem.IsBitwiseCompatible(targetType, valueType))
                    throw new SemanticException(DiagnosticSeverity.Error, "Bitwise assignment requires compatible integer or bitset operands.", span);
                break;
            case AssignmentOperator.ShiftLeftAssign:
            case AssignmentOperator.ShiftRightAssign:
                if (!TypeSystem.IsIntegerType(targetType) || !TypeSystem.IsIntegerType(valueType))
                    throw new SemanticException(DiagnosticSeverity.Error, "Shift assignment requires integer operands.", span);
                break;
            default:
                throw new NotSupportedException($"Unsupported assignment operator: {op}");
        }

        if (!TypeSystem.AreTypesCompatible(valueType, targetType))
            throw new SemanticException(DiagnosticSeverity.Error, $"Cannot apply '{op}' to '{TypeSystem.GetTypeName(targetType)}' and '{TypeSystem.GetTypeName(valueType)}'.", span);
    }

    private TypeBase AnalyzeCall(CallExpression call)
    {
        if (call.ResolvedSymbol == null)
            return null;

        return ((FunctionSymbol)call.ResolvedSymbol).ReturnType;
    }

    private TypeBase AnalyzeBinary(BinaryExpression binary)
    {
        TypeBase leftType = AnalyzeExpression(binary.Left, null, binary.Span);
        TypeBase rightType = AnalyzeExpression(binary.Right, null, binary.Span);
        
        return binary.Operator switch
        {
            BinaryOperator.Add
                or BinaryOperator.Subtract
                or BinaryOperator.Multiply
                or BinaryOperator.Divide
                or BinaryOperator.Modulo
                => AnalyzeArithmetic(leftType, rightType, binary),
            BinaryOperator.BitwiseAnd
                or BinaryOperator.BitwiseOr
                or BinaryOperator.BitwiseXor
                => AnalyzeBitwise(leftType, rightType, binary),
            BinaryOperator.ShiftLeft
                or BinaryOperator.ShiftRight
                => AnalyzeShift(leftType, rightType, binary),
            BinaryOperator.LogicalAnd
                or BinaryOperator.LogicalOr
                or BinaryOperator.LogicalXor
                => AnalyzeLogical(leftType, rightType, binary),
            _ => throw new SemanticException(DiagnosticSeverity.Error, $"Unsupported binary operator '{binary.Operator}'", binary.Span)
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
            UnaryOperator.Increment 
                or UnaryOperator.Decrement 
            => AnalyzeIncrement(unary.Operand, unary),
            UnaryOperator.AddressOf => AnalyzeAddressOf(operand, unary),
            UnaryOperator.Dereference => AnalyzeDereference(operand, unary),
            _ => throw new SemanticException(DiagnosticSeverity.Error, $"Unsupported unary operator: {unary.Operator}", unary.Span)
        };
    }

    private TypeBase AnalyzeArithmetic(TypeBase leftType, TypeBase rightType, BinaryExpression expression)
    {
        if (!TypeSystem.IsNumericType(leftType) || !TypeSystem.IsNumericType(rightType))
            throw new SemanticException(DiagnosticSeverity.Error, "Arithmetic requires numeric operands.",  expression.Span);
        
        if (!TypeSystem.AreTypesCompatible(leftType, rightType))
            throw new SemanticException(DiagnosticSeverity.Error, "Incompatible numeric types.",  expression.Span);
        
        return _typeSystem.PromoteNumericTypes(leftType, rightType, expression);
    }

    private TypeBase AnalyzeComparison(ComparisonExpression comparison)
    {
        TypeBase leftType = AnalyzeExpression(comparison.Left, null, comparison.Span);
        TypeBase rightType = AnalyzeExpression(comparison.Right, null, comparison.Span);
        
        switch (comparison.Operator)
        {
            case ComparisonOperator.Equal:
            case ComparisonOperator.NotEqual:
                AnalyzeEquality(leftType, rightType, comparison);
                break;
            case ComparisonOperator.Greater:
            case ComparisonOperator.GreaterOrEqual:
            case ComparisonOperator.Less:
            case ComparisonOperator.LessOrEqual:
                AnalyzeOrdering(leftType, rightType, comparison);
                break;
            default:
                throw new SemanticException(DiagnosticSeverity.Error, $"Unknown operator '{comparison.Operator}'.", comparison.Span);
        }

        comparison.CommonType = _typeSystem.PromoteTypes(leftType, rightType);
        
        return new PrimitiveType(PrimitiveTypeKind.Boolean);
    }

    private void AnalyzeEquality(TypeBase leftType, TypeBase rightType, ExpressionBase expression)
    {
        if (!TypeSystem.AreTypesCompatible(leftType, rightType))
            throw new SemanticException(DiagnosticSeverity.Error, $"Types '{TypeSystem.GetTypeName(leftType)}' and '{TypeSystem.GetTypeName(rightType)}' are not compatible.", expression.Span);
    }

    private void AnalyzeOrdering(TypeBase leftType, TypeBase rightType, ExpressionBase expression)
    {
        if (!TypeSystem.IsNumericType(leftType) || !TypeSystem.IsNumericType(rightType))
            throw new SemanticException(DiagnosticSeverity.Error, "Ordering requires numeric operands.", expression.Span);
        
        _typeSystem.PromoteNumericTypes(leftType, rightType, expression);
    }

    private TypeBase AnalyzeBitwise(TypeBase leftType, TypeBase rightType, BinaryExpression expression)
    {
        if (!TypeSystem.IsIntegerType(leftType) || !TypeSystem.IsIntegerType(rightType))
            throw new SemanticException(DiagnosticSeverity.Error, "Bitwise operators require integer operands.", expression.Span);
        
        return _typeSystem.PromoteNumericTypes(leftType, rightType, expression);
    }

    private TypeBase AnalyzeShift(TypeBase leftType, TypeBase rightType, BinaryExpression expression)
    {
        if (!TypeSystem.IsIntegerType(leftType) || !TypeSystem.IsIntegerType(rightType))
            throw new SemanticException(DiagnosticSeverity.Error, "Bitwise operators require integer operands.", expression.Span);
        
        return leftType;
    }

    private TypeBase AnalyzeLogical(TypeBase leftType, TypeBase rightType, BinaryExpression expression)
    {
        if (!TypeSystem.IsBooleanType(leftType) ||  !TypeSystem.IsBooleanType(rightType))
            throw new SemanticException(DiagnosticSeverity.Error, $"Logical operation requires boolean operands.", expression.Span);
        
        return new PrimitiveType(PrimitiveTypeKind.Boolean);
    }

    private TypeBase AnalyzeNegate(TypeBase operand, UnaryExpression expression)
    {
        if (TypeSystem.IsIntegerType(operand))
            return operand;
        
        throw new SemanticException(DiagnosticSeverity.Error, $"'{expression.Operator}' requires numeric operands.", expression.Span);
    }

    private TypeBase AnalyzeNot(TypeBase operand, UnaryExpression expression)
    {
        if (TypeSystem.IsBooleanType(operand))
            return operand;
        
        throw new SemanticException(DiagnosticSeverity.Error,  $"'{expression.Operator}' requires boolean operands.", expression.Span);
    }

    private TypeBase AnalyzeBitwiseNot(TypeBase operand, UnaryExpression expression)
    {
        if (TypeSystem.IsIntegerType(operand) || TypeSystem.IsBitsetType(operand, out BitsetType bitsetType))
            return operand;
            
        throw new SemanticException(DiagnosticSeverity.Error, $"'{expression.Operator}' requires integer or bitset operand.", expression.Span);
    }

    private TypeBase AnalyzeIncrement(ExpressionBase operand, UnaryExpression expression)
    {
        if (!IsAssignable(operand))
            throw new SemanticException(DiagnosticSeverity.Error, $"Increment and decrement require an assignable operand.", expression.Span);
        
        TypeBase operandType = AnalyzeExpression(operand, null, operand.Span);
        PrimitiveTypeKind kind = TypeSystem.GetPrimitiveKind(operandType);
        
        if (!TypeSystem.IsNumericType(operandType))
            throw new SemanticException(DiagnosticSeverity.Error, $"Increment and decrement require a numeric operand.", expression.Span);

        return operandType;
    }

    private TypeBase AnalyzeAddressOf(TypeBase operand, UnaryExpression expression)
    {
        if (!IsAddressable(expression.Operand))
            throw new SemanticException(DiagnosticSeverity.Error, $"Cannot take the address of this expression", expression.Span);
        
        return new PointerType(operand);
    }

    private TypeBase AnalyzeDereference(TypeBase operand, UnaryExpression expression)
    {
        if (operand is not PointerType)
            throw new SemanticException(DiagnosticSeverity.Error, $"Cannot dereference a non-pointer type", expression.Span);

        return ResolveType(((PointerType)operand).BaseType);
    }
    
    #endregion
    
    #region Validation

    private void ValidateAst(ProgramNode program)
    {
        foreach (ModuleNode module in program.Modules)
        {
            ModuleSymbol symbol = _modules.GetModule(module.Name);
        
            _currentScope = symbol.Scope;            
            
            ValidateDeclarations(module.Declarations);
        }
    }

    private void ValidateDeclarations(List<AstNode> nodes)
    {
        foreach (AstNode node in nodes)
        {
            try
            {
                switch (node)
                {
                    case EntityDeclaration entityDecl:
                        ValidateModifiers(entityDecl.Modifiers, SymbolKind.Entity, entityDecl.Span);
                        ValidateInheritanceCycle(entityDecl);
                        break;
                    case StructDeclaration structDecl:
                        ValidateModifiers(structDecl.Modifiers, SymbolKind.Struct, structDecl.Span);
                        break;
                    case InterfaceDeclaration interfaceDecl:
                        ValidateModifiers(interfaceDecl.Modifiers, SymbolKind.Interface, interfaceDecl.Span);
                        break;
                    case BitsetDeclaration bitsetDecl:
                        ValidateModifiers(bitsetDecl.Modifiers, SymbolKind.Bitset, bitsetDecl.Span);
                        break;
                    case EnumDeclaration enumDecl:
                        ValidateModifiers(enumDecl.Modifiers, SymbolKind.Enum, enumDecl.Span);
                        break;
                    case FunctionDeclaration functionDecl:
                        ValidateModifiers(functionDecl.Modifiers, SymbolKind.Function, functionDecl.Span);
                        break;
                    case VariableDeclaration variableDecl:
                        ValidateModifiers(variableDecl.Modifiers, SymbolKind.Variable, variableDecl.Span);
                        break;
                }
            }
            catch (SemanticException e)
            {
                logger.Report(e.Severity, e.Message, e.Span ?? new SourceSpan(0, 0, 0, 0, logger.CurrentFile.Value));
            }
        }
    }
    
    private void ValidateInheritanceCycle(EntityDeclaration entityDecl)
    {
        EntitySymbol entity = GetSymbol<EntitySymbol>(entityDecl.Name);
        EntitySymbol currentBase = entity;

        HashSet<string> visited = [];
        while (currentBase.BaseEntity != null)
        {
            if (!visited.Add(currentBase.Name))
                throw new SemanticException(DiagnosticSeverity.Error, $"Inheritance cycle found!", currentBase.BaseEntity.Span);
            currentBase = currentBase.BaseEntity;
        }
    }
    
    private void ValidateStringConversion(TypeBase? type)
    {
        if (type == null)
            throw new InvalidOperationException("Expression has no resolved type.");

        if (TypeSystem.IsStringType(type))
            return;

        if (TypeSystem.IsNumericType(type))
            return;

        if (TypeSystem.IsBooleanType(type))
            return;

        if (TypeSystem.IsCharacterType(type))
            return;

        throw new SemanticException(DiagnosticSeverity.Error, $"Type '{type}' cannot be converted to string.");
    }

    private void ValidateModifiers(List<ModifierKind> modifiers, SymbolKind symbolKind, SourceSpan span)
    {
        HashSet<ModifierKind> visited = [];
        foreach (ModifierKind modifier in modifiers)
        {
            bool isAllowed = modifier switch
            {
                ModifierKind.Public
                    or ModifierKind.Private
                    or ModifierKind.Internal
                    or ModifierKind.Export
                    => symbolKind is SymbolKind.Entity 
                        or SymbolKind.Struct
                        or SymbolKind.Interface
                        or SymbolKind.Enum
                        or SymbolKind.Bitset
                        or SymbolKind.Function
                        or SymbolKind.Variable
                        or SymbolKind.Field,
                ModifierKind.Extern
                    or ModifierKind.Const
                    or ModifierKind.Readonly
                    or ModifierKind.Static
                    => symbolKind is SymbolKind.Function
                        or SymbolKind.Variable,
                ModifierKind.Generic
                    => symbolKind is SymbolKind.Entity
                        or SymbolKind.Struct
                        or SymbolKind.Interface
                        or SymbolKind.Function,
                ModifierKind.Volatile
                    => symbolKind is SymbolKind.Variable
                        or SymbolKind.Field
                        or SymbolKind.Parameter,
                _ => false
            };
            
            if (!visited.Add(modifier))
                throw new SemanticException(DiagnosticSeverity.Warning, $"Declaration contains multiple '{modifier.ToString().ToLower()}' modifiers.", span);
            
            if (!isAllowed)
                throw new SemanticException(DiagnosticSeverity.Warning, $"Declaration cannot contain the modifier '{modifier.ToString().ToLower()}'.", span);
        }
         
        foreach (var (first, second) in IncompatibleModifiers)
            if (visited.Contains(first) && visited.Contains(second))
                throw new SemanticException(DiagnosticSeverity.Warning, $"Modifiers '{first.ToString().ToLower()}' and '{second.ToString().ToLower()}' cannot be used together.", span);
    }
    
    #endregion

    #region Helpers

    private bool IsAssignable(ExpressionBase expression)
    {
        return expression switch
        {
            IdentifierExpression identifier => IsAssignableIdentifier(identifier),
            MemberExpression member => IsAssignableMember(member),
            IndexExpression index => IsAssignableIndex(index),
            UnaryExpression unary => IsAssignableUnary(unary),
            _ => false

        };
    }

    private bool IsAssignableIdentifier(IdentifierExpression expression)
    {
        SymbolGroup group = GetSymbolGroup(expression.Name, false);

        if (group == null)
            throw new SemanticException(DiagnosticSeverity.Error, $"Undefined identifier '{expression.Name}'.", expression.Span);

        SymbolBase symbol = group.Symbols.First();

        return symbol switch
        {
            VariableSymbol variableSymbol => IsModifiable(variableSymbol.Modifiers),
            FieldSymbol fieldSymbol => IsModifiable(fieldSymbol.Modifiers),
            ParameterSymbol parameterSymbol => true,
            _ => false
        };
    }

    private bool IsAssignableMember(MemberExpression member)
    {
        if (member.ResolvedSymbol == null)
            return false;
        
        return member.ResolvedSymbol.Symbols[0] switch
        {
            FieldSymbol field => !field.Modifiers.Contains(ModifierKind.Readonly) && !field.Modifiers.Contains(ModifierKind.Const),
            BitsetMemberSymbol bitsetMember => true,
            VariableSymbol variable => !variable.Modifiers.Contains(ModifierKind.Readonly) && !variable.Modifiers.Contains(ModifierKind.Const),
            _ => false
        };
    }
    
    private bool IsAssignableIndex(IndexExpression index)
    {
        TypeBase? targetType = AnalyzeExpression(index.Object, null, index.Object.Span);
        
        return ResolveType(targetType) is ArrayType;
    }
    
    private bool IsAssignableUnary(UnaryExpression unary)
    {
        return unary.Operator switch
        {
            UnaryOperator.Dereference => true,
            _ => false
        };
    }

    private bool IsModifiable(List<ModifierKind> expression) => !expression.Contains(ModifierKind.Const) && !expression.Contains(ModifierKind.Readonly);

    private bool IsAddressable(ExpressionBase expression)
    {
        return expression switch
        {
            IdentifierExpression identifier => identifier.ResolvedSymbol != null,
            MemberExpression member => member.ResolvedSymbol != null,
            IndexExpression index => IsAssignableIndex(index),
            UnaryExpression unary => unary.Operator == UnaryOperator.Dereference,
            _ => false
        };
    }
    
    private SymbolGroup? GetSymbolGroup(string name, bool local)
    {
        SymbolGroup? group;

        if (local)
            group = _currentScope.LookupLocal(name);
        else
            group = _currentScope.Lookup(name);

        if (group == null)
            group = _currentModule.GetSymbolGroupInImport(name);

        if (group == null && _currentModule != _globalModule)
            group = _globalModule.Scope.Lookup(name);

        return group;
    }
    
    private T GetSymbol<T>(string name, bool local = false)
    {
        SymbolGroup group = GetSymbolGroup(name, local);
        
        if (group == null)
            throw new  SemanticException(DiagnosticSeverity.Error, $"SymbolGroup '{name}' not found");
        
        T? symbol = group.Symbols.OfType<T>().FirstOrDefault();
        
        if (symbol == null)
            throw new  SemanticException(DiagnosticSeverity.Error, $"{typeof(T).Name} '{name}' not found");
        
        return symbol;
    }
    
    private Scope EnterNewScope(string name) => _currentScope = new Scope(_currentScope, name, logger);
    
    private void ExitScope() => _currentScope = _currentScope.Parent ?? throw new InvalidOperationException("Cannot exit root scope");
    
    #endregion

    #region Definitions

    private readonly (ModifierKind First, ModifierKind Second)[] IncompatibleModifiers =
    [
        (ModifierKind.Public, ModifierKind.Private),
        (ModifierKind.Public, ModifierKind.Internal),
        (ModifierKind.Private, ModifierKind.Internal),
        
        (ModifierKind.Export, ModifierKind.Private),
        (ModifierKind.Export, ModifierKind.Internal),
        (ModifierKind.Export, ModifierKind.Extern),

        (ModifierKind.Static, ModifierKind.Extern),
        (ModifierKind.Generic, ModifierKind.Extern),
        (ModifierKind.Generic, ModifierKind.Volatile),
        (ModifierKind.Const, ModifierKind.Readonly),
    ];

    #endregion
}