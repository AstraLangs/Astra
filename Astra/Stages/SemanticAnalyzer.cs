using Astra.Objects.Parser;
using Astra.Objects.Parser.Statement.Declaration;
using Astra.Objects.Parser.Types;
using Astra.Objects.Semantic;

namespace Astra.Stages;

public class SemanticAnalyzer(ProgramNode mergedAst, ConsoleLogger logger)
{
    private SemanticResult _result;
    private SymbolTable _modules;
    
    private Scope _currentScope;

    public SemanticResult Analyze()
    {
        Collect(mergedAst);
        //ResolveTypes(mergedAst);
        
        return _result;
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
        
        List<ParameterSymbol> parameters = CollectParameters(functionDecl.Parameters);
        
        FunctionSymbol functionSymbol = new FunctionSymbol(functionDecl.Name, EnterScope(), functionDecl.ReturnType, parameters, functionDecl.Modifiers, functionDecl.Span);
        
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
        VariableSymbol variableSymbol = new VariableSymbol(variableDecl.Name, variableDecl.VariableType, variableDecl.Modifiers, variableDecl.Expression, variableDecl.Span);
        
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
    
    #region Helpers
    
    private Scope EnterScope() => _currentScope = new Scope(_currentScope, logger);
    
    private void ExitScope() => _currentScope = _currentScope.Parent ?? throw new InvalidOperationException("Cannot exit root scope");
    
    #endregion
}