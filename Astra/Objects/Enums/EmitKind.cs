namespace Astra.Objects.Enums;

public enum EmitKind : byte
{
    None = 0, //(only used for overrides)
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