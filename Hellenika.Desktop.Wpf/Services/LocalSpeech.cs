using System.Globalization;
using System.Runtime.InteropServices;

namespace Hellenika.Desktop.Wpf.Services;

/// <summary>Uses only local Windows SAPI voices; no cloud speech service.</summary>
public sealed class LocalSpeech : IDisposable
{
    private object? _voice;
    public void Speak(string text,string language)
    {
        if(string.IsNullOrWhiteSpace(text))throw new InvalidOperationException("Δεν υπάρχει διαθέσιμο κείμενο προς εκφώνηση.");
        Stop();
        var type=Type.GetTypeFromProgID("SAPI.SpVoice")??throw new InvalidOperationException("Η υπηρεσία Windows SAPI δεν είναι διαθέσιμη.");
        _voice??=Activator.CreateInstance(type)??throw new InvalidOperationException("Δεν δημιουργήθηκε η υπηρεσία εκφώνησης.");
        dynamic voice=_voice;
        dynamic tokens=voice.GetVoices("","");
        object? chosen=null;
        try
        {
            int count=(int)tokens.Count;
            for(int i=0;i<count;i++)
            {
                dynamic token=tokens.Item(i);
                bool matches=false;
                try
                {
                    string codes=(string)token.GetAttribute("Language");
                    foreach(string code in codes.Split(';',StringSplitOptions.RemoveEmptyEntries))
                    {
                        if(!int.TryParse(code,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out int lcid))continue;
                        try{if(CultureInfo.GetCultureInfo(lcid).TwoLetterISOLanguageName==language){matches=true;break;}}
                        catch(CultureNotFoundException){}
                    }
                    if(matches){chosen=token;break;}
                }
                finally{if(!matches && Marshal.IsComObject(token))Marshal.ReleaseComObject(token);}
            }
            if(chosen==null)throw new InvalidOperationException("Δεν βρέθηκε εγκατεστημένη φωνή "+(language=="el"?"νέων ελληνικών":"αγγλικών")+" στα Windows.");
            voice.Voice=chosen;
            voice.Rate=0;
            voice.Speak(text,19); // asynchronous, purge previous queue, plain text (not XML)
        }
        finally
        {
            if(chosen!=null&&Marshal.IsComObject(chosen))Marshal.ReleaseComObject(chosen);
            if(Marshal.IsComObject(tokens))Marshal.ReleaseComObject(tokens);
        }
    }
    public void Stop()
    {
        if(_voice==null)return;
        try{dynamic voice=_voice;voice.Speak("",3);}catch(COMException){}
    }
    public void Dispose()
    {
        try{Stop();}finally
        {
            if(_voice!=null&&Marshal.IsComObject(_voice))Marshal.ReleaseComObject(_voice);
            _voice=null;
        }
    }
}
