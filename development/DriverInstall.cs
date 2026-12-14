using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Microsoft.Win32;

enum BusState { Unknown, Missing, Registered, Ready }
enum DriverStatus { Unknown, Ready, Registered, Unavailable, DownloadFailed, Invalid, Cancelled, Restart, Pending, Failed, Busy, Agreements, Source, TimedOut, Verified }
sealed class DriverResult {
    public readonly DriverStatus Status;
    public readonly int Code;
    public DriverResult(DriverStatus status,int code=0){Status=status;Code=code;}
    public string Message(){
        switch(Status){
            case DriverStatus.Verified:return Ui.Pick("公式配布元を確認しました。インストールには管理者の承認が必要です。","Verified the official download source. Installation requires administrator approval.");
            case DriverStatus.Ready:return Ui.Pick("ViGEmBus に接続できました。","Connected to ViGEmBus.");
            case DriverStatus.Registered:return Ui.Pick("ドライバーに接続できません。しばらく待って「再確認」を押してください。","Cannot connect to the driver. Wait a moment, then select Check again.");
            case DriverStatus.Unavailable:return Ui.Pick("WinGet が使えません。「アプリ インストーラー」を更新するか、公式配布ページをご利用ください。","WinGet is unavailable. Update App Installer or visit the official download page.");
            case DriverStatus.Agreements:return Ui.Pick("WinGet またはパッケージの利用条件への同意が必要です。条件を確認するか、公式配布ページをご利用ください。","Review the WinGet or package terms before installing, or use the official download page.");
            case DriverStatus.Source:return Ui.Pick("WinGet の公式配布元を確認できないため、インストールを中止しました。","Cannot verify the official WinGet source. Installation stopped.");
            case DriverStatus.TimedOut:return Ui.Pick("配布情報の確認に時間がかかっています。インストールはまだ始まっていません。通信環境を確認して、もう一度お試しください。","The download check timed out. Installation has not started. Check your connection and try again.");
            case DriverStatus.DownloadFailed:return Ui.Pick("ダウンロードできませんでした。接続を確認してからもう一度お試しください。","Download failed. Check your connection and try again.");
            case DriverStatus.Invalid:return Ui.Pick("配布情報またはファイルの照合に失敗したため、インストールを中止しました。","The download details or file could not be verified. Installation stopped.");
            case DriverStatus.Cancelled:return Ui.Pick("インストールをキャンセルしました。後からいつでもやり直せます。","Installation canceled. You can try again later.");
            case DriverStatus.Restart:return Ui.Pick("作業を保存してから Windows を再起動し、もう一度このアプリを開いてください。","Save your work, restart Windows, then reopen this app.");
            case DriverStatus.Pending:return Ui.Pick("まだ接続を確認できません。しばらく待って「再確認」を押してください。","Waiting for the driver. Wait a moment, then select Check again.");
            case DriverStatus.Busy:return Ui.Pick("別のインストールが進行中です。終了後に「再確認」を押してください。","Another installation is in progress. When it finishes, select Check again.");
            case DriverStatus.Failed:return String.Format(Ui.Pick("WinGet でインストールできませんでした（0x{0:X8}）。Windows の通知を確認してください。","WinGet installation failed (0x{0:X8}). Check Windows notifications."),Code);
            default:return Ui.Pick("ドライバーの状態を確認できないため、自動インストールを中止しました。「再確認」を押してください。","Cannot check the driver status. Automatic installation stopped. Select Check again.");
        }
    }
}

