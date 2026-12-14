using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly:AssemblyTitle("白銀の城 コントローラー変換を起動")]
[assembly:AssemblyProduct("白銀の城 コントローラー変換")]
[assembly:AssemblyCompany("Mari")]
[assembly:AssemblyVersion("1.2.0.0")]
[assembly:AssemblyFileVersion("1.2.0.0")]
[assembly:AssemblyInformationalVersion("1.2.0")]

static class QuickStart {
    static readonly string Home=AppDomain.CurrentDomain.BaseDirectory;
    const string VersionText="1.2.0";
    const string Installer="SilverPalacePad-Setup-"+VersionText+"-x64.exe";
    const string Title="白銀の城 コントローラー変換";

    internal static void Dispatch(string required,Func<string> installed,Action install,Action<bool> start){
        Version min=new Version(required),found=null;
        string version=installed();
        if(version!=null&&!Version.TryParse(version,out found))
            throw new InvalidOperationException(Ui.Pick("現在のバージョンを確認できません。インストーラーを開いてください。","Cannot check the installed version. Open the installer to continue."));
        bool setup=found==null||found<min;
        if(setup){
            install();
            if(!Version.TryParse(installed(),out found)||found<min)
                throw new InvalidOperationException(Ui.Pick("インストールが完了していません。インストーラーを開いてください。","Setup did not finish. Open the installer to try again."));
        }
        start(setup);
    }
    internal static bool Matches(Stream file,string expected){
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","")==expected;
    }
    static string Registered(out string exe){
        exe=null;
        using(var key=Registry.CurrentUser.OpenSubKey(PadStartup.Uninstall)){
            if(key==null)return null;
            string location=key.GetValue("InstallLocation") as string;
            if(!String.IsNullOrWhiteSpace(location)&&Path.IsPathRooted(location)&&
               !location.StartsWith(@"\\")&&new DriveInfo(Path.GetPathRoot(location)).DriveType==DriveType.Fixed){
                var file=Path.GetFullPath(Path.Combine(location,"SilverPalacePad.exe"));
                if(!File.Exists(file))return null;
                var v=FileVersionInfo.GetVersionInfo(file);
                if(v.ProductName==Title&&v.CompanyName=="Mari"&&Object.Equals(key.GetValue("DisplayName"),Title)&&
                   Object.Equals(key.GetValue("Publisher"),"Mari")&&Object.Equals(key.GetValue("DisplayVersion"),v.ProductVersion)){
                    exe=file;return v.ProductVersion;
                }
            }
            throw new InvalidOperationException(Ui.Pick("インストール先を確認できません。付属のインストーラーで設定を確認してください。","Cannot verify the installation folder. Check the destination in the included installer."));
        }
    }
    static void Setup(bool checkOnly){
        string file=Path.Combine(Home,Installer);
        if(!File.Exists(file))throw new FileNotFoundException(Ui.Pick("初回は同じフォルダーに "+Installer+" が必要です。ZIP ファイルをすべて展開してください。","Extract the entire ZIP first. Keep "+Installer+" in the same folder as this launcher."));
        string hash;
        using(var input=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Setup.sha256")))
            hash=input.ReadToEnd().Trim();
        using(var data=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
            if(!Matches(data,hash))throw new InvalidDataException(Ui.Pick("インストーラーが配布版と一致しないため中止しました。配布元をご確認ください。","This installer does not match the launcher. Setup stopped. Download a fresh ZIP from the project page."));
            if(checkOnly)return;
            try{
                using(var mutex=Mutex.OpenExisting(PadStartup.Instance))
                    throw new InvalidOperationException(Ui.Pick("旧版を終了してから、もう一度開いてください。","Quit the previous version, then open this launcher again."));
            }catch(WaitHandleCannotBeOpenedException){}
            // Standard per-user setup with its progress page. Do not request elevation
            // or suppress any security prompt. Silent setup skips the postinstall action.
            using(var setup=Process.Start(new ProcessStartInfo(file,"/SILENT /NORESTART /NOCLOSEAPPLICATIONS"){
                UseShellExecute=true,WorkingDirectory=Home
            })){
                if(setup==null)throw new InvalidOperationException(Ui.Pick("インストーラーを開けませんでした。","Could not open the installer."));
                setup.WaitForExit();
                if(setup.ExitCode!=0)throw new InvalidOperationException(Ui.Pick("セットアップを完了できませんでした。必要なときにもう一度開いてください。","Setup did not finish. Open the installer again when you are ready."));
            }
        }
    }
    [STAThread] static int Main(string[] args){
        Ui.Load(PadStartup.State);
        bool verify=args.Length==1&&args[0]=="--verify-package";
        try{
            if(verify){Setup(true);return 0;}
            bool first;
            using(var gate=new Mutex(true,PadStartup.Instance+".QuickStart",out first)){
                if(!first)return 0;
                string exe=null;
                Dispatch(VersionText,delegate{return Registered(out exe);},delegate{Setup(false);},delegate(bool setup){
                    using(var app=Process.Start(new ProcessStartInfo(exe,setup?"--setup-driver":""){
                        WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=true
                    })){
                        if(app==null)throw new InvalidOperationException(Ui.Pick("アプリを起動できませんでした。","Could not start the app."));
                    }
                });
            }
            return 0;
        }catch(Exception e){
            if(!verify)MessageBox.Show(e.GetBaseException().Message,Ui.Title,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return 1;
        }
    }
}
