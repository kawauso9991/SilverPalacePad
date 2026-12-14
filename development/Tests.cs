using System;
using System.Runtime.InteropServices;
class Tests {
    const string D="SDL3.dll";
    [DllImport(D)] static extern uint SDL_AttachVirtualJoystick(IntPtr desc);
    [DllImport(D)] static extern byte SDL_DetachVirtualJoystick(uint id);
    [DllImport(D)] static extern IntPtr SDL_OpenJoystick(uint id);
    [DllImport(D)] static extern void SDL_CloseJoystick(IntPtr j);
    [DllImport(D)] static extern byte SDL_SetJoystickVirtualButton(IntPtr j,int button,byte value);
    [DllImport(D)] static extern byte SDL_SetJoystickVirtualAxis(IntPtr j,int axis,short value);
    [DllImport(D)] static extern int SDL_GetGamepadTypeForID(uint id);
    [DllImport(D)] static extern int SDL_GetRealGamepadTypeForID(uint id);
    [DllImport(D)] static extern void SDL_UpdateGamepads();
    [DllImport(D)] static extern IntPtr SDL_OpenGamepad(uint id);
    [DllImport(D)] static extern void SDL_CloseGamepad(IntPtr p);
    static int checks;
    static void Assert(bool b,string why){if(!b)throw new Exception(why);checks++;}
    class Output:IOutput {
        public Report sent;
        public int sentCount;
        public bool disposed,fail;
        public void Send(Report p){if(fail)throw new Exception("disconnect");sent=p;sentCount++;}
        public void Dispose(){disposed=true;}
    }
    static void Fake(SonyPad pad,int vid,int pid,int type){
        IntPtr desc=Marshal.AllocHGlobal(136);
        Marshal.Copy(new byte[136],0,desc,136);
        Marshal.WriteInt32(desc,136);Marshal.WriteInt16(desc,4,1);
        Marshal.WriteInt16(desc,8,(short)vid);Marshal.WriteInt16(desc,10,(short)pid);
        Marshal.WriteInt16(desc,12,6);Marshal.WriteInt16(desc,14,15);
        Marshal.WriteInt32(desc,28,32767);Marshal.WriteInt32(desc,32,63);
        uint id=SDL_AttachVirtualJoystick(desc);Marshal.FreeHGlobal(desc);
        Assert(id!=0,"attach");
        IntPtr j=SDL_OpenJoystick(id),p=SDL_OpenGamepad(id);
        Assert(j!=IntPtr.Zero&&p!=IntPtr.Zero,"open");
        try{
            int actual=SDL_GetGamepadTypeForID(id),real=SDL_GetRealGamepadTypeForID(id);
            Console.WriteLine("SDL "+vid.ToString("X4")+":"+pid.ToString("X4")+" type="+actual+" real="+real);
            Assert(real==type,"unexpected SDL type");
            Report sample;
            System.Threading.Thread.Sleep(550);
            bool active=pad.Poll(out sample);
            if(type==2){Assert(!SonyPad.Accept(actual)&&!active,"Xbox feedback");return;}
            Assert(active,"real poll");
            Assert(SonyPad.Accept(actual),"PS not accepted");
            int[] check={4096,8192,16384,32768,32,0,16,64,128,256,512,1,2,4,8};
            for(int i=0;i<15;i++){
                SDL_SetJoystickVirtualButton(j,i,1);SDL_UpdateGamepads();
                Assert(SonyPad.Read(p).Keys==check[i],"button "+i);
                Assert(pad.Poll(out sample)&&sample.Keys==check[i],"poll "+i);
                SDL_SetJoystickVirtualButton(j,i,0);SDL_UpdateGamepads();
                Assert(SonyPad.Read(p).Keys==0,"release");
            }
            short[] a={-32768,-32768,24576,32767,32767,-32768};
            for(int i=0;i<6;i++)SDL_SetJoystickVirtualAxis(j,i,a[i]);
            SDL_UpdateGamepads();
            var t=SonyPad.Read(p);
            Assert(t.LX==-32768&&t.LY==32767&&t.RX==24576&&t.RY==-32767,"axes");
            Assert(t.LT==255&&t.RT==0,"triggers");
            short[] resting={1200,-900,1900,1800,-32768,-32768};
            for(int i=0;i<6;i++)SDL_SetJoystickVirtualAxis(j,i,resting[i]);
            SDL_UpdateGamepads();
            Assert(pad.Poll(out sample)&&!sample.Idle()&&sample.FilterSticks().Idle(),"SDL idle jitter");
            SDL_SetJoystickVirtualAxis(j,2,-25000);SDL_UpdateGamepads();
            Assert(pad.Poll(out sample)&&sample.FilterSticks().RX<-20000&&
                sample.FilterSticks().LX==0,"SDL independent sticks");
        }finally{SDL_CloseGamepad(p);SDL_CloseJoystick(j);SDL_DetachVirtualJoystick(id);Report empty;Assert(!pad.Poll(out empty),"unplug");}
    }
    static int Main(){try{Run();return 0;}catch(Exception e){Console.Error.WriteLine(e);return 1;}}
    static void CheckSticks(){
        Assert(new Report{LX=3276,RY=-3276}.FilterSticks().Idle(),"10 percent inside");
        Assert(new Report{LX=3278,RY=-3278}.FilterSticks().LX==1,"smooth outer edge");
        Assert(new Report{LX=2200,LY=-2200,RX=1,RY=0}.FilterSticks().Idle(),"diagonal inside");
        var diagonal=new Report{LX=2400,LY=-2400,RX=-3000,RY=2000}.FilterSticks();
        Assert(diagonal.LX>0&&diagonal.LY==-diagonal.LX&&diagonal.RX<0&&diagonal.RY>0,"diagonal outside");
        Assert(Math.Abs(2*diagonal.RX+3*diagonal.RY)<=2,"diagonal direction");
        var mixed=new Report{LX=16000,LY=0,RX=900,RY=-800,Keys=4096,LT=1,RT=255};
        var first=mixed.WithFaceButtons(true).FilterSticks();
        Assert(first.LX==14137&&first.LY==0&&first.RX==0&&first.RY==0&&first.Keys==8192&&first.LT==1&&first.RT==255,
               "right at rest, preserve triggers and swap");
        var second=new Report{LX=900,LY=-800,RX=0,RY=-16000,Keys=4096}.FilterSticks();
        Assert(second.LX==0&&second.LY==0&&second.RX==0&&second.RY==-14137&&second.Keys==4096,"left at rest");
        Assert(mixed.LX==16000&&mixed.RX==900,"no raw input mutation");
        var corner=new Report{LX=-32768,LY=-32768,RX=32767,RY=32767};
        Assert(corner.FilterSticks().SameAs(corner),"no overflow or corner clipping");
        Assert(new Report{LX=3278}.FilterSticks().Preview().Contains("左"),"small transmitted input visible");
        int prior=-32768;
        for(int i=-32768;i<32768;i++){
            var v=new Report{LX=(short)i,RY=(short)i}.FilterSticks();
            if(v.LX<prior||Math.Abs((int)v.LX)>Math.Abs(i)||v.LX*i<0||v.LX!=v.RY||v.LY!=0||v.RX!=0)
                throw new Exception("sensitivity curve "+i);
            if(Math.Abs(i)<=3276&&v.LX!=0)throw new Exception("noise below 10 percent");
            if(i==-32768&&v.LX!=i)throw new Exception("negative limit");
            prior=v.LX;
        }
        Assert(prior==32767,"positive limit");
        Console.WriteLine("PASS fixed radial filter, 65536 signed input levels, both endpoints and both sticks");
        Func<bool> yes=delegate{return true;};
        Output o=null;
        using(var gate=new Gate(delegate{return o=new Output();})){
            var jitter=new Report{LX=1000,LY=-600,RX=83,RY=2300};
            var held=new Report{LX=9000};
            gate.Tick(true,true,true,yes,held);
            gate.Tick(true,true,true,yes,held);
            Assert(gate.WaitingForRelease&&o.sent.Idle(),"held stick stays blocked on focus even after scaling");
            for(int i=0;i<1000;i++){
                jitter.LX=(short)-jitter.LX;
                gate.Tick(true,true,true,yes,jitter);
            }
            Assert(o.sentCount==1&&!gate.WaitingForRelease&&o.sent.Idle(),"no repeated idle frames");
            gate.Tick(true,true,true,yes,mixed);
            Assert(o.sentCount==2&&o.sent.SameAs(mixed.FilterSticks()),"exactly one application of filter");
            gate.Tick(true,true,true,yes,jitter);
            gate.Tick(true,true,true,yes,jitter);
            Assert(o.sentCount==3&&o.sent.Idle(),"one release");
            Assert(!gate.Tick(true,true,true,delegate{return false;},jitter)&&o.disposed,"focus loss while idle");
            foreach(var pressed in new[]{new Report{LX=5000},new Report{LY=-5000},new Report{RX=2600,RY=-2600},
                new Report{LT=29},new Report{RT=1},new Report{Keys=8192}}){
                for(int i=0;i<5;i++)gate.Tick(true,true,true,yes,pressed);
                Assert(gate.WaitingForRelease&&o.sentCount==1&&o.sent.Idle(),"small held input is not replayed");
                gate.Tick(true,true,true,yes,jitter);
                Assert(!gate.WaitingForRelease&&o.sentCount==1,"release inside fixed deadzone");
                for(int i=0;i<5;i++)gate.Tick(true,true,true,yes,pressed);
                Assert(o.sentCount==2&&o.sent.SameAs(pressed.FilterSticks())&&!o.sent.Idle(),"one press until release");
                gate.Tick(true,true,true,yes,jitter);
                Assert(o.sentCount==3&&o.sent.Idle(),"one matching release");
                Assert(!gate.Tick(false,true,true,yes,jitter)&&o.disposed,"pause disconnects");
            }
        }
        Console.WriteLine("PASS idle drift, held input, single release, focus and pause");
    }
    static void CheckLanguage(){
        var report=new Report{LX=10000, RY=-10000};
        var sample=new MonitorState{Driver=new BusNotFoundException().Caption,Device="DualSense",Input=report};
        sample.Describe(true,false,new UiMessage());
        Ui.English=true;
        Assert(sample.Status.Value.Contains("driver")&&sample.Driver.Value.Contains("not found")&&sample.Detail.Value.Contains("ViGEmBus"),"driver language");
        Assert(sample.Pad.Contains("DualSense")&&sample.Preview.Contains("Left stick")&&sample.Preview.Contains("Right stick"),"preview language");
        sample.Ready=true;
        sample.Describe(true,false,new UiMessage());
        Assert(sample.Status.Value.Contains("Silver Palace"),"waiting for game");
        sample.Live=true;
        sample.Describe(true,true,new UiMessage());
        Assert(sample.Detail.Value.Contains("triggers"),"explain held triggers");
        Ui.English=false;
        Assert(sample.Detail.Value.Contains("トリガー")&&sample.Preview.Contains("左")&&sample.Driver.Value.Contains("見つかりません"),"same sample switches to Japanese");
        Ui.English=true;
        sample.Describe(true,false,new UiMessage());
        Assert(sample.Status.Value.Contains("Xbox 360"),"active mapping");
        sample.Describe(false,false,new UiMessage());
        Assert(sample.Status.Value=="Paused","paused mapping");
        sample.Input=null;sample.Device="";
        sample.Describe(true,false,new UiMessage());
        Assert(sample.Pad.Contains("Not connected")&&sample.Preview.Contains("USB")&&sample.Detail.Value.Contains("DualSense"),"disconnected");
        Ui.English=false;
        Console.WriteLine("PASS cached connection, drift preview, missing driver, pause and trigger prompts switch languages");
    }
    static void Run(){
        CheckLanguage();
        CheckSticks();
        Assert(Marshal.SizeOf(typeof(Report))==12,"XUSB ABI");
        for(int mask=0;mask<=65535;mask++){
            Report original=new Report{Keys=(ushort)mask,LT=127,RT=202,LX=-20,LY=8,RX=17,RY=-111};
            var swapped=original.WithFaceButtons(true);
            int expected=(mask&0xcfff)|((mask&4096)<<1)|((mask&8192)>>1);
            if(swapped.Keys!=expected||swapped.LT!=127||swapped.RT!=202||swapped.LX!=-20||swapped.LY!=8||swapped.RX!=17||swapped.RY!=-111||
               swapped.WithFaceButtons(true).Keys!=mask||original.WithFaceButtons(false).Keys!=mask)throw new Exception("face mask "+mask);
        }
        Assert(Report.Map(1,0,0,0,0,0,0).WithFaceButtons(true).Preview().Trim()=="B","cross is B");
        Assert(Report.Map(2,0,0,0,0,0,0).WithFaceButtons(true).Preview().Trim()=="A","circle is A");
        Assert(Report.Map(0,0,0,0,0,16384,0).LT==128,"half trigger");
        Assert(Game.Matches(@"D:\Game\SilverPalace\Binaries\Win64\"+Game.Standard,""),"game");
        Assert(!Game.Matches(@"D:\Other\"+Game.Standard,""),"same name outside game");
        Assert(!Game.Matches("SilverPalaceLauncherGlobal.exe",""),"launcher");
        Assert(!Game.Matches("Other-Win64-Shipping.exe",""),"other");
        Assert(!Game.Matches(@"C:\Other\"+Game.Standard,@"D:\Game\"+Game.Standard),"wrong location");
        Assert(Game.Matches(@"D:\Game\SilverPalaceClient.exe",@"d:\game\silverpalaceclient.exe"),"selected");
        Assert(!Game.Allowed("SilverPalacePad.exe"),"self");
        Output o=null;
        var r=new Report{Keys=4096};Func<bool> yes=delegate{return true;};
        using(var gate=new Gate(delegate{return o=new Output();})){
            for(int i=0;i<15;i++)Assert(!gate.Tick((i&1)>0,(i&2)>0,(i&4)>0,delegate{return (i&8)>0;},r)&&o==null,"guard "+i);
            int calls=0;
            Assert(!gate.Tick(true,true,true,delegate{return ++calls==1;},r)&&o.disposed,"lost during add");
            for(int i=0;i<4;i++){
                Assert(gate.Tick(true,true,true,yes,r)&&o.sent.Keys==0,"start neutral");
                Assert(gate.Tick(true,true,true,yes,r)&&o.sent.Keys==0,"held on focus");
                Assert(gate.Tick(true,true,true,yes,new Report{LX=500})&&!gate.WaitingForRelease,"release");
                Assert(gate.Tick(true,true,true,yes,r)&&o.sent.Keys==4096,"send");
                Assert(!gate.Tick(i!=0,i!=1,i!=2,delegate{return i!=3;},r)&&o.disposed,"release "+i);
            }
            gate.Tick(true,true,true,yes,r);gate.Tick(true,true,true,yes,new Report());
            calls=0;Assert(!gate.Tick(true,true,true,delegate{return ++calls==1;},r)&&o.disposed,"lost before sending");
            gate.Tick(true,true,true,yes,r);gate.Tick(true,true,true,yes,new Report());o.fail=true;
            try{gate.Tick(true,true,true,yes,r);}catch(Exception e){Assert(e.Message=="disconnect","error");}
            Assert(o.disposed,"release after failure");
        }
        using(var pad=new SonyPad()){
            Report initial;if(pad.Poll(out initial))throw new Exception("Disconnect physical PS gamepad before testing.");
            Fake(pad,0x54C,0xCE6,6);Fake(pad,0x54C,0x9CC,5);Fake(pad,0x45E,0x28E,2);
            Report state;Console.WriteLine("Physical PS connected: "+pad.Poll(out state));
        }
        try{using(new Xbox(true)){Console.WriteLine("Bus available (no device created)");}}
        catch(Exception e){Console.WriteLine(e.Message);Assert(e.Message.Contains("ViGEmBus"),"Vigem load");}
        Console.WriteLine("PASS "+checks);
    }
}
