using System.Linq.Expressions;
using Astra.Objects.Compiler;
using Astra.Objects.Enums;
using Astra.Objects.Parser;
using Astra.Objects.Parser.Statement;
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
            catch (ResolvingException e)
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
            _ => throw new ResolvingException(DiagnosticSeverity.Error, "Symbol not found")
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
                        AnalyzeInterface();
                        break;
                    case FunctionDeclaration functionDecl:
                        AnalyzeFunction(functionDecl);
                        break;
                    case VariableDeclaration variableDecl:
                        AnalyzeVariable(variableDecl);
                        break;
                    case ExpressionStatement expressionStatement:
                        AnalyzeExpression(expressionStatement);
                        break;
                }
            }
            catch (ResolvingException e)
            {
                logger.Report(e.Severity, e.Message, new SourceSpan(0, 0, 0, 0, logger.CurrentFile.Value));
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

    private void AnalyzeInheritance(EntityDeclaration entityDecl)
    {
        if (entityDecl.Inherits.Count == 0) return;
        
        List<EntityType> baseEntities = [];
        HashSet<InterfaceSymbol> interfaces = [];
        
        foreach (TypeBase inherit in entityDecl.Inherits)
        {
            if (inherit == null)
                throw new ResolvingException(DiagnosticSeverity.Error, "Cannot inherit from null");
            Type type = inherit.GetType();
            
            if (type != typeof(EntityType) && type != typeof(InterfaceType))
                throw new ResolvingException(DiagnosticSeverity.Error, $"Cannot inherit from a {type.Name}");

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
                logger.Report(DiagnosticSeverity.Error, $"Cannot assign {actualType} to parameter '{parameter.Identifier}' of type {expectedType}.", parameter.Span);
        }
    }

    private void AnalyzeFields(List<AstNode> fields)
    {
        
    }
    
    #endregion
    
    #region Validation
    
    private void ValidateInheritanceCycle(EntityDeclaration entityDecl)
    {
        HashSet<EntityType> visited = [];
        
        
    }
    
    #endregion
    
    #region Helpers

    private SymbolGroup GetSymbolGroup(string name)
    {
        SymbolGroup? group = _currentScope.Lookup(name);
        
        if (group == null)
            throw new ResolvingException(DiagnosticSeverity.Error, "SymbolGroup not found");
        
        return group;
    }
    
    private T GetSymbol<T>(string name)
    {
        SymbolGroup group = GetSymbolGroup(name);
        T? symbol = group.Symbols.OfType<T>().FirstOrDefault();
        
        if (symbol == null)
            throw new  ResolvingException(DiagnosticSeverity.Error, $"{typeof(T)} not found");
        
        return symbol;
    }

    private bool AreTypesCompatible(TypeBase expectedType, TypeBase actualType)
    {
        if (expectedType == actualType)
            return true;
        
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