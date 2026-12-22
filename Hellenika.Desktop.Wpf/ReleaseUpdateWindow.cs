using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Reflection.PortableExecutable;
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
    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 2 * 1024 * 1024 };
    private static readonly SemaphoreSlim Operation = new(1, 1);
    private static readonly Version Current = typeof(ReleaseUpdateWindow).Assembly.GetName().Version ?? new Version(0,0,0,0);
    private static readonly string CurrentLabel = typeof(ReleaseUpdateWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? Current.ToString();
    private sealed record Offer(string Tag, string Page, string? Asset, string? Url, string? Sha256, long Size);
    private Offer? offer;
    private CancellationTokenSource? active;
    private bool closed;
    private readonly Func<bool> saveReader;
    private readonly bool readOnlyPreview;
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
    internal ReleaseUpdateWindow(Window owner, Func<bool> saveReader,bool readOnlyPreview=false)
    {
        this.saveReader = saveReader;
        this.readOnlyPreview=readOnlyPreview;
        Owner = owner; Title = "Έκδοση και ενημερώσεις"; Width = 620;
        SizeToContent = SizeToContent.Height; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty,"ShellBrush");
        SetResourceReference(ForegroundProperty,"ForegroundBrush");
        ShowInTaskbar = false;
        MinWidth=360;MaxWidth=760;
        System.Windows.Automation.AutomationProperties.SetName(bar,"Πρόοδος ενημέρωσης");
        System.Windows.Automation.AutomationProperties.SetLiveSetting(status,System.Windows.Automation.AutomationLiveSetting.Polite);
        SourceInitialized+=(_,_)=>Services.ThemeManager.ApplyTitleBar(this);
        var panel = new StackPanel { Margin = new Thickness(20) };
        panel.Children.Add(new TextBlock { Text = "Ενημερώσεις εφαρμογής", FontSize = 18, FontWeight = FontWeights.SemiBold });
        panel.Children.Add(new TextBlock { Text = "Τρέχουσα έκδοση: " + CurrentLabel, Margin = new Thickness(0,8,0,8) });
        var buttons = new WrapPanel();
        foreach (var b in new[] { check, install, notes, cancel })
        { b.Padding = new Thickness(12,6,12,6); b.Margin = new Thickness(0,0,8,6); buttons.Children.Add(b); }
        panel.Children.Add(buttons); panel.Children.Add(bar); panel.Children.Add(status);
        var shell=new DockPanel();
        var close=new Button{Content="Κλείσιμο",IsCancel=true,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(12)};
        close.Click+=(_,_)=>Close();DockPanel.SetDock(close,Dock.Bottom);shell.Children.Add(close);
        shell.Children.Add(new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        MaxHeight=Math.Max(260,SystemParameters.WorkArea.Height-40);
        Content = shell;
        if(readOnlyPreview)
        {
            panel.Children.Insert(2,new TextBlock{Text="Απομονωμένο κανάλι 1.5 Preview",FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)});
            status.Text="Οι ενημερώσεις είναι απενεργοποιημένες σε αυτό το κανάλι. Η σταθερή εγκατάσταση και η βιβλιοθήκη παραμένουν ανέπαφες. Δεν γίνεται έλεγχος δικτύου, λήψη ή εγκατάσταση.";
            check.IsEnabled=false;install.IsEnabled=false;notes.IsEnabled=false;
        }
        else status.Text = "Έτοιμο για έλεγχο. Δεν γίνεται αυτόματη λήψη.";
        check.Click += async (_,_) => await Run(CheckAsync);
        install.Click += async (_,_) => await Run(InstallAsync);
        notes.Click += (_,_) => { if (offer != null) try { Process.Start(new ProcessStartInfo(offer.Page) { UseShellExecute = true })?.Dispose(); } catch (Exception ex) { status.Text = ex.Message; } };
        cancel.Click += (_,_) => active?.Cancel();
        Closed += (_,_) => { closed = true; active?.Cancel(); };
    }
    private void Refresh()
    {
        if (closed||readOnlyPreview) return;
        bool busy = active != null;
        check.IsEnabled = !busy; install.IsEnabled = notes.IsEnabled = !busy;
        install.Visibility = offer?.Sha256 != null && offer.Url != null ? Visibility.Visible : Visibility.Collapsed;
        notes.Visibility = offer != null ? Visibility.Visible : Visibility.Collapsed;
        cancel.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        if (!busy) bar.Visibility = Visibility.Collapsed;
    }
    private async Task Run(Func<CancellationToken,Task> action)
    {
        if (active != null || closed || readOnlyPreview) return;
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
        version = ReadStableVersion(tag);
        return IsNewer(version, Current, CurrentLabel.Contains('-'));
    }
    private static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(0,v.Build), Math.Max(0,v.Revision));
    private static bool IsNewer(Version version, Version installed, bool preview) =>
        Normalize(version) > Normalize(installed) || (Normalize(version) == Normalize(installed) && preview);
    private static Version ReadStableVersion(string tag)
    {
        if (!Regex.IsMatch(tag, @"\Av?\d{1,5}\.\d{1,5}\.\d{1,5}(?:\.\d{1,5})?\z", RegexOptions.CultureInvariant) ||
            !Version.TryParse(tag.TrimStart('v'), out var parsed))
            throw new InvalidDataException("Μη έγκυρη έκδοση.");
        return Normalize(parsed);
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
        var candidate = ParseRelease(json, Current, CurrentLabel.Contains('-'));
        ct.ThrowIfCancellationRequested(); if (closed) return;
        offer = candidate;
        status.Text = offer == null ? "Η εφαρμογή είναι ενημερωμένη." : "Νέα έκδοση: " + offer.Tag +
            (offer.Sha256 == null ? " — Δεν υπάρχει installer με καταγεγραμμένο SHA-256. Δείτε τις σημειώσεις έκδοσης." :
                " — Διατίθεται SHA-256 για έλεγχο ακεραιότητας. Δεν έχει πιστοποιηθεί ψηφιακή υπογραφή εκδότη.");
    }
    private static Offer? ParseRelease(string json, Version installed, bool preview)
    {
        using var doc = JsonDocument.Parse(json); var root = doc.RootElement; Unique(root);
        if (root.GetProperty("draft").ValueKind != JsonValueKind.False || root.GetProperty("prerelease").ValueKind != JsonValueKind.False)
            throw new InvalidDataException("Δεν είναι σταθερή δημοσιευμένη έκδοση.");
        string tag = root.GetProperty("tag_name").GetString() ?? "";
        if (!IsNewer(ReadStableVersion(tag), installed, preview)) return null;
        var items = root.GetProperty("assets");
        if (items.ValueKind != JsonValueKind.Array || items.GetArrayLength() > 200) throw new InvalidDataException("Μη έγκυρα πακέτα έκδοσης.");
        var fallback = new Offer(tag,Page(tag),null,null,null,0);
        Offer? candidate = null;
        bool invalid = false, seen = false;
        foreach (var a in items.EnumerateArray())
        {
            Unique(a); var name = a.GetProperty("name").GetString() ?? "";
            if (!AssetMatches(name,tag)) continue;
            if (seen) invalid = true;
            seen = true;
            var url = $"https://github.com/gs-applabs/{Repo}/releases/download/{Uri.EscapeDataString(tag)}/{Uri.EscapeDataString(name)}";
            if (a.GetProperty("browser_download_url").GetString() != url ||
                !a.GetProperty("size").TryGetInt64(out long size) || size <= 0 || size > Maximum) { invalid = true; continue; }
            var digest = a.TryGetProperty("digest",out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() : null;
            var hash = digest != null && Regex.IsMatch(digest,@"\Asha256:[0-9a-fA-F]{64}\z") ? digest[7..] : null;
            candidate = new Offer(tag,Page(tag),name,url,hash,size);
        }
        return invalid ? fallback : candidate ?? fallback;
    }

    // Existing Windows UI smoke invokes this deterministic gate. No network,
    // installer execution, production books or real reader profile is used.
    internal static void VerifyContract()
    {
        const string tag = "v99.1.2";
        string name = Prefix == "PGK-" ? "PGK-99.1.2-R123-Setup-x64.exe" : "HELLENIKA-99.1.2-Setup.exe";
        string url = $"https://github.com/gs-applabs/{Repo}/releases/download/{tag}/{name}";
        string hash = "sha256:" + new string('a',64);
        string Fixture(string asset, string address, string digest, bool duplicate = false, bool prerelease = false, string version = tag, long size = 1234L, bool draft = false) =>
            JsonSerializer.Serialize(new { draft, prerelease, tag_name = version, assets = Enumerable.Repeat(
                new { name = asset, browser_download_url = address, size, digest }, duplicate ? 2 : 1).ToArray() });
        var current = new Version(99,1,1);
        var valid = ParseRelease(Fixture(name,url,hash),current,false);
        if (valid?.Sha256 != hash[7..] || valid.Url != url) throw new InvalidDataException("Update contract: valid release rejected.");
        if (ParseRelease(Fixture(name,url,hash),new Version(99,1,2),false) != null ||
            ParseRelease(Fixture(name,url,hash),new Version(100,0,0),false) != null ||
            ParseRelease(Fixture(name,url,hash),new Version(99,1,2),true)?.Sha256 == null)
            throw new InvalidDataException("Update contract: incorrect version comparison.");
        foreach (var bad in new[] { Fixture(name,url,""), Fixture(name,url+"?x=1",hash), Fixture(name,url,hash,true),
            Fixture("CI-FIXTURE-"+name,url,hash), Fixture(name,url.Replace(tag,"v98.0.0"),hash),
            Fixture(name,url,hash,size:0), Fixture(name,url,hash,size:Maximum+1) })
        {
            var offer = ParseRelease(bad,current,false);
            if (offer == null || offer.Sha256 != null || offer.Page != Page(tag))
                throw new InvalidDataException("Update contract: unsafe installer admitted or official release fallback lost.");
        }
        foreach (var bad in new[] { Fixture(name,url,hash,prerelease:true), Fixture(name,url,hash,draft:true), Fixture(name,url,hash,version:"v99999999999.0.1"),
            Fixture(name,url,hash).Replace("\"draft\":false", "\"draft\":false,\"draft\":true") })
        {
            bool refused = false;
            try { ParseRelease(bad,current,false); } catch (InvalidDataException) { refused = true; }
            if (!refused) throw new InvalidDataException("Update contract: malformed release accepted.");
        }
    }

    // Independently exercise exactly the validation used before launching a download.
    // SHA-256 binds the bytes to the offered metadata, not to an authenticated publisher.
    internal static async Task VerifyInstallerPayloadAsync(Stream stream,long expectedSize,string expectedHash,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if(!stream.CanRead||!stream.CanSeek||expectedSize<=0||expectedSize>Maximum||
            expectedHash.Length!=64||!Regex.IsMatch(expectedHash,@"\A[0-9a-fA-F]{64}\z",RegexOptions.CultureInvariant)||
            stream.Length!=expectedSize)
            throw new InvalidDataException("Μη έγκυρο μέγεθος ή αποτύπωμα installer.");
        stream.Position=0;
        var actual=await SHA256.HashDataAsync(stream,token);
        if(!CryptographicOperations.FixedTimeEquals(actual,Convert.FromHexString(expectedHash))||stream.Length!=expectedSize)
            throw new InvalidDataException("Αποτυχία SHA-256. Δεν εκτελέστηκε installer.");
        token.ThrowIfCancellationRequested();
        stream.Position=0;
        try
        {
            using var image=new PEReader(stream,PEStreamOptions.LeaveOpen);
            // Official HELLENIKA installers use the existing native Inno Setup
            // bootstrapper. A managed application assembly is not that installer,
            // even when its PE executable characteristic is present.
            if(image.PEHeaders.PEHeader==null||image.PEHeaders.IsDll||image.PEHeaders.CorHeader!=null||
               (image.PEHeaders.CoffHeader.Characteristics&Characteristics.ExecutableImage)==0)
                throw new InvalidDataException("Το πακέτο δεν είναι εκτελέσιμο αρχείο Windows.");
        }
        catch(BadImageFormatException ex)
        {
            throw new InvalidDataException("Μη έγκυρη εκτελέσιμη εικόνα Windows.",ex);
        }
        token.ThrowIfCancellationRequested();
    }

    internal static bool IsTrustedDownloadUri(Uri url)=>
        url.IsAbsoluteUri&&url.Scheme=="https"&&url.Port==443&&url.UserInfo.Length==0&&
        (url.Host=="github.com"||url.Host=="release-assets.githubusercontent.com"||url.Host=="objects.githubusercontent.com");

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
        if (MessageBox.Show(this,"Λήψη και εγκατάσταση της έκδοσης " + chosen.Tag + ";\n\nΘα ελεγχθεί το SHA-256 του πακέτου από τα μεταδεδομένα του GitHub. Ο έλεγχος αυτός δεν πιστοποιεί ψηφιακή υπογραφή εκδότη.","Ενημέρωση",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GSAppLabs",Repo,"updates",Guid.NewGuid().ToString("N"));
        string file = Path.Combine(folder,chosen.Asset); bool launched = false,created = false;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromMinutes(30));
        try
        {
            RejectLinks(folder); Directory.CreateDirectory(folder); created=true; RejectLinks(folder);
            using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromMinutes(30) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("GSAppLabs-ReaderUpdater");
            Uri url = new(chosen.Url); HttpResponseMessage? response = null;
            try
            {
                for (int n=0;n<6;n++)
                {
                    if (!IsTrustedDownloadUri(url))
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
                RejectLinks(folder);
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
            await VerifyInstallerPayloadAsync(locked,chosen.Size,chosen.Sha256,deadline.Token);
            deadline.Token.ThrowIfCancellationRequested();
            // The updater never discards unsaved annotations or reading position.
            if (closed || !saveReader())
                throw new IOException("Δεν αποθηκεύτηκαν οι αλλαγές ανάγνωσης. Ο installer δεν ξεκίνησε.");
            deadline.Token.ThrowIfCancellationRequested();
            RejectLinks(file);
            using var process = Process.Start(new ProcessStartInfo(file) { UseShellExecute=false, WorkingDirectory=folder })
                ?? throw new IOException("Δεν ξεκίνησε ο installer.");
            launched=true; Application.Current.Shutdown();
        }
        finally { if (!launched&&created) try { RejectLinks(folder);RejectLinks(file);File.Delete(file); Directory.Delete(folder); } catch (IOException) {} catch (UnauthorizedAccessException) {} }
    }
}

