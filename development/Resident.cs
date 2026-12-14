using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Reflection;
using Microsoft.Win32;

sealed class Resident {
    readonly string exe=Assembly.GetExecutingAssembly().Location;
    public bool Enabled,Swap,Paused,Installed,WindowsEnabled=true;
    public UiMessage Error;

    public static void Log(string message){
        try{
            var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Mari","SilverPalacePad");
            Directory.CreateDirectory(dir);
            var path=Path.Combine(dir,"startup.log");
            if(File.Exists(path)&&new FileInfo(path).Length>131072)File.Move(path,path+"."+DateTime.UtcNow.Ticks+".bak");
            File.AppendAllText(path,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+" "+message+Environment.NewLine,Encoding.UTF8);
        }catch(Exception){}
    }
    public Resident(bool automatic){
        try{
            Installed=PadStartup.Installed(exe);
            using(var pref=Registry.CurrentUser.OpenSubKey(PadStartup.Settings))
                Swap=pref!=null&&Object.Equals(pref.GetValue("Swap"),1);
            if(!Installed){Error=new UiMessage("自動起動はインストール後に設定できます。","Install the app to turn on automatic startup.");return;}
            using(var key=Registry.CurrentUser.OpenSubKey(PadStartup.State,true)){
                if(key==null||!Object.Equals(key.GetValue("Maintenance"),0))throw new InvalidDataException();
                var enabled=key.GetValue("Enabled");
                var paused=key.GetValue("Paused");
                if((!Object.Equals(enabled,1)&&!Object.Equals(enabled,0))||
                   (!Object.Equals(paused,1)&&!Object.Equals(paused,0)))throw new InvalidDataException();
                if(!automatic){
                    key.SetValue("ExitLogon","",RegistryValueKind.String);
                    key.SetValue("Attempts","",RegistryValueKind.String);
                }
                Enabled=(int)enabled==1;
                Paused=(int)paused==1;
            }
            Maintain();
        }catch(Exception){Error=new UiMessage("常駐設定を読み込めません。アプリを閉じて、セットアップをやり直してください。","Cannot read the startup settings. Close the app and run the installer again.");}
    }
    void Write(string name,bool value){
        using(var key=Registry.CurrentUser.OpenSubKey(PadStartup.State,true)){
            if(key==null||!Object.Equals(key.GetValue("Maintenance"),0))throw new InvalidDataException();
            key.SetValue(name,value?1:0,RegistryValueKind.DWord);
        }
    }
    public void SetSwap(bool value){
        using(var key=Registry.CurrentUser.CreateSubKey(PadStartup.Settings))key.SetValue("Swap",value?1:0,RegistryValueKind.DWord);
        Swap=value;
    }
    public void SetPause(bool value){
        if(Installed)Write("Paused",value);
        Paused=value;
        if(!value)Maintain();
    }
    public void SetEnabled(bool value){
        if(!Installed)throw new InvalidOperationException();
        Write("Enabled",value);
        Enabled=value;
        WindowsEnabled=PadStartup.WindowsAllows();
        if(!value||WindowsEnabled)Register(value);
        Error=new UiMessage();
    }
    void Register(bool value){
        using(var run=Registry.CurrentUser.CreateSubKey(PadStartup.Run)){
            if(PadStartup.UpdateRun(run,value,exe)==1)Log(value?Ui.Pick("自動起動を登録しました。","Enabled automatic startup."):Ui.Pick("自動起動の登録を解除しました。","Removed the startup entry."));
        }
    }
    public void Maintain(){
        try{
            if(!Installed||!Enabled||Paused||PadStartup.Busy())return;
            WindowsEnabled=PadStartup.WindowsAllows();
            if(WindowsEnabled&&PadStartup.CanStart(exe,false,false))Register(true);
        }catch(Exception){Error=new UiMessage("自動起動の登録を確認できません。Windows のスタートアップ設定を確認してください。","Cannot verify automatic startup. Check Startup apps in Windows Settings.");Log(Error);}
    }
    public void StopForSession(){
        if(!Installed||!Enabled)return;
        var stamp=PadStartup.LogonId();
        if(stamp=="")throw new InvalidOperationException();
        using(var key=Registry.CurrentUser.OpenSubKey(PadStartup.State,true)){
            if(key==null)throw new InvalidDataException();
            key.SetValue("ExitLogon",stamp,RegistryValueKind.String);
        }
    }
}
