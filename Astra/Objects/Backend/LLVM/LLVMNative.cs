using System.Runtime.InteropServices;
using LLVMSharp.Interop;

internal static class LLVMNative
{
    private const string Library = "libLLVM";

    [DllImport(Library, EntryPoint = "LLVMGetInsertBlock", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    internal static extern LLVMBasicBlockRef GetInsertBlock(LLVMBuilderRef builder);

    [DllImport(Library, EntryPoint = "LLVMGetBasicBlockTerminator", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    internal static extern LLVMValueRef GetBasicBlockTerminator(LLVMBasicBlockRef block);
}