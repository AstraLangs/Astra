namespace Astra.Objects.Enums;

public enum EmitKind : byte
{
    Tokens,
    AST,
    Merged_AST,
    Validated_AST,
    IR,
    Bitcode,
    Assembly,
    Object,
    StaticLibrary,
    DynamicLibrary,
    Exe,
}