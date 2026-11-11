namespace Astra.Objects.Enums;

public enum EmitKind : byte
{
    Tokens,
    AST,
    Merged_AST,
    Validated_AST,
    IR,
    Assembly,
    Object,
    StaticLibrary,
    DynamicLibrary,
    Exe,
}