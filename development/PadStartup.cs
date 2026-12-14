using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32;

// Kept identical in SilverPalacePad and the optional GPTSoftUpdater watchdog.
static class PadStartup {
    public const string Product="白銀の城 コントローラー変換";
    public const string Name="MariSilverPalacePad";
    public const string Settings=@"Software\Mari\SilverPalacePad";
    public const string State=Settings+@"\Resident";
    public const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string Uninstall=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Mari.SilverPalacePad_is1";
    public const string Instance=@"Local\Mari.SilverPalacePad";
    public const string SetupMutex=Instance+".Setup";

    // TOKEN_STATISTICS.AuthenticationId identifies the interactive logon even
    // when Windows reuses its numeric session ID. Never store a handle.
    [DllImport("advapi32.dll",SetLastError=true)]
    static extern bool GetTokenInformation(IntPtr token,int infoClass,[Out] byte[] bytes,int capacity,out int needed);
    public static string LogonId(){
        try{
            using(var current=WindowsIdentity.GetCurrent()){
                var buffer=new byte[128];
                int length;
                if(GetTokenInformation(current.Token,10,buffer,buffer.Length,out length)&&length>=16)
                    return BitConverter.ToUInt64(buffer,8).ToString("X16",CultureInfo.InvariantCulture);
            }
        }catch(Exception){}
        return "";
    }
    static bool Stamp(string value){
        ulong id;
        return value!=null&&value.Length==16&&UInt64.TryParse(value,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out id);
    }
    public static bool Eligible(object enabled,object maintenance,object paused,object stopped,string logon,bool allowed){
        return allowed&&Object.Equals(enabled,1)&&Object.Equals(maintenance,0)&&Object.Equals(paused,0)
            &&Stamp(logon)&&(Object.Equals(stopped,"")||Stamp(stopped as string))&&!String.Equals(stopped as string,logon,StringComparison.OrdinalIgnoreCase);
    }
    public static bool Approved(object value){
        if(value==null)return true;
        byte[] flag=value as byte[];
        return flag!=null&&flag.Length>=4&&(flag[0]==2||flag[0]==6);
    }
    public static bool WindowsAllows(){
        try{
            foreach(var hive in new[]{Registry.CurrentUser,Registry.LocalMachine})
            foreach(string sub in new[]{"Run","Run32"})
            using(var approval=hive.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\"+sub)){
                if(approval!=null&&!Approved(approval.GetValue(Name)))return false;
            }
            return true;
        }catch(Exception){return false;}
    }

    public static bool Matches(string exe,string folder,string product,string publisher,string installed,string actual){
        Version version;
        return !String.IsNullOrEmpty(folder)&&!String.IsNullOrEmpty(exe)&&String.Equals(Path.GetFileName(exe),"SilverPalacePad.exe",StringComparison.OrdinalIgnoreCase)
            &&String.Equals(Path.GetDirectoryName(exe),folder.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)
            &&product==Product&&publisher=="Mari"&&installed==actual&&Version.TryParse(actual,out version)&&version>=new Version(1,1,0);
    }
    public static bool Installed(string exe){
        if(!File.Exists(exe))return false;
        using(var key=Registry.CurrentUser.OpenSubKey(Uninstall)){
            if(key==null)return false;
            var info=FileVersionInfo.GetVersionInfo(exe);
            return info.CompanyName=="Mari"&&info.ProductName==Product&&
                Matches(exe,key.GetValue("InstallLocation") as string,key.GetValue("DisplayName") as string,
                    key.GetValue("Publisher") as string,key.GetValue("DisplayVersion") as string,info.ProductVersion);
        }
    }
    public static bool Busy(){
        try{using(var m=System.Threading.Mutex.OpenExisting(SetupMutex))return true;}
        catch(System.Threading.WaitHandleCannotBeOpenedException){return false;}
        catch(Exception){return true;}
    }
    // At most three automatic recoveries in a rolling hour, at least five minutes apart.
    public static bool Reserve(string previous,DateTime now,out string next){
        next=null;
        if(previous==null||previous.Length>90)return false;
        var recent=new List<string>();
        if(previous.Length>0)foreach(string text in previous.Split(',')){
            long ticks;
            if(!Int64.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out ticks)||ticks>now.Ticks)return false;
            long age=now.Ticks-ticks;
            if(age<TimeSpan.FromMinutes(5).Ticks)return false;
            if(age<TimeSpan.FromHours(1).Ticks)recent.Add(text);
        }
        if(recent.Count>=3)return false;
        recent.Add(now.Ticks.ToString(CultureInfo.InvariantCulture));
        next=String.Join(",",recent);
        return true;
    }
    public static bool CanStart(string exe,bool watch,bool reserve){
        try{
            if(Busy()||!Installed(exe))return false;
            using(var key=Registry.CurrentUser.OpenSubKey(State,reserve)){
                if(key==null||!Eligible(key.GetValue("Enabled"),key.GetValue("Maintenance"),key.GetValue("Paused"),
                    key.GetValue("ExitLogon"),LogonId(),WindowsAllows()))return false;
                if(!watch)return true;
                string next;
                if(!Reserve(key.GetValue("Attempts") as string,DateTime.UtcNow,out next))return false;
                if(reserve){
                    if(Busy()||!Eligible(key.GetValue("Enabled"),key.GetValue("Maintenance"),key.GetValue("Paused"),
                        key.GetValue("ExitLogon"),LogonId(),WindowsAllows()))return false;
                    key.SetValue("Attempts",next,RegistryValueKind.String);
                }
                return true;
            }
        }catch(Exception){return false;}
    }
    public static int UpdateRun(RegistryKey key,bool enabled,string exe){
        object actual=key.GetValue(Name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
        if(!enabled){
            if(actual==null)return 0;
            key.DeleteValue(Name,false);
            return 1;
        }
        string command="\""+exe+"\" --tray";
        if(command.Length>260)throw new PathTooLongException();
        if(Object.Equals(command,actual)&&key.GetValueKind(Name)==RegistryValueKind.String)return 0;
        key.SetValue(Name,command,RegistryValueKind.String);
        return 1;
    }
}
