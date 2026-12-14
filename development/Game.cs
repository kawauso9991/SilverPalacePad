using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Text.RegularExpressions;

sealed class Game {
    public const string Standard="SilverPalaceClient-Win64-Shipping.exe";
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w,out uint pid);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr w);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,uint id);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h,int flags,StringBuilder data,ref int length);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    public static string Image(uint pid){
        IntPtr h=OpenProcess(0x1000,false,pid);
        if(h==IntPtr.Zero)return "";
        try{int n=32768;var b=new StringBuilder(n);return QueryFullProcessImageName(h,0,b,ref n)?b.ToString():"";}
        finally{CloseHandle(h);}
    }
    public static bool Allowed(string path){
        return !String.IsNullOrEmpty(path)&&Regex.IsMatch(Path.GetFileName(path),
            @"^SilverPalace(?:Client|Game)?(?:Global|CN|JP)?(?:-Win64-Shipping)?\.exe$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    public static bool Matches(string path,string selected){
        if(String.IsNullOrEmpty(selected))return !String.IsNullOrEmpty(path) && path.EndsWith(@"\SilverPalace\Binaries\Win64\"+Standard,StringComparison.OrdinalIgnoreCase);
        return Allowed(path) && String.Equals(path,
            selected,StringComparison.OrdinalIgnoreCase);
    }
    public volatile string Selected="";
    IntPtr lastWindow;
    uint lastPid;
    int refresh;
    string file="";
    public bool Front(){
        var w=GetForegroundWindow();
        uint pid;
        if(w==IntPtr.Zero||IsIconic(w)||GetWindowThreadProcessId(w,out pid)==0||pid==0)return false;
        if(w!=lastWindow||pid!=lastPid||unchecked(Environment.TickCount-refresh)>=0){
            lastWindow=w;lastPid=pid;file=Image(pid);refresh=unchecked(Environment.TickCount+500);
        }
        uint again;
        return Matches(file,Selected)&&GetForegroundWindow()==w&&GetWindowThreadProcessId(w,out again)!=0&&again==pid;
    }
    public static string FindRunning(){
        string found="";
        foreach(var p in Process.GetProcesses())using(p)try{
            if(!Allowed(p.ProcessName+".exe")||p.MainWindowHandle==IntPtr.Zero)continue;
            string path=Image((uint)p.Id);
            if(!Allowed(path))continue;
            if(found!=""&&!String.Equals(found,path,StringComparison.OrdinalIgnoreCase))return "";
            found=path;
        }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        return found;
    }
}

class MonitorState {
    public UiMessage Driver=new UiMessage("確認中","Checking…"),Status=new UiMessage("準備中","Getting ready…"),Detail,Last;
    public bool Ready,Live,Error;
    public string Device;
    public Report? Input;
    public string Pad { get {
        if(Error)return Ui.Pick("確認できません","Unavailable");
        if(Device==null)return Ui.Pick("確認中","Checking…");
        if(Device.Length==0)return Ui.Pick("未接続","Not connected");
        return Device+Ui.Pick(" を認識しました"," connected");
    }}
    public string Preview { get {
        if(Input.HasValue)return Input.Value.Preview();
        return !Error&&Device!=null?Ui.Pick("USB または Bluetooth で接続してください。","Connect via USB or Bluetooth."):"";
    }}
    public void Describe(bool armed,bool waiting,UiMessage fault){
        if(!armed){
            Status=new UiMessage("一時停止中","Paused");
            Detail=new UiMessage("再開すると、白銀の城が前面のときだけ変換します。","Select Resume. Mapping only runs while Silver Palace is in focus.");
        }else if(!Ready){
            Status=new UiMessage("ドライバーを確認してください","Check the driver");
            Detail=!fault.IsEmpty?fault:new UiMessage("Xbox 360 パッドとして認識させるには ViGEmBus が必要です。","ViGEmBus is required to create a virtual Xbox 360 controller.");
        }else if(!Input.HasValue){
            Status=new UiMessage("PSコントローラーの接続待ち","Waiting for a PlayStation controller");
            Detail=new UiMessage("DualSense または DUALSHOCK 4 を接続してください。","Connect a DualSense or DUALSHOCK 4.");
        }else if(Live&&waiting){
            Status=new UiMessage("入力待ち","Release the controls");
            Detail=new UiMessage("ボタン、スティック、トリガーから一度手を離してください。","Release all buttons, sticks and triggers to start mapping.");
        }else if(Live){
            Status=new UiMessage("Xbox 360 に変換中","Xbox 360 mapping active");
            Detail=new UiMessage("白銀の城から別の画面に切り替えると自動で切断します。","Switching away from Silver Palace disconnects the virtual controller.");
        }else{
            Status=new UiMessage("ゲーム画面の待機中","Waiting for Silver Palace");
            Detail=new UiMessage("白銀の城の画面に戻り、ボタン、スティック、トリガーから一度手を離すと変換が始まります。","Switch to Silver Palace and release all buttons, sticks and triggers to start mapping.");
        }
    }
}

sealed class Session:IDisposable {
    [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint period);
    [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint period);
    public readonly Game Target=new Game();
    public volatile bool Armed=true,Retry,Swap,Hidden=false;
    volatile bool stop;
    public volatile MonitorState State=new MonitorState();
    readonly Thread thread;
    public Session():this(false,true){}
    public Session(bool swap,bool armed){
        Swap=swap;Armed=armed;thread=new Thread(Run){IsBackground=true};
    }
    public void Start(){thread.Start();}
    static UiMessage Reason(Exception e){
        if(e is PadFailure)return ((PadFailure)e).Caption;
        if(e is DllNotFoundException||e is BadImageFormatException||e is EntryPointNotFoundException)
            return new UiMessage("必要なファイルを読み込めません。再インストールしてください。","Cannot load a required file. Reinstall the app.");
        return new UiMessage(e.Message,e.Message);
    }
    void Run(){
        bool fast=false;
        try{
            using(var pad=new SonyPad())
            using(var gate=new Gate(delegate{return new Xbox(false);})){
                int probe=Environment.TickCount,update=probe;
                UiMessage driver=new UiMessage(),last=new UiMessage(),fault=new UiMessage();
                bool ready=false,live=false;
                Func<bool> enabled=delegate{return !stop&&Armed&&Target.Front();};
                while(!stop){
                    Report p;
                    bool input=pad.Poll(out p);
                    p=p.WithFaceButtons(Swap);

                    int now=Environment.TickCount;
                    if(!live&&(Retry||(!ready&&unchecked(now-probe)>=0))){
                        Retry=false;
                        try{using(new Xbox(true)){}ready=true;driver=new UiMessage("接続できます","Ready");fault=new UiMessage();}
                        catch(Exception e){ready=false;driver=Reason(e);}
                        probe=unchecked(now+5000);
                    }
                    bool was=live;
                    try{live=gate.Tick(Armed,input,ready,enabled,p);}
                    catch(Exception e){
                        live=false;ready=false;fault=driver=Reason(e);probe=unchecked(now+5000);
                    }
                    if(live!=was){
                        string time=DateTime.Now.ToString("HH:mm:ss");
                        last=live?new UiMessage(time+"　Xbox 360 パッドを接続しました",time+"   Virtual Xbox 360 controller connected")
                            :new UiMessage(time+"　変換終了 • 仮想パッドを切断しました",time+"   Mapping stopped • Virtual controller disconnected");
                        if(live)fast=timeBeginPeriod(1)==0;
                        else if(fast){timeEndPeriod(1);fast=false;}
                    }
                    if(live!=was||unchecked(now-update)>=0){
                        update=unchecked(now+(Hidden?450:70));
                        var s=new MonitorState{Driver=driver,Ready=ready,Live=live,
                            Device=input?pad.Name:"",Input=input?(Report?)p.FilterSticks():null,Last=last};
                        s.Describe(Armed,gate.WaitingForRelease,fault);
                        State=s;
                    }
                    Thread.Sleep(live?4:Hidden?(input&&Armed?50:300):input?16:100);
                }
            }
        }catch(Exception e){State=new MonitorState{Status=new UiMessage("変換を停止しました","Mapping stopped"),Detail=Reason(e),Driver=new UiMessage("確認できません","Unavailable"),Error=true};}
        finally{if(fast)timeEndPeriod(1);}
    }
    public void Dispose(){stop=true;if(thread.IsAlive)thread.Join(2000);}
}
