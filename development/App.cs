using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
[assembly:AssemblyTitle("白銀の城 コントローラー変換")]
[assembly:AssemblyProduct("白銀の城 コントローラー変換")]
[assembly:AssemblyCompany("Mari")]
[assembly:AssemblyVersion("1.2.0.0")]
[assembly:AssemblyFileVersion("1.2.0.0")]
[assembly:AssemblyInformationalVersion("1.2.0")]

static partial class Program {
    static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Mari","SilverPalacePad");
    static readonly string Config=Path.Combine(Folder,"game.txt");
    static Window w;
    static Session session;
    static bool driverBusy,installing;
    static volatile bool closing,closeWhenDone;
    static DriverJob pendingJob;
    static BusState installed;
    static DriverResult result;
    static bool winGet;
    static T Get<T>(string key) where T:FrameworkElement{return (T)w.FindName(key);}
    static void Label(string key,string value){var c=Get<TextBlock>(key);if(c.Text!=value)c.Text=value;c.Visibility=String.IsNullOrEmpty(value)?Visibility.Collapsed:Visibility.Visible;}
    static void ShowPath(){
        var p=session.Target.Selected;
        Label("Target",p==""?Ui.Pick("自動検出　","Auto-detect  ·  ")+Game.Standard:p);
        Get<Button>("Reset").Visibility=p==""?Visibility.Collapsed:Visibility.Visible;
    }
    static void Load(){
        if(File.Exists(Config))try{
            string p=File.ReadAllText(Config,Encoding.UTF8);
            if(p!=""&&(!Game.Allowed(p)||Path.GetFullPath(p)!=p))throw new InvalidDataException();
            session.Target.Selected=p;
            if(p!=""&&!File.Exists(p))SetNote(new UiMessage("登録したファイルが見つかりません。選び直すか、自動検出に戻してください。","The saved game file is missing. Choose it again or select Auto-detect."));
        }catch{
            try{File.Move(Config,Config+"."+Guid.NewGuid().ToString("N")+".bak");}catch{}
            SetNote(new UiMessage("設定を読み込めないため、自動検出に戻しました。","Could not read the saved game path. Auto-detect is now on."));
        }
        ShowPath();
    }
    static void Select(string p){
        if(p!=""&&(!Game.Allowed(p)||!File.Exists(p))){
            SetNote(new UiMessage("白銀の城のゲーム本体を選んでください。ランチャーや他のアプリは登録できません。","Select the Silver Palace game executable. The launcher and other apps cannot be used."));return;
        }
        try{
            Directory.CreateDirectory(Folder);
            var tmp=Config+".tmp";
            File.WriteAllText(tmp,p,Encoding.UTF8);
            if(File.Exists(Config))File.Replace(tmp,Config,null);else File.Move(tmp,Config);
            SetNote(new UiMessage());
        }catch{SetNote(new UiMessage("設定を保存できません。今回だけ適用します。","Could not save this path. It will be used for this session only."));}
        session.Target.Selected=p;ShowPath();
    }
    static async void CheckDriver(bool install,bool verify=false){
        if(driverBusy||closing)return;
        driverBusy=true;installing=install;result=null;
        Refresh();
        try{
            var state=await Task.Run(new Func<BusState>(DriverJob.Inspect));
            if(closing||closeWhenDone)return;
            installed=state;winGet=DriverJob.HasWinGet();
            if(verify&&winGet&&state==BusState.Missing){
                result=await Task.Run(new Func<DriverResult>(delegate{
                    string path;
                    return WinGetPackage.Verify(out path)??new DriverResult(DriverStatus.Verified);
                }));
            }
            if(install&&state==BusState.Missing){
                pendingJob=new DriverJob(delegate{return closing||closeWhenDone;});
                result=await Task.Run(new Func<DriverResult>(pendingJob.Run));
                if(!closing)installed=await Task.Run(new Func<BusState>(DriverJob.Inspect));
            }
        }catch(Exception){
            result=new DriverResult(DriverStatus.Unknown);
            installed=BusState.Unknown;
        }finally{
            driverBusy=false;installing=false;pendingJob=null;
            if(!closing){
                session.Retry=true;
                Refresh();
                if(closeWhenDone){
                    if(result!=null)Resident.Log(Ui.Pick("終了前のドライバー確認　","Driver check before exit  ")+result.Message());
                    w.Close();
                }
            }
        }
    }
    static void Refresh(){
        var s=session.State;
        Label("Status",s.Status);Label("Detail",s.Detail);Label("Pad",s.Pad);
        Label("Preview",s.Preview);Label("Driver",s.Driver);Label("Last",s.Last);
        bool setup=driverBusy&&installing;
        bool prolonged=setup&&pendingJob!=null&&pendingJob.StillRunning;
        Get<Button>("LeaveInstaller").Visibility=closeWhenDone&&prolonged?Visibility.Visible:Visibility.Collapsed;
        Get<StackPanel>("DriverHelp").Visibility=(s.Ready&&!setup)||s.Error?Visibility.Collapsed:Visibility.Visible;
        Get<ProgressBar>("DriverProgress").Visibility=setup?Visibility.Visible:Visibility.Collapsed;
        Get<Button>("Check").IsEnabled=!driverBusy;
        Get<Button>("Download").IsEnabled=!driverBusy;
        bool missing=installed==BusState.Missing;
        bool canTry=missing&&winGet&&(result==null||
            (result.Status!=DriverStatus.Restart&&result.Status!=DriverStatus.Pending&&
             result.Status!=DriverStatus.Registered&&result.Status!=DriverStatus.Source&&result.Status!=DriverStatus.Invalid&&result.Status!=DriverStatus.Busy));
        Get<Button>("Install").Visibility=canTry&&!driverBusy?Visibility.Visible:Visibility.Collapsed;
        string hint;
        if(driverBusy){
            hint=setup?Ui.Pick("WinGet で ViGEmBus 1.22.0 を準備しています。Windows の確認画面で管理者の承認が必要です。","Preparing ViGEmBus 1.22.0 with WinGet. Windows will ask for administrator approval."):Ui.Pick("ViGEmBus を確認しています。","Checking ViGEmBus…");
            if(prolonged)hint=Ui.Pick("WinGet の処理が続いています。Windows の確認画面が開いていないか確認してください。","WinGet is still running. Check for a Windows approval prompt.");
            if(closeWhenDone)hint=prolonged?Ui.Pick("WinGet の処理が続いています。アプリだけを終了しても、インストールは中断されません。","WinGet is still running. If you quit the app, installation will continue."):Ui.Pick("処理が終わるまでお待ちください。Windows の確認画面が出たら、許可またはキャンセルを選んでください。","Wait for setup to finish. If Windows asks for approval, allow or cancel the installation.");
            if(setup&&!s.Error){Label("Status",Ui.Pick("ドライバーを準備中","Preparing the driver"));Label("Detail",hint);}
            if(closeWhenDone){Label("Status",Ui.Pick("処理が終わるとアプリを終了します","The app will close when setup finishes"));Label("Detail",hint);}
        }else if(result!=null)hint=result.Message();
        else if(installed==BusState.Registered)hint=new DriverResult(DriverStatus.Registered).Message();
        else if(installed==BusState.Unknown)hint=new DriverResult(DriverStatus.Unknown).Message();
        else if(installed==BusState.Ready)hint=Ui.Pick("ドライバーへの接続を確認しています。","Checking the driver connection…");
        else if(!winGet)hint=new DriverResult(DriverStatus.Unavailable).Message();
        else hint=Ui.Pick("WinGet で ViGEmBus 1.22.0 をダウンロードしてインストールします。管理者の承認が必要です。","WinGet will install ViGEmBus 1.22.0. Administrator approval is required.");
        if(s.Ready&&!driverBusy){installed=BusState.Ready;if(result!=null&&result.Status!=DriverStatus.Restart)result=null;}
        if(setup)Label("Driver","ViGEmBus 1.22.0");
        else if(!s.Ready&&!s.Error&&(installed==BusState.Registered||(result!=null&&result.Status==DriverStatus.Registered)))Label("Driver",Ui.Pick("ViGEmBus はインストール済みです。","ViGEmBus is already installed."));
        Label("DriverHint",setup&&!s.Error?"":hint);
        if(s.Ready&&!s.Error&&result!=null&&result.Status==DriverStatus.Restart)Label("Detail",result.Message());
        Get<Button>("Pause").IsEnabled=!s.Error&&!closeWhenDone;
    }
    [STAThread] public static void Main(string[] args){
        Ui.Load(PadStartup.State);
        bool first;
        bool watch=args.Length==1&&args[0]=="--watch";
        bool automatic=watch||(args.Length==1&&args[0]=="--tray");
        using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,PadStartup.Instance+".Open"))
        using(var m=new Mutex(true,PadStartup.Instance,out first)){
            if(!first){if(!automatic)show.Set();return;}
            try{
                string exe=Assembly.GetExecutingAssembly().Location;
                if(automatic&&!PadStartup.CanStart(exe,watch,watch))return;
                settings=new Resident(automatic);
                if(automatic&&(!settings.Enabled||settings.Paused))return;
                if(watch)Resident.Log(Ui.Pick("常駐を再開しました。","Tray app restarted."));
                var app=new Application();
                using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Window.xaml"))w=(Window)XamlReader.Load(stream);
                var ico=new IconBitmapDecoder(new Uri(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"pad.ico")),BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                w.Icon=ico.Frames[ico.Frames.Count-1];Get<Image>("Logo").Source=w.Icon;
                w.Height=Math.Min(w.Height,SystemParameters.WorkArea.Height-24);w.Width=Math.Min(w.Width,SystemParameters.WorkArea.Width-24);
                using(session=new Session(settings.Swap,!settings.Paused)){
                    // Apply the saved target and input options before the first hardware poll.
                    SetNote(new UiMessage());Load();session.Start();
                    Get<Button>("Check").Click+=delegate{CheckDriver(false,true);};
                    Get<Button>("Install").Click+=delegate{CheckDriver(true);};
                    Get<Button>("Download").Click+=delegate{
                        try{Process.Start(new ProcessStartInfo(DriverJob.ReleasePage){UseShellExecute=true});}
                        catch{SetNote(new UiMessage("ブラウザーで github.com/nefarius/ViGEmBus/releases を開いてください。","Open github.com/nefarius/ViGEmBus/releases in your browser."));}
                    };
                    Get<Button>("Find").Click+=delegate{
                        try{
                            string p=Game.FindRunning();
                            if(p=="")SetNote(new UiMessage("ゲーム画面を開いてから、もう一度押してください。見つからない場合は exe を選んでください。","Open the game and try again. If the game cannot be found, select Choose .exe."));
                            else Select(p);
                        }catch{SetNote(new UiMessage("ゲームの場所を確認できません。exe を選んでください。","Cannot find the game. Select Choose .exe."));}
                    };
                    Get<Button>("Browse").Click+=delegate{
                        var dlg=new OpenFileDialog{Title=Ui.Pick("白銀の城のゲーム本体を選択","Select the Silver Palace game executable"),Filter=Ui.Pick("白銀の城|SilverPalace*.exe|実行ファイル|*.exe","Silver Palace|SilverPalace*.exe|Executable files|*.exe")};
                        if(dlg.ShowDialog(w)==true)Select(dlg.FileName);
                    };
                    Get<Button>("Reset").Click+=delegate{Select("");};
                    bool initial=true;
                    w.ContentRendered+=delegate{
                        if(!initial)return;
                        initial=false;
                        CheckDriver(DriverJob.FromSetup(args));
                    };
                    RunWindow(app,show,automatic);
                }
            }catch(Exception e){if(automatic){Resident.Log(Ui.Pick("常駐できませんでした。","Could not start the tray app. ")+e.GetType().Name);return;}MessageBox.Show(Ui.Pick("起動できませんでした。アプリを再インストールしてください。\n","Could not start the app. Please reinstall it.\n")+e.GetBaseException().Message,Ui.Title);}
        }
    }
}
