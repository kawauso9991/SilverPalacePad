using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
class QuickStartTests {
    static int count;
    static void Assert(bool ok,string name){
        if(!ok)throw new Exception(name);
        count++;
    }
    static void Main(){
        System.Threading.Thread.CurrentThread.CurrentUICulture=System.Globalization.CultureInfo.GetCultureInfo("en-US");
        const string version="1.2.0";
        Assert(Ui.Resolve(null,"en")&&Ui.Resolve(null,"de")&&!Ui.Resolve(null,"ja"),"Windows UI fallback");
        Assert(!Ui.Resolve("ja","en")&&Ui.Resolve("en","ja"),"stored choice overrides Windows");
        Assert(!Ui.Resolve("bad","ja")&&Ui.Resolve("bad","en"),"invalid choice uses Windows");
        Assert(Ui.Title.Contains("Silver Palace"),"English title on first use");
        int setups=0,opens=0;
        string current=null;
        Func<string> check=delegate{return current;};
        Action install=delegate{setups++;current=version;};
        Action<bool> start=delegate(bool prepare){
            if(prepare!=(setups>0))throw new Exception("wrong startup flags");opens++;
        };
        QuickStart.Dispatch(version,check,install,start);
        Assert(setups==1&&opens==1,"first run");
        foreach(string prior in new[]{version,"1.2.1","2.0.0"}){
            current=prior;setups=opens=0;
            QuickStart.Dispatch(version,check,install,start);
            Assert(setups==0&&opens==1,"no downgrade or reinstall");
        }
        foreach(string prior in new[]{"1.0.0","1.1.0","1.1.1","1.1.2"}){
            current=prior;setups=opens=0;
            QuickStart.Dispatch(version,check,install,start);
            Assert(setups==1&&opens==1,"update legacy version "+prior);
        }
        current=null;setups=opens=0;
        try{QuickStart.Dispatch(version,check,delegate{setups++;},start);}catch(InvalidOperationException){}
        Assert(setups==1&&opens==0,"incomplete setup");
        current="invalid";setups=opens=0;
        try{QuickStart.Dispatch(version,check,install,start);}catch(InvalidOperationException ex){
            Assert(ex.Message.Contains("version")&&ex.Message.Contains("installer"),"launcher must explain recovery in English");
        }
        Assert(setups==0&&opens==0,"unknown version");
        Ui.English=false;
        try{QuickStart.Dispatch(version,check,install,start);}catch(InvalidOperationException ex){
            Assert(ex.Message.Contains("インストーラー"),"launcher gives Japanese instructions");
        }
        using(var data=new MemoryStream(Encoding.ASCII.GetBytes("abc"))){
            const string checksum="BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD";
            Assert(QuickStart.Matches(data,checksum),"file hash");
            data.Position=0;data.WriteByte(65);data.Position=0;
            Assert(!QuickStart.Matches(data,checksum),"changed content");
        }
        Console.WriteLine("PASS launcher "+count);
    }
}
