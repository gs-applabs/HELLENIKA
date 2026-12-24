using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Hellenika.Linux;

/// <summary>System printers through CUPS. Arguments are passed as a list, never through a shell.</summary>
internal static class Printing
{
    internal static async Task<(string[] Printers, string Default)> Printers()
    {
        var (code, output, _) = await Run("lpstat", ["-e"]);
        var printers = code == 0 ? output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : [];
        // "system default destination: name"; the label is localized, the name follows the colon.
        var (found, standard, _) = await Run("lpstat", ["-d"]);
        var name = found == 0 && standard.LastIndexOf(':') is var at and >= 0 ? standard[(at + 1)..].Trim() : "";
        return (printers, printers.Contains(name) ? name : "");
    }

    /// <summary>"1-3,5" style ranges; empty means every page.</summary>
    internal static bool ValidRange(string range) =>
        range.Length == 0 || Regex.IsMatch(range, @"^[1-9]\d{0,4}(-[1-9]\d{0,4})?(,[1-9]\d{0,4}(-[1-9]\d{0,4})?)*$");

    /// <returns>The CUPS request id, or an empty string when it cannot be read.</returns>
    internal static async Task<string> Print(string printer, string media, bool landscape, int copies, string range, string file)
    {
        List<string> arguments = ["-d", printer, "-n", Math.Clamp(copies, 1, 99).ToString(System.Globalization.CultureInfo.InvariantCulture), "-o", "media=" + media];
        if (landscape) arguments.AddRange(["-o", "landscape"]);
        if (range.Length > 0) arguments.AddRange(["-o", "page-ranges=" + range]);
        arguments.AddRange(["--", file]);
        var (code, output, error) = await Run("lp", arguments);
        if (code != 0) throw new IOException(error.Trim().Length > 0 ? error.Trim() : "Η εντολή lp απέτυχε (" + code + ").");
        return Regex.Match(output, @"\S+-\d+\b").Value;
    }

    internal static async Task Cancel(string request)
    {
        var (code, _, error) = await Run("cancel", [request]);
        if (code != 0) throw new IOException(error.Trim().Length > 0 ? error.Trim() : "Η εργασία δεν ακυρώθηκε.");
    }

    private static async Task<(int Code, string Output, string Error)> Run(string command, IEnumerable<string> arguments)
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
