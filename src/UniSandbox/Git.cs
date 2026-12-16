using System.ComponentModel;
using System.Diagnostics;

namespace UniSandbox
{
    internal static class Git
    {
        public static bool? IsIgnored(string folder)
        {
            ProcessStartInfo startInfo = new("git")
            {
                WorkingDirectory = folder,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            foreach (string argument in new[] { "check-ignore", "--quiet", "--", folder })
                startInfo.ArgumentList.Add(argument);

            try
            {
                using Process process = Process.Start(startInfo)!;
                process.StandardError.ReadToEnd();
                process.WaitForExit();
                return process.ExitCode switch
                {
                    0 => true,
                    1 => false,
                    _ => null,
                };
            }
            catch (Win32Exception)
            {
                return null;
            }
        }
    }
}
