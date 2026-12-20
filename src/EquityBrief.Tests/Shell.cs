using System.Diagnostics;
using System.Text;

namespace EquityBrief.Tests;

internal sealed record ShellResult(int ExitCode, string StandardOutput, string StandardError)
{
    internal string Output => StandardOutput + StandardError;
}

// Running the repository's own entry points, so the suite can assert what they
// do rather than what their source looks like.
internal static class Shell
{
    // The first bash on PATH that can read a file in this checkout.
    //
    // Not simply the first bash. On a Windows machine with the optional WSL
    // feature enabled, C:\Windows\System32\bash.exe is the WSL launcher, comes
    // first on PATH, and cannot open a Windows path: it answers with an
    // advertisement for installing a distribution and exit 1. The suite then
    // reports four red tests about the wrappers on a machine where the wrappers
    // are fine, which is a red that says nothing about the build.
    //
    // Chosen by the property rather than by the path, matching tools/run-bash.ps1.
    internal static string? Bash()
    {
        var probe = Path.Combine(Repository.Root, "tools", "run-bash.ps1").Replace('\\', '/');

        foreach (var candidate in BashCandidates())
        {
            try
            {
                if (Run(candidate, ["-c", $"test -f '{probe}'"]).ExitCode == 0)
                {
                    return candidate;
                }
            }
            catch (Exception)
            {
                // A candidate that cannot be started is a candidate that cannot
                // run the script, which is the same answer.
            }
        }

        return null;
    }

    // pwsh on the hosted runners; powershell.exe is what a Windows machine has by
    // default. Either can run a .ps1, and the wrapper has to work under both.
    internal static string? PowerShellHost() => Locate("pwsh") ?? Locate("powershell");

    // Every bash on PATH, then the ones beside git.
    //
    // A default Git for Windows install puts git.exe in cmd\ and bash.exe in
    // bin\, and only cmd\ goes on PATH, so a working bash is present and
    // unreachable by name while the WSL launcher is reachable by name and does
    // not work. Mirrors tools/run-bash.ps1, which solves the same problem for
    // the operator running the documented commands.
    static IEnumerable<string> BashCandidates()
    {
        foreach (var onPath in LocateAll("bash"))
        {
            yield return onPath;
        }

        var root = Path.GetDirectoryName(Path.GetDirectoryName(Locate("git")));

        if (root is null)
        {
            yield break;
        }

        foreach (var relative in new[] { Path.Combine("bin", "bash.exe"), Path.Combine("usr", "bin", "bash.exe") })
        {
            var beside = Path.Combine(root, relative);

            if (File.Exists(beside))
            {
                yield return beside;
            }
        }
    }

    internal static string? Locate(string name) => LocateAll(name).FirstOrDefault();

    internal static IEnumerable<string> LocateAll(string name)
    {
        var extensions = OperatingSystem.IsWindows()
            ? new[] { ".exe", ".cmd", string.Empty }
            : new[] { string.Empty };

        foreach (var directory in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
                     .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var extension in extensions)
            {
                var candidate = Path.Combine(directory.Trim('"'), name + extension);

                if (File.Exists(candidate))
                {
                    yield return candidate;
                }
            }
        }
    }

    // The words of the one failure this machine shows now and then and a git lock a killed process leaves,
    // which are faults of the machine and not of what a test runs.
    static readonly System.Text.RegularExpressions.Regex Transient = new(
        "unable to write|Permission denied|failed to insert into database|index\\.lock",
        System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    // A command run again, up to the attempts given half a second apart and growing, while it fails with
    // those words, and returned at once on success or on any other failure, so a gate's suite does not fail
    // on a refused object write that a second try succeeds at.
    internal static ShellResult RunRetrying(
        string executable,
        IReadOnlyList<string> arguments,
        string? workingDirectory = null,
        IReadOnlyDictionary<string, string>? environment = null,
        int attempts = 6)
    {
        var result = Run(executable, arguments, workingDirectory, environment);

        for (var attempt = 1; attempt < attempts && result.ExitCode != 0 && Transient.IsMatch(result.StandardError); attempt++)
        {
            Thread.Sleep(TimeSpan.FromMilliseconds(500 * attempt));
            result = Run(executable, arguments, workingDirectory, environment);
        }

        return result;
    }

    // The output is read in the encoding given, where a caller compares it byte for byte with a file the repository
    // holds: left to the platform it is the console's code page on Windows, which reads a UTF-8 character as two.
    internal static ShellResult Run(
        string executable,
        IReadOnlyList<string> arguments,
        string? workingDirectory = null,
        IReadOnlyDictionary<string, string>? environment = null,
        Encoding? output = null)
    {
        var start = new ProcessStartInfo(executable)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = workingDirectory ?? Repository.Root,
            StandardOutputEncoding = output,
        };

        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        // A build's worker left running holds this child's output open, so the suite waited on a program that had ended.
        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";

        foreach (var (key, value) in environment ?? new Dictionary<string, string>())
        {
            start.Environment[key] = value;
        }

        using var process = Process.Start(start)
            ?? throw new InvalidOperationException($"Could not start {executable}.");

        // Both streams are read at once, not one to completion and then the
        // other.
        //
        // The obligation carried out of 0.7. Reading standard output to the end
        // first blocks until the child closes it, while the child blocks writing
        // to an error pipe whose buffer is full, and neither moves again. It is
        // latent at the output sizes the suite's children produce today and it
        // is not latent in what this repository is for: `tools/nightly` will run
        // a child whose diagnostics can fill a pipe, and the deadlock would look
        // like a night that hung rather than a night that failed.
        var standardOutput = process.StandardOutput.ReadToEndAsync();
        var standardError = process.StandardError.ReadToEndAsync();

        Task.WaitAll(standardOutput, standardError);
        process.WaitForExit();

        return new ShellResult(process.ExitCode, standardOutput.Result, standardError.Result);
    }
}
