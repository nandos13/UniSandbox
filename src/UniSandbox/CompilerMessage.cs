namespace UniSandbox
{
    internal sealed record CompilerMessage(bool IsError, string? FilePath, string TextAfterPath);
}
