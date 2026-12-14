using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

// Only use the current user's registered Microsoft App Installer. Do not search
// the working directory or PATH, or launch the executable returned by a download.
static class WinGetPackage {
    const string Family="Microsoft.DesktopAppInstaller_8wekyb3d8bbwe";
    public const string Url="https://github.com/nefarius/ViGEmBus/releases/download/v1.22.0/ViGEmBus_1.22.0_x64_x86_arm64.exe";
    public const string Hash="89220A7865076B342892F98865F3499FB7C4CFD673159E89D352C360FD014C6A";

    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetPackagesByPackageFamily(string family,ref uint count,[Out] IntPtr[] names,ref uint chars,IntPtr buffer);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetPackagePathByFullName(string fullName,ref uint chars,StringBuilder path);

    public static string Resolve(){
        try{
            string alias=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"Microsoft\WindowsApps\winget.exe");
            if(!File.Exists(alias)||(File.GetAttributes(alias)&FileAttributes.ReparsePoint)==0)return null;
            uint count=0,length=0;
            if(GetPackagesByPackageFamily(Family,ref count,null,ref length,IntPtr.Zero)!=122||
               count<1||count>128||length<1||length>65536)return null;
            var names=new IntPtr[count];
            var data=Marshal.AllocHGlobal(checked((int)length*2));
            try{
                if(GetPackagesByPackageFamily(Family,ref count,names,ref length,data)!=0)return null;
                string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"WindowsApps");
                for(int i=0;i<count;i++){
                    string fullName=Marshal.PtrToStringUni(names[i]);
                    if(!fullName.StartsWith("Microsoft.DesktopAppInstaller_",StringComparison.OrdinalIgnoreCase)||
                       !fullName.EndsWith("__8wekyb3d8bbwe",StringComparison.OrdinalIgnoreCase))continue;
                    uint capacity=1024;
                    var path=new StringBuilder((int)capacity);
                    if(GetPackagePathByFullName(fullName,ref capacity,path)!=0)continue;
                    if(!String.Equals(path.ToString(),Path.Combine(root,fullName),StringComparison.OrdinalIgnoreCase))continue;
                    var exe=Path.Combine(path.ToString(),"winget.exe");
                    if(File.Exists(exe)&&(File.GetAttributes(exe)&FileAttributes.ReparsePoint)==0)return exe;
                }
            }finally{Marshal.FreeHGlobal(data);}
        }catch(Exception){return null;}
        return null;
    }

    public static bool IsOfficial(string json){
        if(String.IsNullOrWhiteSpace(json)||json.Length>8192)return false;
        try{
            var obj=new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string,object>;
            return obj!=null&&(string)obj["Name"]=="winget"&&
                (string)obj["Arg"]=="https://cdn.winget.microsoft.com/cache"&&
                (string)obj["Identifier"]=="Microsoft.Winget.Source_8wekyb3d8bbwe"&&
                (string)obj["Type"]=="Microsoft.PreIndexed.Package";
        }catch(Exception){return false;}
    }

    // Asking WinGet for plain English output avoids different formatting when a
    // GUI rather than a terminal is the parent. Only accept a single complete pair.
    public static bool IsExpected(string listing){
        int sections=0,urls=0,digests=0;
        foreach(string raw in (listing??"").Split('\n')){
            string line=raw.Trim();
            if(line=="Installer:"){sections++;continue;}
            if(sections!=1)continue;
            if(line.StartsWith("Installer Url:",StringComparison.OrdinalIgnoreCase)){
                if(line.Substring("Installer Url:".Length).Trim()!=Url)return false;
                urls++;
            }
            if(line.StartsWith("Installer SHA256:",StringComparison.OrdinalIgnoreCase)){
                if(!String.Equals(line.Substring("Installer SHA256:".Length).Trim(),Hash,StringComparison.OrdinalIgnoreCase))return false;
                digests++;
            }
        }
        return sections==1&&urls==1&&digests==1;
    }
    static DriverResult Query(string exe,string args,out string output){
        output="";
        // Only read-only queries are captured. The actual install has its own
        // visible WinGet window and the standard Windows elevation prompt.
        var info=new ProcessStartInfo(exe,args){
            WorkingDirectory=Environment.SystemDirectory,UseShellExecute=false,
            RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true,
            StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
        };
        using(var process=Process.Start(info)){
            if(process==null)return new DriverResult(DriverStatus.Unavailable);
            var stdout=process.StandardOutput.ReadToEndAsync();
            var stderr=process.StandardError.ReadToEndAsync();
            if(!process.WaitForExit(45000)||!stdout.Wait(2000)||!stderr.Wait(2000))
                return new DriverResult(DriverStatus.TimedOut);
            output=stdout.Result;
            if(process.ExitCode!=0)return DriverJob.Failure(process.ExitCode);
            return null;
        }
    }
    public static DriverResult Verify(out string exe){
        exe=Resolve();
        if(exe==null)return new DriverResult(DriverStatus.Unavailable);
        string output;
        var error=Query(exe,"source export --name winget --disable-interactivity --no-vt",out output);
        if(error!=null)return error;
        if(!IsOfficial(output))return new DriverResult(DriverStatus.Source);
        error=Query(exe,"show "+DriverJob.Options+" --no-vt --output-locale en-US",out output);
        if(error!=null)return error;
        if(!IsExpected(output))return new DriverResult(DriverStatus.Invalid);
        return null;
    }
}
