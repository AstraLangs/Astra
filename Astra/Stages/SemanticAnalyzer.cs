using Astra.Objects.Compiler;
using Astra.Objects.Enums;
using Astra.Objects.Parser;
using Astra.Objects.Parser.Statement.Declaration;
using Astra.Objects.Parser.Types;
using Astra.Objects.Parser.Types.SemanticPhase;
using Astra.Objects.Semantic;

namespace Astra.Stages;

public class SemanticAnalyzer(ProgramNode mergedAst, ConsoleLogger logger)
{
    private SemanticResult _result;
    private SymbolTable _modules = new();

    private Scope _currentScope;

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
            ModuleSymbol moduleSymbol = new ModuleSymbol(module.Name, EnterScope());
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
        
        EntitySymbol entitySymbol = new EntitySymbol(entityDecl.Name, EnterScope(), entityDecl.Modifiers, entityDecl.Span);
        
        parentScope.Declare(entitySymbol);
        
        CollectTypeParameters(entityDecl.TypeParameters);
        CollectDeclarations(entityDecl.Body.Statements);
        
        ExitScope();
    }
    
    private void CollectStruct(StructDeclaration structDecl)
    {
        Scope parentScope = _currentScope;
        
        StructSymbol structSymbol = new StructSymbol(structDecl.Name, EnterScope(), structDecl.Modifiers, structDecl.Span);
        
        parentScope.Declare(structSymbol);
        
        CollectTypeParameters(structDecl.TypeParameters);
        CollectDeclarations(structDecl.Fields);
        
        ExitScope();
    }
    
    private void CollectInterface(InterfaceDeclaration interfaceDecl)
    {
        Scope parentScope = _currentScope;
        
        InterfaceSymbol interfaceSymbol = new InterfaceSymbol(interfaceDecl.Name, EnterScope(), interfaceDecl.Modifiers, interfaceDecl.Span);
        
        parentScope.Declare(interfaceSymbol);
        
        CollectTypeParameters(interfaceDecl.TypeParameters);
        CollectDeclarations(interfaceDecl.Fields);
        
        ExitScope();
    }
    
    private void CollectEnum(EnumDeclaration enumDecl)
    {
        Scope parentScope = _currentScope;
        
        EnumSymbol enumSymbol = new EnumSymbol(enumDecl.Name, EnterScope(), enumDecl.Modifiers, enumDecl.Span);
        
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
        
        BitsetSymbol bitsetSymbol = new BitsetSymbol(bitsetDecl.Name, EnterScope(), bitsetDecl.Modifiers, bitsetDecl.Span);
        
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
        Scope newScope = EnterScope();
        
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
            catch (ResolvingException e)
            {
                logger.Report(e.Severity, e.Message, new SourceSpan(0, 0, 0, 0, logger.CurrentFile.Value));
            }
        }
    }

    private void ResolveEntity(EntityDeclaration entityDecl)
    {
        SymbolGroup? group = _currentScope.Lookup(entityDecl.Name);
        
        EntitySymbol symbol = group?.Symbols.OfType<EntitySymbol>().FirstOrDefault() 
                              ?? throw new ResolvingException(DiagnosticSeverity.Error, "EntitySymbol not found");
        
        _currentScope = symbol.Scope;
        
        ResolveDeclarations(entityDecl.Body.Statements);
        
        ExitScope();
    }

    private void ResolveStruct(StructDeclaration structDecl)
    {
        SymbolGroup? group = _currentScope.Lookup(structDecl.Name);
        
        StructSymbol symbol = group?.Symbols.OfType<StructSymbol>().FirstOrDefault() 
                              ?? throw new ResolvingException(DiagnosticSeverity.Error, "StructSymbol not found");
        
        _currentScope = symbol.Scope;
        
        ResolveDeclarations(structDecl.Fields);
        
        ExitScope();
    }

    private void ResolveInterface(InterfaceDeclaration interfaceDecl)
    {
        SymbolGroup? group = _currentScope.Lookup(interfaceDecl.Name);
        
        InterfaceSymbol symbol = group?.Symbols.OfType<InterfaceSymbol>().FirstOrDefault() 
                                 ?? throw new ResolvingException(DiagnosticSeverity.Error, "InterfaceSymbol not found");
        
        _currentScope = symbol.Scope;
        
        ResolveDeclarations(interfaceDecl.Fields);
        
        ExitScope();
    }

    private void ResolveFunction(FunctionDeclaration functionDecl)
    {
        SymbolGroup? group = _currentScope.Lookup(functionDecl.Name);
        
        FunctionSymbol symbol = group?.Symbols.OfType<FunctionSymbol>().FirstOrDefault() 
                                ?? throw new ResolvingException(DiagnosticSeverity.Error, $"FunctionSymbol {functionDecl.Name} not found");
        
        TypeBase returnType = ResolveType(functionDecl.ReturnType);
        functionDecl.ReturnType = returnType;
        symbol.ReturnType = returnType;

        foreach (Parameter parameter in functionDecl.Parameters)
        {
            TypeBase parameterType = ResolveType(parameter.Type);
            parameter.Type = parameterType;
        }
        
        _currentScope = symbol.Scope;
        
        ResolveDeclarations(functionDecl.Body.Statements);
        
        ExitScope();
    }

    private void ResolveVariable(VariableDeclaration variableDecl)
    {
        SymbolGroup? group = _currentScope.Lookup(variableDecl.Name);
        
        VariableSymbol symbol = group?.Symbols.OfType<VariableSymbol>().FirstOrDefault() 
                                ?? throw new  ResolvingException(DiagnosticSeverity.Error, "VariableSymbol not found");
        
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
            default:
                return type;
        }
    }

    private TypeBase ResolveNamedType(NamedType namedType)
    {
        SymbolGroup? group = _currentScope.Lookup(namedType.Name);
        
        if (group == null)
            throw new ResolvingException(DiagnosticSeverity.Error, "NamedType not found");

        SymbolBase? symbol = group.Symbols.OfType<SymbolBase>().FirstOrDefault(s =>
            s is EntitySymbol or StructSymbol or EnumSymbol or BitsetSymbol);
        
        if (symbol == null)
            throw new ResolvingException(DiagnosticSeverity.Error, "Symbol not found");
        
        return symbol switch
        {
            EntitySymbol entitySymbol => new EntityType(entitySymbol),
            StructSymbol structSymbol => new StructType(structSymbol),
            EnumSymbol enumSymbol => new EnumType(enumSymbol),
            BitsetSymbol bitsetSymbol => new BitsetType(bitsetSymbol),
            _ => throw new ResolvingException(DiagnosticSeverity.Error, "Symbol not found")
        };
    }
    
    #endregion
    
    #region Analysis

    private void AnalyzeBodies(ProgramNode program)
    {
        
    }
    
    #endregion
    
    #region Helpers
    
    private Scope EnterScope() => _currentScope = new Scope(_currentScope, logger);
    
    private void ExitScope() => _currentScope = _currentScope.Parent ?? throw new InvalidOperationException("Cannot exit root scope");
    
    #endregion
}