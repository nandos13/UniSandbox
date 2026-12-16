namespace UniSandbox
{
    internal static class SandboxLock
    {
        public static bool IsOpen(string sandboxFolder)
        {
            // The editor locks this file while the project is open, and leaves it behind when it exits, so only the
            // lock tells. On Linux the editor's lock is an exclusive flock, which .NET also takes for FileShare.None.
            string path = Path.Combine(sandboxFolder, "Temp", "UnityLockfile");
            try
            {
                using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.None);
                return false;
            }
            catch (FileNotFoundException)
            {
                return false;
            }
            catch (DirectoryNotFoundException)
            {
                return false;
            }
            catch (IOException)
            {
                return true;
            }
        }
    }
}
