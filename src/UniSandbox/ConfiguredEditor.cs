namespace UniSandbox
{
    internal sealed record ConfiguredEditor(
        UnityMajorMinor MajorMinor, EditorInstall? Install, string SandboxFolder, bool IsPrimary);
}
