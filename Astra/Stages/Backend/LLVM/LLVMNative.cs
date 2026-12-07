using System.Runtime.InteropServices;
using LLVMSharp.Interop;

namespace Astra.Stages.Backend.LLVM;

internal static class LLVMNative
{
    private const string Library = "libLLVM";

    [DllImport(Library, EntryPoint = "LLVMGetInsertBlock", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    internal static extern LLVMBasicBlockRef GetInsertBlock(LLVMBuilderRef builder);

    [DllImport(Library, EntryPoint = "LLVMGetBasicBlockTerminator", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    internal static extern LLVMValueRef GetBasicBlockTerminator(LLVMBasicBlockRef block);
    
    
    [DllImport(Library, EntryPoint = "LLVMGetBufferStart", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    internal static extern IntPtr GetBufferStart(LLVMMemoryBufferRef buffer);

    [DllImport(Library, EntryPoint = "LLVMGetBufferSize", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    internal static extern nuint GetBufferSize(LLVMMemoryBufferRef buffer);

    [DllImport(Library, EntryPoint = "LLVMDisposeMemoryBuffer", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    internal static extern void DisposeMemoryBuffer(LLVMMemoryBufferRef buffer);


    [DllImport(Library, EntryPoint = "LLVMWriteBitcodeToMemoryBuffer", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    internal static extern LLVMMemoryBufferRef WriteBitcodeToMemoryBuffer(LLVMModuleRef module);


    [DllImport(Library, EntryPoint = "LLVMTargetMachineEmitToMemoryBuffer", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    internal static extern int TargetMachineEmitToMemoryBuffer(LLVMTargetMachineRef targetMachine, LLVMModuleRef module, LLVMCodeGenFileType codeGenFileType, out IntPtr errorMessage, out LLVMMemoryBufferRef outputBuffer);


    [DllImport(Library, EntryPoint = "LLVMDisposeMessage", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    internal static extern void DisposeMessage(IntPtr message);

    #region Helpers

    internal static byte[] GetBufferBytes(LLVMMemoryBufferRef buffer)
    {
        try
        {
            nuint size = GetBufferSize(buffer);

            if (size > int.MaxValue)
                throw new InvalidOperationException("LLVM buffer exceeds maximum managed array size.");

            byte[] data = new byte[(int)size];

            Marshal.Copy(GetBufferStart(buffer), data, 0, data.Length);

            return data;
        }
        finally
        {
            DisposeMemoryBuffer(buffer);
        }
    }

    #endregion
}