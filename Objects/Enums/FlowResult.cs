namespace Astra.Objects.Enums;

[Flags]
public enum FlowResult : byte
{
    None = 0,
    Fallthrough = 1,
    Return = 2,
    Break = 4,
    Continue = 8
}