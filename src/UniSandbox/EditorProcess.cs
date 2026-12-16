using System.Diagnostics;
using System.Runtime.Versioning;

namespace UniSandbox
{
    internal static class EditorProcess
    {
        public static int RunBatchMode(EditorInstall install, string logPath, params string[] arguments)
        {
            // The editor's own output is read and dropped. Everything in it but an abort message is also in the log,
            // which the caller reports from.
            ProcessStartInfo startInfo = new(install.ExecutablePath)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            foreach (string argument in new[] { "-batchmode", "-nographics", "-quit", "-logFile", logPath })
                startInfo.ArgumentList.Add(argument);
            foreach (string argument in arguments) startInfo.ArgumentList.Add(argument);

            using Process process = Process.Start(startInfo)
                ?? throw new InvalidOperationException($"Couldn't start {install.ExecutablePath}.");
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            process.WaitForExit();
            return process.ExitCode;
        }

        [SupportedOSPlatform("linux")]
        public static bool TryLaunch(EditorInstall install, string logPath, out int exitCode, params string[] arguments)
        {
            // The editor gets its own session and no terminal, so that closing the terminal doesn't close it, and it
            // never holds the caller's output open. The editor sends its own output to the -logFile.
            ProcessStartInfo startInfo = new("/bin/sh") { UseShellExecute = false };
            string command = "exec setsid \"$0\" \"$@\" </dev/null >/dev/null 2>&1";
            foreach (string argument in new[] { "-c", command, install.ExecutablePath, "-logFile", logPath })
                startInfo.ArgumentList.Add(argument);
            foreach (string argument in arguments) startInfo.ArgumentList.Add(argument);

            using Process process = Process.Start(startInfo)
                ?? throw new InvalidOperationException($"Couldn't start {install.ExecutablePath}.");

            // A launch that fails, such as when setsid is missing, exits straight away.
            if (process.WaitForExit(TimeSpan.FromSeconds(2)))
            {
                exitCode = process.ExitCode;
                return false;
            }

            exitCode = 0;
            return true;
        }
    }
}
