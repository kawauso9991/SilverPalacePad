using System;
using System.Globalization;
using Microsoft.Win32;

// Language is a presentation setting. Product identity, paths and registry IDs never depend on it.
static class Ui {
    public static bool English;
    static Ui(){English=Resolve(null,CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);}
    public static bool Resolve(string saved,string culture){
        if(saved=="en"||saved=="ja")return saved=="en";
        return !String.Equals(culture,"ja",StringComparison.OrdinalIgnoreCase);
    }
    public static void Load(string keyName){
        string language=null;
        try{
            using(var key=Registry.CurrentUser.OpenSubKey(keyName))
                if(key!=null&&key.GetValueKind("Language")==RegistryValueKind.String)
                    language=key.GetValue("Language") as string;
        }catch(Exception){/* No saved choice or unavailable profile. Use the Windows UI language. */}
        English=Resolve(language,CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
    }
    public static void Save(string keyName,bool english){
        using(var key=Registry.CurrentUser.OpenSubKey(keyName,true)){
            if(key==null||!Object.Equals(key.GetValue("Maintenance"),0))throw new InvalidOperationException();
            key.SetValue("Language",english?"en":"ja",RegistryValueKind.String);
        }
    }
    public static string Pick(string ja,string en){return English?en:ja;}
    public static string Title {get{return Pick("白銀の城 コントローラー変換","Silver Palace Controller Converter");}}
}

// Keep both translations of a cached message so a language change never needs to
// restart the input thread, disconnect a device or run driver setup a second time.
struct UiMessage {
    readonly string ja,en;
    public UiMessage(string japanese,string english){ja=japanese;en=english;}
    public string Value {get{return Ui.Pick(ja,en)??"";}}
    public bool IsEmpty {get{return String.IsNullOrEmpty(ja)&&String.IsNullOrEmpty(en);}}
    public static implicit operator string(UiMessage message){return message.Value;}
}
