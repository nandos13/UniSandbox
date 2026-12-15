namespace UniSandbox
{
    internal sealed record ConfiguredEditor(
        UnityVersionLine Line, EditorInstall? Install, string SandboxFolder, bool IsPrimary);
}
