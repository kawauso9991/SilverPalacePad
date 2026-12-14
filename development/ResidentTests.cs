using System;
using System.IO;
using System.Globalization;
using System.Diagnostics;
using Microsoft.Win32;

class ResidentTests {
    static int tested;
    static void Check(bool value,string name){
        if(!value)throw new Exception(name);
        tested++;
    }
    static void Main(){
        var token=PadStartup.LogonId();
        Check(!String.IsNullOrEmpty(token)&&token==PadStartup.LogonId(),"logon identity");
        for(int i=0;i<32;i++){
            bool result=PadStartup.Eligible(i&1,(i>>1)&1,(i>>2)&1,(i&8)>0?token:"",token,(i&16)>0);
            Check(result==(i==17),"startup flags "+i);
        }
        Check(!PadStartup.Eligible(null,0,0,"",token,true),"missing preference");
        Check(!PadStartup.Eligible(1,0,null,"",token,true),"unreadable pause");
        Check(!PadStartup.Eligible(1,0,0,null,token,true),"no exit flag");
        Check(!PadStartup.Eligible(1,0,0,"","",true),"unknown session");
        Check(PadStartup.Eligible(1,0,0,"FFFF000000000001",token,true),"next logon");
        Check(!PadStartup.Eligible(1,0,0,"invalid",token,true),"damaged exit marker");
        Check(!PadStartup.Eligible(1,0,0,"","invalid",true),"damaged session stamp");
        Check(!PadStartup.Eligible("1",0,0,"",token,true),"malformed");
        Check(!PadStartup.Approved(new byte[]{3,0,0,0}),"disabled by Windows");
        Check(PadStartup.Approved(null)&&PadStartup.Approved(new byte[]{2,0,0,0}),"enabled");
        Check(!PadStartup.Approved(new byte[0])&&!PadStartup.Approved("2"),"unknown OS status");
        string next="",outcome;
        var now=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);
        Check(PadStartup.Reserve(next,now,out outcome),"initial attempt");
        next=outcome;
        Check(!PadStartup.Reserve(next,now.AddMinutes(4),out outcome),"cooldown");
        Check(PadStartup.Reserve(next,now.AddMinutes(5),out outcome),"second");
        Check(PadStartup.Reserve(outcome,now.AddMinutes(10),out next),"third");
        Check(!PadStartup.Reserve(next,now.AddMinutes(20),out outcome),"hour cap");
        Check(PadStartup.Reserve(next,now.AddHours(1),out outcome),"next hour");
        Check(!PadStartup.Reserve("bad",now,out outcome),"invalid history");
        Check(!PadStartup.Reserve(null,now,out outcome),"missing history");
        Check(!PadStartup.Reserve(next,now.AddMinutes(-1),out outcome),"clock rollback");
        string folder=Path.Combine(Path.GetTempPath(),"PadTests");
        string file=Path.Combine(folder,"SilverPalacePad.exe");
        Check(PadStartup.Matches(file,folder+"\\",PadStartup.Product,"Mari","1.1.0","1.1.0"),"installation");
        Check(!PadStartup.Matches(file,folder+"2",PadStartup.Product,"Mari","1.1.0","1.1.0"),"wrong folder");
        Check(!PadStartup.Matches(file,folder,PadStartup.Product,"Mari","1.0.0","1.0.0"),"legacy version");
        Check(!PadStartup.Matches(file,folder,PadStartup.Product,"Mari","1.1.0","1.2.0"),"mismatch");
        Check(!PadStartup.Matches(file,folder,PadStartup.Product,"Other","1.1.0","1.1.0"),"publisher");
        Check(!PadStartup.Matches(file,folder,"Other","Mari","1.1.0","1.1.0"),"title");
        string testKey=@"Software\Mari\SilverPalacePadTest-"+Guid.NewGuid().ToString("N");
        try{
            using(var key=Registry.CurrentUser.CreateSubKey(testKey)){
                Check(PadStartup.UpdateRun(key,true,file)==1,"lost registration");
                Check((string)key.GetValue(PadStartup.Name)=="\""+file+"\" --tray","quoted startup command");
                Check(PadStartup.UpdateRun(key,true,file)==0,"no redundant write");
                key.SetValue(PadStartup.Name,"old");
                Check(PadStartup.UpdateRun(key,true,file)==1,"repair incorrect registration");
                Check(PadStartup.UpdateRun(key,false,file)==1&&key.GetValue(PadStartup.Name)==null,"remove startup");
                Check(PadStartup.UpdateRun(key,false,file)==0,"still off");
            }
        }finally{Registry.CurrentUser.DeleteSubKey(testKey,false);}
        Console.WriteLine("PASS resident policy "+tested);
    }
}
