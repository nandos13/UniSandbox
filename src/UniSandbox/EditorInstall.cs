namespace UniSandbox
{
    internal sealed record EditorInstall(
        UnityVersion Version, string Folder, string ExecutablePath, string DataFolder);
}
