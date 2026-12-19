namespace UniSandbox
{
    internal sealed record SandboxReport(SandboxResult Result, int AssetsWithoutMeta, bool ToolFailed, TestRun? Tests);
}
