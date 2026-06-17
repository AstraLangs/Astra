using Astra.Objects.Expression;
using Astra.Objects.Statement.Declaration;
using Astra.Objects.Types;

namespace Astra.Objects;

public class Parameter(TypeBase type, string identifier, ExpressionBase expression = null)
{
    TypeBase type = type;
    string identifier = identifier;
    ExpressionBase? expression =  expression;
}