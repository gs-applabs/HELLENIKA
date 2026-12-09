using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Hellenika.Desktop.Wpf;

// GearWin-style self-update: one explicit check, separate install and notes,
// bounded verified payload, normal installer consent. No corpus updates here.
internal sealed class ReleaseUpdateWindow : Window
{
    private const string Repo = "HELLENIKA";
    private const string Prefix = "HELLENIKA-";
    private const long Maximum = 4L * 1024 * 1024 * 1024;
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 2 * 1024 * 1024 };
    private static readonly SemaphoreSlim Operation = new(1, 1);
    private static readonly Version Current = typeof(ReleaseUpdateWindow).Assembly.GetName().Version ?? new Version(0,0,0,0);
    private static readonly string CurrentLabel = typeof(ReleaseUpdateWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? Current.ToString();
    private sealed record Offer(string Tag, string Page, string? Asset, string? Url, string? Sha256, long Size);
    private Offer? offer;
    private CancellationTokenSource? active;
    private bool closed;
    private readonly Button check = new() { Content = "Έλεγχος τώρα", MinWidth = 140 };
    private readonly Button install = new() { Content = "Λήψη και εγκατάσταση", MinWidth = 180, Visibility = Visibility.Collapsed };
    private readonly Button notes = new() { Content = "Τι νέο υπάρχει", MinWidth = 140, Visibility = Visibility.Collapsed };
    private readonly Button cancel = new() { Content = "Ακύρωση", Visibility = Visibility.Collapsed };
    private readonly ProgressBar bar = new() { Height = 6, Minimum = 0, Maximum = 100, Visibility = Visibility.Collapsed, Margin = new Thickness(0,8,0,8) };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,8,0,8) };
    static ReleaseUpdateWindow()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("GSAppLabs-ReaderUpdater");
        Http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
    }
    internal ReleaseUpdateWindow(Window owner)
    {
        Owner = owner; Title = "Έκδοση και ενημερώσεις"; Width = 620;
        SizeToContent = SizeToContent.Height; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = owner.Background; Foreground = owner.Foreground; ShowInTaskbar = false;
        var panel = new StackPanel { Margin = new Thickness(20) };
        panel.Children.Add(new TextBlock { Text = "Ενημερώσεις εφαρμογής", FontSize = 18, FontWeight = FontWeights.SemiBold });
        panel.Children.Add(new TextBlock { Text = "Τρέχουσα έκδοση: " + CurrentLabel, Margin = new Thickness(0,8,0,8) });
        var buttons = new WrapPanel();
        foreach (var b in new[] { check, install, notes, cancel })
        { b.Padding = new Thickness(12,6,12,6); b.Margin = new Thickness(0,0,8,6); buttons.Children.Add(b); }
        panel.Children.Add(buttons); panel.Children.Add(bar); panel.Children.Add(status);
        Content = panel; status.Text = "Έτοιμο για έλεγχο. Δεν γίνεται αυτόματη λήψη.";
        check.Click += async (_,_) => await Run(CheckAsync);
        install.Click += async (_,_) => await Run(InstallAsync);
        notes.Click += (_,_) => { if (offer != null) try { Process.Start(new ProcessStartInfo(offer.Page) { UseShellExecute = true })?.Dispose(); } catch (Exception ex) { status.Text = ex.Message; } };
        cancel.Click += (_,_) => active?.Cancel();
        Closed += (_,_) => { closed = true; active?.Cancel(); };
    }
    private void Refresh()
    {
        if (closed) return;
        bool busy = active != null;
        check.IsEnabled = !busy; install.IsEnabled = notes.IsEnabled = !busy;
        install.Visibility = offer?.Sha256 != null && offer.Url != null ? Visibility.Visible : Visibility.Collapsed;
        notes.Visibility = offer != null ? Visibility.Visible : Visibility.Collapsed;
        cancel.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        if (!busy) bar.Visibility = Visibility.Collapsed;
    }
    private async Task Run(Func<CancellationToken,Task> action)
    {
        if (active != null || closed) return;
        if (!Operation.Wait(0)) { status.Text = "Μια ενημέρωση εκτελείται ήδη."; return; }
        using var cts = new CancellationTokenSource();
        active = cts; Refresh();
        try { await action(cts.Token); }
        catch (OperationCanceledException) when (cts.IsCancellationRequested) { if (!closed) status.Text = "Ακυρώθηκε."; }
        catch (Exception ex) { if (!closed) status.Text = "Αποτυχία ενημέρωσης: " + ex.Message; }
        finally { active = null; Operation.Release(); Refresh(); }
    }
    private static void Unique(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Μη έγκυρα μεταδεδομένα.");
        var keys = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in e.EnumerateObject()) if (!keys.Add(p.Name)) throw new InvalidDataException("Διπλό πεδίο μεταδεδομένων.");
    }
    private static bool IsNewer(string tag, out Version version)
    {
        version = new Version(0,0,0,0);
        if (!Regex.IsMatch(tag, @"\Av?\d+\.\d+\.\d+(?:\.\d+)?\z", RegexOptions.CultureInvariant) ||
            !Version.TryParse(tag.TrimStart('v'), out var parsed)) return false;
        version = new Version(parsed.Major, parsed.Minor, Math.Max(0,parsed.Build), Math.Max(0,parsed.Revision));
        var current = new Version(Current.Major, Current.Minor, Math.Max(0,Current.Build), Math.Max(0,Current.Revision));
        return version > current || (version == current && CurrentLabel.Contains('-'));
    }
    private static string Page(string tag) => $"https://github.com/gs-applabs/{Repo}/releases/tag/{Uri.EscapeDataString(tag)}";
    private static bool AssetMatches(string name, string tag)
    {
        // Only a unique official production installer; CI fixtures never qualify.
        var v = Regex.Escape(tag.TrimStart('v'));
        var pattern = Prefix == "PGK-" ? @"\APGK-" + v + @"(?:-R\d+)?-Setup-x64\.exe\z" :
            @"\AHELLENIKA-" + v + @"-Setup\.exe\z";
        return Regex.IsMatch(name, pattern, RegexOptions.CultureInvariant);
    }
    private async Task CheckAsync(CancellationToken ct)
    {
        offer = null; Refresh(); status.Text = "Έλεγχος…";
        using var response = await Http.GetAsync($"https://api.github.com/repos/gs-applabs/{Repo}/releases/latest", ct);
        if (response.StatusCode == HttpStatusCode.NotFound) { if (!closed) status.Text = "Δεν υπάρχει προσβάσιμη δημοσιευμένη έκδοση. Τα δοκιμαστικά ή ιδιωτικά πακέτα δεν διανέμονται."; return; }
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(json); var root = doc.RootElement; Unique(root);
        if (root.GetProperty("draft").ValueKind != JsonValueKind.False || root.GetProperty("prerelease").ValueKind != JsonValueKind.False)
            throw new InvalidDataException("Δεν είναι σταθερή δημοσιευμένη έκδοση.");
        string tag = root.GetProperty("tag_name").GetString() ?? "";
        if (!Regex.IsMatch(tag, @"\Av?\d+\.\d+\.\d+(?:\.\d+)?\z")) throw new InvalidDataException("Μη έγκυρη έκδοση.");
        if (!IsNewer(tag, out _)) { if (!closed) status.Text = "Η εφαρμογή είναι ενημερωμένη."; return; }
        var items = root.GetProperty("assets");
        if (items.ValueKind != JsonValueKind.Array || items.GetArrayLength() > 200) throw new InvalidDataException("Μη έγκυρα πακέτα έκδοσης.");
        Offer? candidate = null;
        foreach (var a in items.EnumerateArray())
        {
            Unique(a); var name = a.GetProperty("name").GetString() ?? "";
            if (!AssetMatches(name,tag)) continue;
            if (candidate != null) throw new InvalidDataException("Πολλαπλοί installers.");
            var url = $"https://github.com/gs-applabs/{Repo}/releases/download/{Uri.EscapeDataString(tag)}/{Uri.EscapeDataString(name)}";
            if (a.GetProperty("browser_download_url").GetString() != url ||
                !a.GetProperty("size").TryGetInt64(out long size) || size <= 0 || size > Maximum) throw new InvalidDataException("Μη έγκυρο πακέτο.");
            var digest = a.TryGetProperty("digest",out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() : null;
            var hash = digest != null && Regex.IsMatch(digest,@"\Asha256:[0-9a-fA-F]{64}\z") ? digest[7..] : null;
            candidate = new Offer(tag,Page(tag),name,url,hash,size);
        }
        ct.ThrowIfCancellationRequested(); if (closed) return;
        offer = candidate ?? new Offer(tag,Page(tag),null,null,null,0);
        status.Text = "Νέα έκδοση: " + tag + (offer.Sha256 == null ? " — Δεν υπάρχει επαληθευμένος installer. Δείτε τις σημειώσεις έκδοσης." : "");
    }
    private static void RejectLinks(string path)
    {
        for (string? p = Path.GetFullPath(path); p != null; p = Path.GetDirectoryName(p))
            try { if ((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0) throw new IOException("Μη ασφαλής διαδρομή."); }
            catch (FileNotFoundException) {} catch (DirectoryNotFoundException) {}
    }
    private async Task InstallAsync(CancellationToken ct)
    {
        var chosen = offer;
        if (chosen?.Sha256 == null || chosen.Url == null || chosen.Asset == null || !IsNewer(chosen.Tag,out _)) return;
        using var identity = WindowsIdentity.GetCurrent();
        if (new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
            throw new InvalidOperationException("Εκτελέστε την εφαρμογή χωρίς δικαιώματα διαχειριστή για ασφαλή ενημέρωση.");
        if (MessageBox.Show(this,"Λήψη και εγκατάσταση της έκδοσης " + chosen.Tag + ";","Ενημέρωση",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GSAppLabs",Repo,"updates",Guid.NewGuid().ToString("N"));
        RejectLinks(folder); Directory.CreateDirectory(folder); RejectLinks(folder);
        string file = Path.Combine(folder,chosen.Asset); bool launched = false;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromMinutes(30));
        try
        {
            using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromMinutes(30) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("GSAppLabs-ReaderUpdater");
            Uri url = new(chosen.Url); HttpResponseMessage? response = null;
            try
            {
                for (int n=0;n<6;n++)
                {
                    if (url.Scheme != "https" || url.Port != 443 || url.UserInfo.Length != 0 ||
                        !(url.Host == "github.com" || url.Host == "release-assets.githubusercontent.com" || url.Host == "objects.githubusercontent.com"))
                        throw new InvalidDataException("Μη έμπιστη ανακατεύθυνση.");
                    response = await http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,deadline.Token);
                    if ((int)response.StatusCode is >= 300 and < 400)
                    { var next = response.Headers.Location ?? throw new InvalidDataException("Απουσία διεύθυνσης."); url = new Uri(url,next); response.Dispose(); response=null; continue; }
                    break;
                }
                if (response == null) throw new InvalidDataException("Πολλές ανακατευθύνσεις.");
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength is long length && length != chosen.Size) throw new InvalidDataException("Ασυμφωνία μεγέθους.");
                await using var input = await response.Content.ReadAsStreamAsync(deadline.Token);
                await using (var output = new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    byte[] buffer = new byte[65536]; long done=0; int n;
                    while ((n=await input.ReadAsync(buffer,deadline.Token))>0)
                    {
                        done+=n; if (done>chosen.Size) throw new InvalidDataException("Υπέρβαση μεγέθους.");
                        await output.WriteAsync(buffer.AsMemory(0,n),deadline.Token);
                        if (!closed) { bar.Visibility=Visibility.Visible; bar.Value=100.0*done/chosen.Size; status.Text=$"Λήψη… {bar.Value:0}%"; }
                    }
                    if (done!=chosen.Size) throw new InvalidDataException("Ελλιπής λήψη.");
                    output.Flush(true);
                }
            }
            finally { response?.Dispose(); }
            RejectLinks(file);
            using var locked = new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
            string actual = Convert.ToHexString(await SHA256.HashDataAsync(locked,deadline.Token));
            if (locked.Length!=chosen.Size || !actual.Equals(chosen.Sha256,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Αποτυχία SHA-256. Δεν εκτελέστηκε installer.");
            deadline.Token.ThrowIfCancellationRequested();
            using var process = Process.Start(new ProcessStartInfo(file) { UseShellExecute=false, WorkingDirectory=folder })
                ?? throw new IOException("Δεν ξεκίνησε ο installer.");
            launched=true; Application.Current.Shutdown();
        }
        finally { if (!launched) try { File.Delete(file); Directory.Delete(folder); } catch (IOException) {} catch (UnauthorizedAccessException) {} }
    }
}

public partial class MainWindow
{
    private void OpenReleaseUpdates(object sender,RoutedEventArgs e) => new ReleaseUpdateWindow(this).ShowDialog();
}
