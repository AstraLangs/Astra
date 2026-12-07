using Astra.Objects.Parser;
using Astra.Objects.Semantic;
using Astra.Objects.Semantic.Symbols;
using LLVMSharp.Interop;

namespace Astra.Objects.Backend.LLVM;

public record LLVMModuleContext(
    ModuleNode Node,
    ModuleSymbol Symbol,
    LLVMModuleRef Module
);