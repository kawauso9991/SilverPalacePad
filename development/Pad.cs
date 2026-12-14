using System;
using System.Runtime.InteropServices;

[StructLayout(LayoutKind.Sequential, Pack=1)]
struct Report {
    public ushort Keys;
    public byte LT,RT;
    public short LX,LY,RX,RY;
    static readonly ushort[] Masks={4096,8192,16384,32768,32,0,16,64,128,256,512,1,2,4,8};
    static short Flip(short v){return v==short.MinValue?short.MaxValue:(short)-v;}
    static byte Trigger(short v){return (byte)((Math.Max(0,(int)v)*255+16383)/32767);}
    public static Report Map(int keys,short x,short y,short rx,short ry,short l,short r){
        Report p=new Report{LX=x,LY=Flip(y),RX=rx,RY=Flip(ry),LT=Trigger(l),RT=Trigger(r)};
        for(int i=0;i<Masks.Length;i++) if((keys&(1<<i))!=0)p.Keys|=Masks[i];
        return p;
    }
    public Report WithFaceButtons(bool swap){
        var result=this;
        if(swap)result.Keys=(ushort)((Keys&0xCFFF)|((Keys&0x1000)<<1)|((Keys&0x2000)>>1));
        return result;
    }
    public bool Idle(){
        return Keys==0 && LT==0 && RT==0 && LX==0 && LY==0 && RX==0 && RY==0;
    }
    public bool SameAs(Report other){
        return LX==other.LX && LY==other.LY && RX==other.RX && RY==other.RY
            && Keys==other.Keys && LT==other.LT && RT==other.RT;
    }
    // Ignore slight drift on both sticks. There is no calibration step or saved setting.
    const double Full=32767.0,Radius=Full*0.10;
    static void Filter(ref short x,ref short y){
        double magnitude=Math.Sqrt((double)x*x+(double)y*y);
        if(magnitude<=Radius){x=y=0;return;}
        // Keep the full range and the original diagonal corners, including -32768.
        if(magnitude>=Full)return;
        double gain=(magnitude-Radius)*Full/((Full-Radius)*magnitude);
        x=(short)Math.Round(x*gain);y=(short)Math.Round(y*gain);
    }
    public Report FilterSticks(){
        var result=this;
        Filter(ref result.LX,ref result.LY);
        Filter(ref result.RX,ref result.RY);
        return result;
    }
    public string Preview(){
        string[] names={"↑","↓","←","→","Start","Back","L3","R3","LB","RB","","","A","B","X","Y"};
        string s="";
        for(int i=0;i<16;i++)if((Keys&(1<<i))!=0)s+=names[i]+" ";
        if(LT!=0)s+="LT "+LT+" ";
        if(RT!=0)s+="RT "+RT+" ";
        if(LX!=0||LY!=0)s+=Ui.Pick("左スティック ","Left stick ");
        if(RX!=0||RY!=0)s+=Ui.Pick("右スティック","Right stick");
        return s==""?Ui.Pick("ボタンを押すと、変換先をここに表示します。","Press a button to see the Xbox input."):s;
    }
}

class SonyPad:IDisposable {
    const string D="SDL3.dll";
    [DllImport(D)] static extern byte SDL_SetHint(string name,string value);
    [DllImport(D)] static extern byte SDL_Init(uint flags);
    [DllImport(D)] static extern void SDL_Quit();
    [DllImport(D)] static extern void SDL_PumpEvents();
    [DllImport(D)] static extern void SDL_FlushEvents(uint first,uint last);
    [DllImport(D)] static extern IntPtr SDL_GetGamepads(out int count);
    [DllImport(D)] static extern void SDL_free(IntPtr ptr);
    [DllImport(D)] static extern int SDL_GetRealGamepadTypeForID(uint id);
    [DllImport(D)] static extern IntPtr SDL_OpenGamepad(uint id);
    [DllImport(D)] static extern byte SDL_GamepadConnected(IntPtr p);
    [DllImport(D)] static extern byte SDL_GetGamepadButton(IntPtr p,int i);
    [DllImport(D)] static extern short SDL_GetGamepadAxis(IntPtr p,int i);
    [DllImport(D)] static extern void SDL_CloseGamepad(IntPtr p);
    public string Name="";
    IntPtr pad;
    int next;
    public SonyPad(){
        SDL_SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS","1");
        if(SDL_Init(0x2000)==0)throw new PadFailure("入力を初期化できません。アプリを起動し直してください。","Cannot initialize controller input. Restart the app.");
        next=Environment.TickCount;
    }
    public static bool Accept(int type){return type==5||type==6;}
    public static Report Read(IntPtr p){
        int keys=0;
        for(int i=0;i<15;i++)if(SDL_GetGamepadButton(p,i)!=0)keys|=1<<i;
        return Report.Map(keys,SDL_GetGamepadAxis(p,0),SDL_GetGamepadAxis(p,1),
            SDL_GetGamepadAxis(p,2),SDL_GetGamepadAxis(p,3),SDL_GetGamepadAxis(p,4),SDL_GetGamepadAxis(p,5));
    }
    public bool Poll(out Report report){
        report=new Report();
        SDL_PumpEvents();
        SDL_FlushEvents(0,65535);
        if(pad!=IntPtr.Zero && SDL_GamepadConnected(pad)==0){
            SDL_CloseGamepad(pad);pad=IntPtr.Zero;Name="";next=unchecked(Environment.TickCount+300);
            return false;
        }
        if(pad==IntPtr.Zero && unchecked(Environment.TickCount-next)>=0){
            next=unchecked(Environment.TickCount+500);
            int count;
            IntPtr list=SDL_GetGamepads(out count);
            if(list!=IntPtr.Zero)try{
                for(int i=0;i<count;i++){
                    uint id=(uint)Marshal.ReadInt32(list,i*4);
                    int type=SDL_GetRealGamepadTypeForID(id);
                    if(!Accept(type))continue;
                    pad=SDL_OpenGamepad(id);
                    if(pad!=IntPtr.Zero){Name=type==6?"DualSense":"DUALSHOCK 4";break;}
                }
            }finally{SDL_free(list);}
        }
        if(pad==IntPtr.Zero)return false;
        report=Read(pad);return true;
    }
    public void Dispose(){if(pad!=IntPtr.Zero)SDL_CloseGamepad(pad);SDL_Quit();}
}

