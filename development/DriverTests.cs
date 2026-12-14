using System;
using System.ComponentModel;
using System.Threading;

static class DriverTests {
    static int count;
    static void Check(bool b,string why){
        if(!b)throw new Exception(why);
        count++;
    }
    static void Scenario(string name,BusState before,BusState after,bool available,int code,DriverStatus expected,int calls){
        int runs=0;
        var job=new DriverJob(delegate{return runs==0?before:after;},delegate{return available;},
            delegate{runs++; if(code==1223)throw new Win32Exception(code);return code;},delegate{});
        var result=job.Run();
        Check(runs==calls,name+" count "+runs);
        Check(result.Status==expected,name+" status "+result.Status);
        Check(result.Message().Length>0,name+" user feedback");
    }
    static int Main(string[] args){
        try{
            Thread.CurrentThread.CurrentUICulture=System.Globalization.CultureInfo.GetCultureInfo("en-US");
            foreach(DriverStatus status in Enum.GetValues(typeof(DriverStatus))){
                string message=new DriverResult(status,unchecked((int)0x8A150042)).Message();
                Check(!String.IsNullOrWhiteSpace(message)&&!System.Text.RegularExpressions.Regex.IsMatch(message,@"[\u3040-\u30ff\u3400-\u9fff]"),"English driver advice: "+status);
                if(status==DriverStatus.Failed)Check(message.Contains("0x8A150042"),"WinGet error code in English");
            }
            Ui.English=false;
            foreach(DriverStatus status in Enum.GetValues(typeof(DriverStatus)))
                Check(System.Text.RegularExpressions.Regex.IsMatch(new DriverResult(status).Message(),@"[\u3040-\u30ff\u3400-\u9fff]"),"Japanese driver advice: "+status);
            Check(DriverJob.FromSetup(new[]{"--setup-driver"}),"installer opt-in");
            Check(!DriverJob.FromSetup(new string[0])&&!DriverJob.FromSetup(new[]{"something"})&&!DriverJob.FromSetup(new[]{"--setup-driver","a"}),"regular launch");
            Check(DriverJob.Options=="--exact --id ViGEm.ViGEmBus --version 1.22.0 --source winget --disable-interactivity","specific official package");
            Check(DriverJob.InstallOptions=="install "+DriverJob.Options+" --no-upgrade","no force, upgrade, agreements or automatic reboot");
            const string catalog="{\"Arg\":\"https://cdn.winget.microsoft.com/cache\",\"Identifier\":\"Microsoft.Winget.Source_8wekyb3d8bbwe\",\"Type\":\"Microsoft.PreIndexed.Package\",\"Name\":\"winget\"}";
            Check(WinGetPackage.IsOfficial(catalog),"official source");
            Check(!WinGetPackage.IsOfficial(catalog.Replace("https:","http:")),"insecure source");
            Check(!WinGetPackage.IsOfficial(catalog.Replace("com/cache","com.example.org/cache")),"wrong host");
            Check(!WinGetPackage.IsOfficial(catalog.Replace("Microsoft.Winget","Another.Winget")),"source is just a name");
            Check(!WinGetPackage.IsOfficial("not-json"),"unexpected source format");
            string listing="Name: ViGEm Bus Driver\r\nInstaller:\r\n  Installer Url: "+WinGetPackage.Url+"\n  Installer SHA256: "+WinGetPackage.Hash.ToLowerInvariant()+"\r\n";
            Check(WinGetPackage.IsExpected(listing),"expected upstream");
            Check(!WinGetPackage.IsExpected(listing.Replace("1.22.0","1.22.1")),"wrong version");
            Check(!WinGetPackage.IsExpected(listing.Replace("github.com","example.org")),"unexpected upstream");
            Check(!WinGetPackage.IsExpected(listing.Replace("8922","8923")),"wrong checksum");
            Check(!WinGetPackage.IsExpected(listing.Replace("https:","\u001b[0mhttps:")),"reject decorated values");
            Check(!WinGetPackage.IsExpected(listing+listing),"reject multiple installer sections");
            Check(!WinGetPackage.IsExpected(listing+"  Installer Url: "+WinGetPackage.Url),"reject duplicate installer URL");
            Check(!WinGetPackage.IsExpected(listing.Replace("Installer:","Release Notes:")),"reject unrelated fields");
            Check(!WinGetPackage.IsExpected(listing.Replace("_x64","_\r\nx64")),"reject incomplete fields");
            Check(!WinGetPackage.IsExpected(listing.Replace(".exe",".exe.new")),"no partial URL");
            Check(!WinGetPackage.IsExpected(listing.Replace("8922","08922")),"no partial hash");
            Check(!WinGetPackage.IsExpected(listing.Replace("https","http")),"mandatory HTTPS");
            var missing=BusState.Missing;
            Scenario("source not accepted",missing,missing,true,unchecked((int)0x8A150046),DriverStatus.Agreements,1);
            Scenario("package not accepted",missing,missing,true,unchecked((int)0x8A150041),DriverStatus.Agreements,1);
            Scenario("installed",BusState.Ready,missing,true,0,DriverStatus.Ready,0);
            Scenario("registered",BusState.Registered,missing,true,0,DriverStatus.Registered,0);
            Scenario("uncertain",BusState.Unknown,missing,true,0,DriverStatus.Unknown,0);
            Scenario("no winget",missing,missing,false,0,DriverStatus.Unavailable,0);
            Scenario("installed and active",missing,BusState.Ready,true,0,DriverStatus.Ready,1);
            Scenario("elevation refused",missing,missing,true,1223,DriverStatus.Cancelled,1);
            Scenario("cancelled",missing,missing,true,unchecked((int)0x8a15010c),DriverStatus.Cancelled,1);
            Scenario("reboot required",missing,missing,true,3010,DriverStatus.Restart,1);
            Scenario("winget reboot required",missing,missing,true,unchecked((int)0x8a150109),DriverStatus.Restart,1);
            Scenario("already present",missing,BusState.Registered,true,unchecked((int)0x8a15010d),DriverStatus.Registered,1);
            Scenario("busy",missing,missing,true,unchecked((int)0x8a150102),DriverStatus.Busy,1);
            Scenario("hash mismatch",missing,missing,true,unchecked((int)0x8a150011),DriverStatus.Invalid,1);
            Scenario("download failure",missing,missing,true,unchecked((int)0x8a150008),DriverStatus.DownloadFailed,1);
            Scenario("driver not detected yet",missing,missing,true,0,DriverStatus.Pending,1);
            Scenario("error",missing,missing,true,1603,DriverStatus.Failed,1);
            int checks=0;
            var job=new DriverJob(delegate{return ++checks==1?missing:BusState.Registered;},
                delegate{return true;},delegate{throw new Exception("reinstall");},delegate{});
            Check(job.Run().Status==DriverStatus.Registered,"changed before start");
            checks=0;
            job=new DriverJob(delegate{return ++checks>5?BusState.Ready:missing;},delegate{return true;},delegate{return 0;},delegate{});
            Check(job.Run().Status==DriverStatus.Ready && checks==6,"delayed device");
            DriverJob recursive=null;
            DriverStatus nested=DriverStatus.Unknown;
            var concurrent=new Thread(delegate(){nested=recursive.Run().Status;});
            recursive=new DriverJob(delegate{return missing;},delegate{return true;},delegate{concurrent.Start();concurrent.Join();return 1602;},delegate{});
            Check(recursive.Run().Status==DriverStatus.Cancelled&&nested==DriverStatus.Busy,"concurrent requests");
            Console.WriteLine("Preflight: "+DriverJob.Inspect()+"; WinGet: "+DriverJob.HasWinGet()+". No driver installed by tests.");
            if(args.Length==1&&args[0]=="--verify-source"){
                string path;
                var issue=WinGetPackage.Verify(out path);
                Check(issue==null,issue==null?"official source":issue.Message());
                Console.WriteLine("PASS WinGet app, official source, driver installer URL and SHA-256. No install requested.");
            }
            Console.WriteLine("PASS driver checks "+count);
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
