using System.IO;
using System.Security.Cryptography;
namespace Hellenika.Desktop.Wpf.Services;

/// <summary>
/// The audited library files of this release (data/consolidated-manifest.json). The check finds damaged or
/// swapped files; it cannot protect against someone who can also replace the program itself.
/// </summary>
public static class DataIntegrity
{
    public const string CorpusSha256="478c90a6f13e10b156f32c3c810e0258c6a30d6ecf2b222128b9d3fba8f9961e";
    public const string ManuscriptASha256="7b58d559a92e18176a6b9fcebab94d430091ffdaef34c0b9626fda4e69099fd5";
#if HELLENIKA_PRODUCTION
    public const bool Enforced=true;
#else
    public const bool Enforced=false; // development builds use fixtures and other data
#endif
    public static bool Matches(Stream data,string expected)
    {
        if(data.CanSeek)data.Position=0;
        bool same=string.Equals(Convert.ToHexString(SHA256.HashData(data)),expected,StringComparison.OrdinalIgnoreCase);
        if(data.CanSeek)data.Position=0;
        return same;
    }
}