// All package acquisition and hash checking is delegated to Windows Package Manager.
// No downloaded file is executed by this application, no shell script is involved.
sealed class DriverJob {
    public const string ReleasePage="https://github.com/nefarius/ViGEmBus/releases/tag/v1.22.0";
    public const string Options="--exact --id ViGEm.ViGEmBus --version 1.22.0 --source winget --disable-interactivity";
    public const string InstallOptions="install "+Options+" --no-upgrade";
    public static bool HasWinGet(){return WinGetPackage.Resolve()!=null;}
    public static bool FromSetup(string[] args){
        return args!=null&&args.Length==1&&args[0]=="--setup-driver";
    }
    public static BusState MissingOrRegistered(){
        try{
            using(var svc=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\ViGEmBus"))
                if(svc!=null)return BusState.Registered;
            if(File.Exists(Path.Combine(Environment.SystemDirectory,@"drivers\ViGEmBus.sys")))return BusState.Registered;
            foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})
            foreach(var hive in new[]{RegistryHive.LocalMachine,RegistryHive.CurrentUser})
            using(var h=RegistryKey.OpenBaseKey(hive,view)){
                using(var vendor=h.OpenSubKey(@"SOFTWARE\Nefarius Software Solutions e.U.\ViGEm Bus Driver"))
                    if(vendor!=null)return BusState.Registered;
                using(var apps=h.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")){
                    if(apps==null)continue;
                    foreach(string id in apps.GetSubKeyNames()){
                        if(id.Equals("{9C581C76-2D68-40F8-AA6F-94D3C5215C05}",StringComparison.OrdinalIgnoreCase))
                            return BusState.Registered;
                        using(var app=apps.OpenSubKey(id)){
                            if(app==null)continue;
                            var name=(app.GetValue("DisplayName") as string??"").Replace(" ","");
                            if(name.IndexOf("ViGEmBus",StringComparison.OrdinalIgnoreCase)>=0||
                               name.IndexOf("VirtualGamepadEmulationBus",StringComparison.OrdinalIgnoreCase)>=0)
                                return BusState.Registered;
                        }
                    }
                }
            }
            return BusState.Missing;
        }catch(Exception){return BusState.Unknown;}
    }
    public static BusState Inspect(){
        try{using(new Xbox(true)){}return BusState.Ready;}
        catch(BusNotFoundException){return MissingOrRegistered();}
        catch(Exception){return BusState.Unknown;}
    }
    public volatile bool StillRunning;
    readonly Func<bool> cancelled;
    DriverResult Install(){
        string exe;
        var issue=WinGetPackage.Verify(out exe);
        if(issue!=null)return issue;
        var existing=Existing();
        if(existing!=null)return existing;
        if(cancelled())return new DriverResult(DriverStatus.Cancelled);
        var info=new ProcessStartInfo(exe,InstallOptions){
            WorkingDirectory=Environment.SystemDirectory,UseShellExecute=false
        };
        using(var process=Process.Start(info)){
            if(process==null)throw new InvalidOperationException();
            // Never launch a second instance or kill a driver installation on timeout.
            // The UI stays responsive and can close without waiting for WinGet.
            while(!process.WaitForExit(120000))StillRunning=true;
            StillRunning=false;
            return Complete(process.ExitCode);
        }
    }
    readonly Func<BusState> probe;
    readonly Func<bool> available;
    readonly Func<int> run;
    readonly Action delay;
    public DriverJob(Func<bool> cancelled):this(Inspect,HasWinGet,null,delegate{Thread.Sleep(500);}){this.cancelled=cancelled;}
    internal DriverJob(Func<BusState> probe,Func<bool> available,Func<int> run,Action delay){
        this.probe=probe;this.available=available;this.run=run;this.delay=delay;
    }
    DriverResult Existing(){
        switch(probe()){
            case BusState.Ready:return new DriverResult(DriverStatus.Ready);
            case BusState.Registered:return new DriverResult(DriverStatus.Registered);
            case BusState.Missing:return null;
            default:return new DriverResult(DriverStatus.Unknown);
        }
    }
    public DriverResult Run(){
        try{
            using(var gate=new Mutex(false,@"Global\Mari.SilverPalacePad.ViGEmBus.Setup")){
                try{if(!gate.WaitOne(0))return new DriverResult(DriverStatus.Busy);}
                catch(AbandonedMutexException){gate.ReleaseMutex();return new DriverResult(DriverStatus.Pending);}
                try{
                    var existing=Existing();
                    if(existing!=null)return existing;
                    if(!available())return new DriverResult(DriverStatus.Unavailable);
                    existing=Existing();
                    if(existing!=null)return existing;
                    return run==null?Install():Complete(run());
                }finally{gate.ReleaseMutex();}
            }
        }catch(Win32Exception e){
            if(e.NativeErrorCode==1223)return new DriverResult(DriverStatus.Cancelled);
            if(e.NativeErrorCode==2||e.NativeErrorCode==3)return new DriverResult(DriverStatus.Unavailable);
            return new DriverResult(DriverStatus.Failed,e.NativeErrorCode);
        }catch(Exception){return new DriverResult(DriverStatus.Unknown);}
    }
    internal static DriverResult Failure(int code){
        // WinGet HRESULTs, Win32 cancellation, and restart-required MSI results.
        switch(unchecked((uint)code)){
            case 0x8A150041:case 0x8A150046:return new DriverResult(DriverStatus.Agreements,code);
            case 0x8A15000B:case 0x8A15000F:case 0x8A15001A:return new DriverResult(DriverStatus.Source,code);
            case 0x8A150005:case 0x8A15010C:case 0x800704C7:case 0x80004004:case 1602:case 1223:
                return new DriverResult(DriverStatus.Cancelled,code);
            case 0x8A150109:case 0x8A15010A:case 0x8A15010B:case 1641:case 3010:
                return new DriverResult(DriverStatus.Restart,code);
            case 0x8A150002:return new DriverResult(DriverStatus.Unavailable,code);
            case 0x8A150011:return new DriverResult(DriverStatus.Invalid,code);
            case 0x8A150008:return new DriverResult(DriverStatus.DownloadFailed,code);
            case 0x8A150102:case 1618:return new DriverResult(DriverStatus.Busy,code);
            case 0x8A15010D:case 1638:return new DriverResult(DriverStatus.Registered,code);
            case 0:return null;
            default:return new DriverResult(DriverStatus.Failed,code);
        }
    }
    DriverResult Complete(int code){
        var error=Failure(code);
        if(error!=null){
            if(error.Status==DriverStatus.Registered&&probe()==BusState.Ready)return new DriverResult(DriverStatus.Ready,code);
            return error;
        }
        for(int i=0;i<15;i++){
            if(probe()==BusState.Ready)return new DriverResult(DriverStatus.Ready);
            delay();
        }
        return new DriverResult(DriverStatus.Pending);
    }
}
