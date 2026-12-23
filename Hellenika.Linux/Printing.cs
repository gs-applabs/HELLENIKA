using System.Diagnostics;

namespace Hellenika.Linux;

/// <summary>System printers through CUPS. Arguments are passed as a list, never through a shell.</summary>
internal static class Printing
{
    internal static async Task<string[]> Printers()
    {
        var (code, output, _) = await Run("lpstat", ["-e"]);
        return code == 0 ? output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : [];
    }

    internal static async Task<string> Print(string printer, string media, string file)
    {
        var (code, output, error) = await Run("lp", ["-d", printer, "-o", "media=" + media, "-o", "fit-to-page", "--", file]);
        if (code != 0) throw new IOException(error.Trim().Length > 0 ? error.Trim() : "Η εντολή lp απέτυχε (" + code + ").");
        return output.Trim();
    }

    private static async Task<(int Code, string Output, string Error)> Run(string command, string[] arguments)
    {
        var start = new ProcessStartInfo(command) { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        try
        {
            using var process = Process.Start(start) ?? throw new IOException("Δεν ξεκίνησε το " + command);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var error = process.StandardError.ReadToEndAsync(timeout.Token);
            try { await process.WaitForExitAsync(timeout.Token); }
            catch (OperationCanceledException) { process.Kill(true); throw new IOException("Το " + command + " δεν απάντησε σε 30 δευτερόλεπτα."); }
            return (process.ExitCode, await output, await error);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            throw new IOException("Δεν βρέθηκε το σύστημα εκτύπωσης CUPS (εντολή " + command + ").");
        }
    }
}
