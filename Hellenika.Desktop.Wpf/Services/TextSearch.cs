using System.Globalization;
namespace Hellenika.Desktop.Wpf.Services;

/// <summary>Finds text ignoring capitals, breathings and accents, and says how long the match is.</summary>
public static class TextSearch
{
    private static readonly CompareInfo Greek=CultureInfo.GetCultureInfo("el-GR").CompareInfo;
    public static int Find(string? text,string needle,int start,out int length)
    {
        length=0;
        if(string.IsNullOrEmpty(text)||string.IsNullOrEmpty(needle)||start<0||start>=text.Length)return -1;
        int at=Greek.IndexOf(text.AsSpan(start),needle,CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace,out length);
        return at<0?-1:start+at;
    }
}
