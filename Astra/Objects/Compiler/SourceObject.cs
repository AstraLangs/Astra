namespace Astra.Objects.Compiler;

public class SourceObject(string filePath, SourceLanguage language)
{
    public string FilePath = filePath;
    public SourceLanguage Language =  language;
}

public enum SourceLanguage : byte
{
    A,
    ASharp
}