interface IOutput:IDisposable {void Send(Report p);}
class PadFailure:Exception {
    public readonly UiMessage Caption;
    public PadFailure(string ja,string en):base(Ui.Pick(ja,en)){Caption=new UiMessage(ja,en);}
}
sealed class BusNotFoundException:PadFailure {
    public BusNotFoundException():base("ViGEmBus が見つかりません","ViGEmBus not found"){}
}
sealed class Xbox:IOutput {
    const string D="ViGEmClient.dll";
    [DllImport(D)] static extern IntPtr vigem_alloc();
    [DllImport(D)] static extern void vigem_free(IntPtr client);
    [DllImport(D)] static extern uint vigem_connect(IntPtr client);
    [DllImport(D)] static extern void vigem_disconnect(IntPtr client);
    [DllImport(D)] static extern IntPtr vigem_target_x360_alloc();
    [DllImport(D)] static extern void vigem_target_free(IntPtr t);
    [DllImport(D)] static extern uint vigem_target_add(IntPtr c,IntPtr t);
    [DllImport(D)] static extern uint vigem_target_remove(IntPtr c,IntPtr t);
    [DllImport(D)] static extern uint vigem_target_x360_update(IntPtr c,IntPtr t,Report p);
    IntPtr client,target;
    bool connected,added;
    const uint OK=0x20000000;
    static void Check(uint r){
        if(r==OK)return;
        if(r==0xE0000001)throw new BusNotFoundException();
        if(r==0xE0000002)throw new PadFailure("仮想パッドの空きがありません。他の変換ソフトを終了してください。","No virtual controller slots are available. Close other controller mapping apps.");
        throw new PadFailure("仮想パッドの接続エラー  "+r.ToString("X8")+"　ViGEmBus を確認してください。","Virtual controller error 0x"+r.ToString("X8")+". Check ViGEmBus.");
    }
    public Xbox(bool probe){
        try{
            client=vigem_alloc();
            if(client==IntPtr.Zero)throw new PadFailure("ViGEmBus を初期化できません。","Cannot initialize ViGEmBus.");
            Check(vigem_connect(client));connected=true;
            if(probe)return;
            target=vigem_target_x360_alloc();
            if(target==IntPtr.Zero)throw new PadFailure("仮想パッドを作成できません。","Cannot create a virtual controller.");
            Check(vigem_target_add(client,target));added=true;
        }catch{Dispose();throw;}
    }
    public void Send(Report p){Check(vigem_target_x360_update(client,target,p));}
    public void Dispose(){
        if(added){vigem_target_x360_update(client,target,new Report());vigem_target_remove(client,target);added=false;}
        if(target!=IntPtr.Zero){vigem_target_free(target);target=IntPtr.Zero;}
        if(connected){vigem_disconnect(client);connected=false;}
        if(client!=IntPtr.Zero){vigem_free(client);client=IntPtr.Zero;}
    }
}

sealed class Gate:IDisposable {
    readonly Func<IOutput> open;
    IOutput output;
    Report lastSent;
    public bool WaitingForRelease {get;private set;}
    public Gate(Func<IOutput> factory){open=factory;}
    public bool Tick(bool armed,bool input,bool ready,Func<bool> game,Report raw){
        try{
            if(!armed||!input||!ready||!game()){Dispose();return false;}
            if(output==null){
                output=open();
                // Driver enumeration may block long enough for focus to change.
                if(!game()){Dispose();return false;}
                // Never replay the input sampled before creating the device.
                lastSent=new Report();
                output.Send(lastSent);
                WaitingForRelease=true;
            }else{
                var report=raw.FilterSticks();
                if(WaitingForRelease){
                    if(!report.Idle())return true;
                    WaitingForRelease=false;
                }
                if(!game()){Dispose();return false;}
                // XInput reports carry state. Always send a change, including release.
                if(!report.SameAs(lastSent)){output.Send(report);lastSent=report;}
            }
            return true;
        }catch{Dispose();throw;}
    }
    public void Dispose(){
        WaitingForRelease=false;
        if(output!=null){var old=output;output=null;old.Dispose();}
    }
}
