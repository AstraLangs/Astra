using Astra.Objects.Parser;
using Astra.Objects.Parser.Statement.Declaration;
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
        
        CollectDeclarations(entityDecl.Body.Statements);
    }
    
    private void CollectStruct(StructDeclaration structDecl)
    {
        Scope parentScope = _currentScope;
        
        StructSymbol structSymbol = new StructSymbol(structDecl.Name, EnterScope(), structDecl.Modifiers, structDecl.Span);
        
        parentScope.Declare(structSymbol);
        
        CollectDeclarations(structDecl.Fields);
    }
    
    private void CollectEnum(EnumDeclaration enumDecl)
    {
        Scope parentScope = _currentScope;
        
        EnumSymbol enumSymbol = new EnumSymbol(enumDecl.Name, EnterScope(), enumDecl.Modifiers, enumDecl.Span);
        
        parentScope.Declare(enumSymbol);
        
        CollectEnumMembers(enumDecl.Values);
    }

    private void CollectEnumMembers(List<EnumMember> enumMembers)
    {
        foreach (EnumMember member in enumMembers)
        {
            EnumMemberSymbol enumMember = new EnumMemberSymbol(member.Name, member.Value, member);
        }
    }
    
    private void CollectInterface(InterfaceDeclaration interfaced)
    {
        Scope parentScope = _currentScope;
        
        InterfaceSymbol sinterface = new InterfaceSymbol(interfaced.Name, EnterScope(), interfaced.Modifiers, interfaced.Span);
        
        parentScope.Declare(sinterface);
        
        CollectDeclarations(interfaced.Fields);
    }
    
    #endregion
    
    #region Helpers
    
    private Scope EnterScope() => _currentScope = new Scope(_currentScope, logger);
    
    private Scope ExitScope() => _currentScope = _currentScope.Parent ?? throw new InvalidOperationException("Cannot exit root scope");
    
    #endregion
}