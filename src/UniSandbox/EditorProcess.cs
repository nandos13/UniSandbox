using System.Diagnostics;

namespace UniSandbox
{
    internal static class EditorProcess
    {
        public static int RunBatchMode(EditorInstall install, string logPath, params string[] arguments)
        {
            ProcessStartInfo startInfo = new(install.ExecutablePath) { UseShellExecute = false };
            foreach (string argument in new[] { "-batchmode", "-nographics", "-quit", "-logFile", logPath })
                startInfo.ArgumentList.Add(argument);
            foreach (string argument in arguments) startInfo.ArgumentList.Add(argument);

            using Process process = Process.Start(startInfo)
                ?? throw new InvalidOperationException($"Couldn't start {install.ExecutablePath}.");
            process.WaitForExit();
            return process.ExitCode;
        }
    }
}
