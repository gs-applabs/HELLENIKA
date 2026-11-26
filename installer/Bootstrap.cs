// Windows .NET Framework bootstrap. Installs only the three bounded, hashed
// embedded files; the actual installer is Inno Setup. No network or elevation.
using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Windows.Forms;
using System.Reflection;

internal static class Bootstrap
{
    private static readonly byte[] Magic=Encoding.ASCII.GetBytes("HELLENIKA-SETUP!");
    private const int FooterSize=136;
    private static string Quote(string arg)
    {
        var b=new StringBuilder("\"");int slashes=0;
        foreach(char ch in arg)
        {
            if(ch=='\\'){slashes++;continue;}
            if(ch=='"'){b.Append('\\',slashes*2+1);b.Append('"');}
            else {b.Append('\\',slashes);b.Append(ch);}
            slashes=0;
        }
        b.Append('\\',slashes*2);b.Append('"');return b.ToString();
    }
    private static void Extract(FileStream input,long count,byte[] expected,string output)
    {
        byte[] buffer=new byte[1024*1024];
        using(var target=new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        using(var hash=SHA256.Create())
        {
            while(count>0)
            {
                int read=input.Read(buffer,0,(int)Math.Min(count,buffer.Length));
                if(read<=0)throw new EndOfStreamException();
                target.Write(buffer,0,read);hash.TransformBlock(buffer,0,read,buffer,0);count-=read;
            }
            hash.TransformFinalBlock(new byte[0],0,0);
            if(!Equal(hash.Hash,expected))throw new InvalidDataException("Installer payload SHA-256 mismatch.");
        }
    }
    private static bool Equal(byte[] a,byte[] b)
    {
        if(a.Length!=b.Length)return false;
        int d=0;for(int i=0;i<a.Length;i++)d|=a[i]^b[i];return d==0;
    }
    [STAThread]
    public static int Main(string[] args)
    {
        string temp=null;
        bool silent=Array.Exists(args,a=>a.Equals("/SILENT",StringComparison.OrdinalIgnoreCase)||a.Equals("/VERYSILENT",StringComparison.OrdinalIgnoreCase));
        try
        {
            if(!Environment.Is64BitOperatingSystem)throw new InvalidOperationException("Windows x64 is required.");
            string self=Assembly.GetExecutingAssembly().Location;
            using(var file=new FileStream(self,FileMode.Open,FileAccess.Read,FileShare.Read))
            using(var reader=new BinaryReader(file,Encoding.ASCII,true))
            {
                if(file.Length<=FooterSize)throw new InvalidDataException("Installer has no payload.");
                file.Position=file.Length-FooterSize;
                long[] sizes={reader.ReadInt64(),reader.ReadInt64(),reader.ReadInt64()};
                byte[][] hashes={reader.ReadBytes(32),reader.ReadBytes(32),reader.ReadBytes(32)};
                if(!Equal(reader.ReadBytes(16),Magic))throw new InvalidDataException("Invalid installer trailer.");
                long total=0;
                foreach(long size in sizes)
                {if(size<=0||size>1024L*1024*1024)throw new InvalidDataException("Invalid payload size.");total=checked(total+size);}
                if(total>=file.Length-FooterSize)throw new InvalidDataException("Truncated installer.");
                temp=Path.Combine(Path.GetTempPath(),"HellenikaSetup-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(temp);Directory.CreateDirectory(Path.Combine(temp,"Data"));
                file.Position=file.Length-FooterSize-total;
                Extract(file,sizes[0],hashes[0],Path.Combine(temp,"Setup.exe"));
                Extract(file,sizes[1],hashes[1],Path.Combine(temp,"Data","hellenika-content.zip"));
                Extract(file,sizes[2],hashes[2],Path.Combine(temp,"Data","Manuscripts-Volume-A.pdf"));
            }
            string arguments=String.Join(" ",Array.ConvertAll(args,Quote));
            using(var process=Process.Start(new ProcessStartInfo(Path.Combine(temp,"Setup.exe"),arguments)
                {WorkingDirectory=temp,UseShellExecute=false}))
            {
                if(process==null)throw new InvalidOperationException("Setup did not start.");
                process.WaitForExit();return process.ExitCode;
            }
        }
        catch(Exception ex)
        {
            try{File.WriteAllText(Path.Combine(Path.GetTempPath(),"Hellenika-setup-error.txt"),ex.ToString());}catch{}
            if(!silent)MessageBox.Show(ex.Message,"HELLENIKA BETA Setup",MessageBoxButtons.OK,MessageBoxIcon.Error);
            return 1;
        }
        finally
        {
            if(temp!=null)try{Directory.Delete(temp,true);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}
