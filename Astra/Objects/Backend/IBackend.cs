namespace Astra.Objects.Backend;

public interface IBackend
{
    BackendInfo Info { get; }

    BackendResult Compile(BackendContext context);
}