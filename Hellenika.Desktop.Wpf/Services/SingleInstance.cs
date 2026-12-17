using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace Hellenika.Desktop.Wpf.Services;

/// <summary>One reader per Windows session: two processes would overwrite each other's notes.</summary>
public sealed class SingleInstance : IDisposable
{
    public const string DefaultName=@"Local\GSAppLabs.HELLENIKA.Reader.Preview15";
    private readonly Mutex _mutex;
    public bool IsFirst {get;}
    public SingleInstance(string name=DefaultName)
    {
        _mutex=new Mutex(false,name,out bool created);
        IsFirst=created;
    }
    /// <summary>Brings the window of the running reader to the front. False when none was found.</summary>
    public static bool ActivateRunning()
    {
        using var self=Process.GetCurrentProcess();
        foreach(var other in Process.GetProcessesByName(self.ProcessName))
            using(other)
            {
                if(other.Id==self.Id||other.SessionId!=self.SessionId)continue;
                var window=other.MainWindowHandle;
                if(window==IntPtr.Zero)continue;
                if(IsIconic(window))ShowWindowAsync(window,9);
                SetForegroundWindow(window);
                return true;
            }
        return false;
    }
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr window,int command);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    public void Dispose()=>_mutex.Dispose();
}
