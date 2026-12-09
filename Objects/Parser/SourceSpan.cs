namespace Astra.Objects.Parser;

public class SourceSpan(int startLine, int startColumn, int endLine, int endColumn, string fileName)
{
    public int StartLine = startLine;
    public int StartColumn =  startColumn;
    
    public int EndLine = endLine;
    public int EndColumn = endColumn;
    
    public string FileName = fileName;
}