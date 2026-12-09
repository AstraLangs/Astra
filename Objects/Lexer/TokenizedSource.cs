using Astra.Objects.Compiler;

namespace Astra.Objects.Lexer;

public class TokenizedSource(SourceObject sourceObject, List<Token> tokens, HashSet<string> knownTypes)
{
    public SourceObject SourceObject = sourceObject;
    public List<Token> Tokens = tokens;
    public HashSet<string> KnownTypes = knownTypes;
}