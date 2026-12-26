using System.Diagnostics;
using System.Text;

namespace EzLAN;

public record ShellResult(int ExitCode, string Output, string Error);

public static class Shell
{
    // Runs any program with arguments (no shell, so no quoting problems).
    public static ShellResult Run(string file, params string[] args)
    {
        var psi = CreateStartInfo(file);
        foreach (var a in args) psi.ArgumentList.Add(a);
        return Execute(psi);
    }

    // Writes the script to a temp .ps1 file, runs it with Windows PowerShell, deletes the file.
    public static ShellResult RunPowerShell(string script)
    {
        string scriptFile = Path.Combine(Path.GetTempPath(), "ezlan_" + Guid.NewGuid().ToString("N") + ".ps1");
        File.WriteAllText(scriptFile, script, new UTF8Encoding(true));
        try
        {
            string exe = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
            var psi = CreateStartInfo(exe);
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
            psi.ArgumentList.Add("-NoProfile");
            psi.ArgumentList.Add("-NonInteractive");
            psi.ArgumentList.Add("-ExecutionPolicy");
            psi.ArgumentList.Add("Bypass");
            psi.ArgumentList.Add("-File");
            psi.ArgumentList.Add(scriptFile);
            return Execute(psi);
        }
        finally
        {
            try { File.Delete(scriptFile); } catch { }
        }
    }

    static ProcessStartInfo CreateStartInfo(string file)
    {
        return new ProcessStartInfo(file)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
    }

    static ShellResult Execute(ProcessStartInfo psi)
    {
        using var process = Process.Start(psi);
        var outTask = process.StandardOutput.ReadToEndAsync();
        var errTask = process.StandardError.ReadToEndAsync();

        if (!process.WaitForExit(120000))
        {
            try { process.Kill(true); } catch { }
            return new ShellResult(-1, "", "The command timed out.");
        }

        process.WaitForExit();
        return new ShellResult(process.ExitCode, outTask.Result, errTask.Result);
    }
}
