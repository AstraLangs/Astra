using Astra.Objects.Backend;
using Astra.Objects.Backend.LLVM;

namespace Astra.Objects.Interfaces;

public interface IBackend
{
    int Compile();
    int Optimize();
    BackendResult Emit();
}