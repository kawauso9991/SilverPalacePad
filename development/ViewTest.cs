using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Threading;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
class ViewTest {
    // Use a GUI subsystem process with the application's manifest for the WinGet
    // preflight, but do not show a window, place a tray icon or install a driver.
    [STAThread] static int Main(string[] args){
        var utf8=new System.Text.UTF8Encoding(false);
        Console.SetOut(new StreamWriter(Console.OpenStandardOutput(),utf8){AutoFlush=true});
        Console.SetError(new StreamWriter(Console.OpenStandardError(),utf8){AutoFlush=true});
        try{Test(args);return 0;}
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
    static void CheckEnglish(DependencyObject parent){
        foreach(object child in LogicalTreeHelper.GetChildren(parent)){
            var element=child as FrameworkElement;
            if(element==null)continue;
            string text=null;
            var label=element as TextBlock;
            if(label!=null)text=label.Text;
            var control=element as ContentControl;
            if(control!=null&&control.Content is string)text=(string)control.Content;
            if(element.Name!="LanguageToggle"&&!String.IsNullOrEmpty(text)&&System.Text.RegularExpressions.Regex.IsMatch(text,@"[\u3040-\u30ff\u3400-\u9fff]"))
                throw new Exception("Untranslated English control: "+element.Name+" "+text);
            CheckEnglish(element);
        }
    }
    static void CheckBounds(Window w,ScrollViewer root,Size size){
        root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
        if(root.ExtentWidth>root.ViewportWidth+2)throw new Exception("content wider than viewport");
        foreach(string name in new[]{"LanguageToggle","Pause","GameTitle","AppSubtitle","Install","Check","Download","Find","Browse","Reset","TrayMenu","AutoLaunch","SwapButtons","DriftHelp","OtherApps"}){
            var element=(FrameworkElement)w.FindName(name);
            if(element.Visibility!=Visibility.Visible)continue;
            var p=element.TranslatePoint(new Point(0,0),root);
            if(p.X<0||p.X+element.ActualWidth>root.ViewportWidth+2||element.ActualWidth<2)
                throw new Exception("Horizontal clipping: "+name);
        }
        var lang=(Button)w.FindName("LanguageToggle");
        var pause=(Button)w.FindName("Pause");
        var heading=(TextBlock)w.FindName("GameTitle");
        if(heading.TranslatePoint(new Point(heading.ActualWidth,0),root).X>lang.TranslatePoint(new Point(0,0),root).X+1||
             lang.TranslatePoint(new Point(lang.ActualWidth,0),root).X>pause.TranslatePoint(new Point(0,0),root).X+1)
            throw new Exception("title or language controls overlap");
    }
    static void Test(string[] args){
        var a=Assembly.LoadFrom(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SilverPalacePad.exe"));
        var program=a.GetType("Program");
        var flags=BindingFlags.Static|BindingFlags.NonPublic;
        var w=(Window)XamlReader.Load(a.GetManifestResourceStream("Window.xaml"));
        program.GetField("w",flags).SetValue(null,w);
        var session=Activator.CreateInstance(a.GetType("Session"));
        try{
            program.GetField("session",flags).SetValue(null,session);
            var residentType=a.GetType("Resident");
            // Build a display-only settings snapshot. Never change a real preference from ViewTest.
            var model=System.Runtime.Serialization.FormatterServices.GetUninitializedObject(residentType);
            residentType.GetField("Installed").SetValue(model,true);
            residentType.GetField("WindowsEnabled").SetValue(model,true);
            residentType.GetField("Enabled").SetValue(model,true);
            program.GetField("settings",flags).SetValue(null,model);
            var sync=program.GetMethod("SyncOptions",flags);
            program.GetMethod("CreateTrayMenu",flags).Invoke(null,null);
            sync.Invoke(null,null);
            Func<string,Forms.ToolStripMenuItem> item=delegate(string name){
                return (Forms.ToolStripMenuItem)program.GetField(name,flags).GetValue(null);
            };
            var apply=program.GetMethod("ApplyLanguage",flags);
            apply.Invoke(null,new object[]{true});
            if(!w.Title.Contains("Silver Palace")||item("pauseItem").Text.IndexOf("Pause")<0||
                !((Button)w.FindName("Install")).Content.ToString().Contains("Install"))
                throw new Exception("An English user still sees a Japanese window or tray command");
            apply.Invoke(null,new object[]{false});
            if(item("swapItem").Checked||!item("autoItem").Checked||!item("exitOff").Available||
                item("pauseItem").Text!="一時停止"||item("exitItem").Text!="今回は終了"||
                item("exitOff").Text!="常駐をオフにして終了")throw new Exception("tray defaults");
            var trayButton=(Button)w.FindName("TrayMenu");
            var auto=(CheckBox)w.FindName("AutoLaunch");
            var swap=(CheckBox)w.FindName("SwapButtons");
            var map=(TextBlock)w.FindName("Mapping");
            var tray=(TextBlock)w.FindName("TrayHelp");
            foreach(string option in new[]{"LeftZone","RightZone","ResetZones","LeftValue","RightValue","LeftTilt","RightTilt"})
                if(w.FindName(option)!=null)throw new Exception("unexpected calibration control: "+option);
            if(residentType.GetField("Zones")!=null||session.GetType().GetField("Zones")!=null)
                throw new Exception("fixed drift filter must ignore persisted tuning");
            Console.WriteLine("PASS no calibration controls or stored stick options");
            if(trayButton.Visibility!=Visibility.Visible||auto.IsChecked!=true||swap.IsChecked!=false||!map.Text.StartsWith("× → A")||!tray.Text.Contains("トレイにしまいます"))
                throw new Exception("defaults");
            var driver=a.GetType("DriverJob");
            var monitor=session.GetType().GetField("State").GetValue(session);
            // Deterministic preview. The polling thread is never started by this test.
            monitor.GetType().GetField("Device").SetValue(monitor,"");
            var missing=Activator.CreateInstance(a.GetType("BusNotFoundException"));
            monitor.GetType().GetField("Driver").SetValue(monitor,missing.GetType().GetField("Caption").GetValue(missing));
            monitor.GetType().GetMethod("Describe").Invoke(monitor,new object[]{true,false,Activator.CreateInstance(a.GetType("UiMessage"))});
            program.GetField("installed",flags).SetValue(null,Enum.Parse(a.GetType("BusState"),"Missing"));
            program.GetField("winGet",flags).SetValue(null,true);
            program.GetMethod("Label",flags).Invoke(null,new object[]{"Note",""});
            program.GetMethod("ShowPath",flags).Invoke(null,null);
            program.GetMethod("Refresh",flags).Invoke(null,null);
            var icon=new IconBitmapDecoder(new Uri(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"pad.ico")),BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            ((Image)w.FindName("Logo")).Source=icon.Frames[icon.Frames.Count-1];
            var root=(ScrollViewer)w.Content;
            foreach(bool english in new[]{true,false}){
                apply.Invoke(null,new object[]{english});
                if(english){
                    CheckEnglish(root);
                    if(!item("exitOff").Text.Contains("auto-start")||!item("exitItem").Text.Contains("session")||
                       !((TextBlock)w.FindName("Driver")).Text.Contains("not found")||!((Button)w.FindName("LanguageToggle")).Content.Equals("日本語"))
                        throw new Exception("English tray, driver or language selector");
                }else if(!w.Title.Contains("白銀の城")||!((TextBlock)w.FindName("Driver")).Text.Contains("見つかりません")||
                        !((Button)w.FindName("LanguageToggle")).Content.Equals("English"))throw new Exception("restore Japanese");
                CheckBounds(w,root,new Size(404,344));
                foreach(var scale in new double[]{1,1.5,2,2.25,2.5}){
                Size size=new Size(622,759);
                CheckBounds(w,root,size);
                var bmp=new RenderTargetBitmap((int)(size.Width*scale),(int)(size.Height*scale),96*scale,96*scale,PixelFormats.Pbgra32);
                bmp.Render(root);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
                using(var f=File.Create(Path.Combine(args[0],(english?"PreviewEn":"Preview")+(int)(scale*100)+".png")))png.Save(f);
                Console.WriteLine("scale {0} extent {1} x {2} viewport {3}",scale,root.ExtentWidth,root.ExtentHeight,root.ViewportHeight);
                }
            }
            Console.WriteLine("PASS bilingual UI, cached status, language switch, 5 rendering scales and narrow layout");
            residentType.GetField("Enabled").SetValue(model,false);
            residentType.GetField("Swap").SetValue(model,true);
            session.GetType().GetField("Armed").SetValue(session,false);
            sync.Invoke(null,null);
            if(!item("swapItem").Checked||item("autoItem").Checked||item("exitOff").Available||
                item("pauseItem").Text!="再開"||item("exitItem").Text!="終了")throw new Exception("tray after changes");
            Console.WriteLine("PASS tray menu and window share pause, swap and startup settings");
            if(trayButton.Visibility!=Visibility.Collapsed||auto.IsChecked!=false||swap.IsChecked!=true||!map.Text.StartsWith("○ → A")||!map.Text.Contains("× → B")||
               !tray.Text.Contains("アプリを終了"))throw new Exception("changed settings");
            apply.Invoke(null,new object[]{true});
            if(!swap.IsChecked.Value||auto.IsChecked.Value||!map.Text.StartsWith("○ → A")||item("pauseItem").Text!="Resume"||
                item("exitItem").Text!="Quit"||item("exitOff").Available)throw new Exception("switching languages changed user options");
            apply.Invoke(null,new object[]{false});
            var small=new Size(404,344);
            root.Measure(small);root.Arrange(new Rect(small));root.UpdateLayout();
            if(root.ExtentWidth>root.ViewportWidth+2||root.ExtentHeight<=root.ViewportHeight)
                throw new Exception("small viewport");
            residentType.GetField("Enabled").SetValue(model,true);
            sync.Invoke(null,null);
            root.Measure(small);root.Arrange(new Rect(small));root.UpdateLayout();
            foreach(var n in new[]{"Pause","Install","Check","Download","Find","Browse","SwapButtons","AutoLaunch","TrayMenu"}){
                var element=(FrameworkElement)w.FindName(n);
                if(element.Visibility!=Visibility.Visible)continue;
                var point=element.TranslatePoint(new Point(0,0),root);
                if(point.X<0||point.X+element.ActualWidth>root.ViewportWidth+2)throw new Exception("horizontal clipping: "+n);
            }
            if(auto.TranslatePoint(new Point(auto.ActualWidth,0),root).X>trayButton.TranslatePoint(new Point(0,0),root).X+1)
                throw new Exception("tray menu overlap");
            Console.WriteLine("PASS swapped buttons, tray preferences, narrow window");
            Console.WriteLine(((TextBlock)w.FindName("Status")).Text);
            Console.WriteLine(((TextBlock)w.FindName("Driver")).Text);
            var buttons=new[]{"Pause","Install","Check","Download","Find","Browse","Reset"};
            foreach(var n in buttons)if(w.FindName(n)==null)throw new Exception(n);
            var install=(Button)w.FindName("Install");
            var help=(StackPanel)w.FindName("DriverHelp");
            var progress=(ProgressBar)w.FindName("DriverProgress");
            var check=(Button)w.FindName("Check");
            var hint=(TextBlock)w.FindName("DriverHint");
            var state=session.GetType().GetField("State");
            var snapshot=state.GetValue(session);
            if((bool)snapshot.GetType().GetField("Error").GetValue(snapshot))throw new Exception("SDL failure");
            if(help.Visibility==Visibility.Visible&&hint.Text.Length==0)throw new Exception("driver instructions");
            program.GetField("driverBusy",flags).SetValue(null,true);
            program.GetField("installing",flags).SetValue(null,true);
            program.GetMethod("Refresh",flags).Invoke(null,null);
            if(install.Visibility==Visibility.Visible||check.IsEnabled||progress.Visibility!=Visibility.Visible||help.Visibility!=Visibility.Visible)
                throw new Exception("busy view");
            if(((TextBlock)w.FindName("Detail")).Text.IndexOf("WinGet")<0)throw new Exception("permission advice");
            Console.WriteLine("PASS driver UI checks");
            var decision=program.GetMethod("DecideClose",flags);
            if(decision==null)throw new Exception("Missing shared close guard for installer, tray, repeated clicks and session end");
            for(int mask=0;mask<32;mask++){
                bool ending=(mask&1)!=0,explicitExit=(mask&2)!=0,inTray=(mask&4)!=0,running=(mask&8)!=0,leave=(mask&16)!=0;
                string expected=ending?"Close":!explicitExit&&inTray?"Hide":running&&!leave?"Wait":"Close";
                var actual=decision.Invoke(null,new object[]{ending,explicitExit,inTray,running,leave}).ToString();
                if(actual!=expected)throw new Exception("window close decision "+mask);
            }
            var leaveButton=(Button)w.FindName("LeaveInstaller");
            if(leaveButton.Visibility!=Visibility.Collapsed)throw new Exception("exit choice before waiting");
            var waitingJob=Activator.CreateInstance(driver,new object[]{new Func<bool>(delegate{return false;})});
            program.GetField("pendingJob",flags).SetValue(null,waitingJob);
            program.GetField("closeWhenDone",flags).SetValue(null,true);
            sync.Invoke(null,null);
            program.GetMethod("Refresh",flags).Invoke(null,null);
            if(leaveButton.Visibility!=Visibility.Collapsed||item("exitOff").Enabled||item("exitItem").Enabled||auto.IsEnabled)
                throw new Exception("repeated close during installation");
            driver.GetField("StillRunning").SetValue(waitingJob,true);
            program.GetMethod("Refresh",flags).Invoke(null,null);
            if(leaveButton.Visibility!=Visibility.Visible||!((TextBlock)w.FindName("Detail")).Text.Contains("WinGet"))
                throw new Exception("missing explicit long-running fallback");
            apply.Invoke(null,new object[]{true});
            CheckEnglish(root);
            if(!leaveButton.Content.ToString().Contains("Quit")||((Button)w.FindName("LanguageToggle")).IsEnabled)throw new Exception("wait to exit in English");
            apply.Invoke(null,new object[]{false});
            program.GetField("closeWhenDone",flags).SetValue(null,false);
            program.GetField("pendingJob",flags).SetValue(null,null);
            sync.Invoke(null,null);
            Console.WriteLine("PASS 32 close states, tray exit waits, late explicit exit option");
            program.GetField("driverBusy",flags).SetValue(null,false);
            program.GetField("installing",flags).SetValue(null,false);
            if(args.Length>1&&args[1]=="--verify-source"){
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                var done=new DispatcherFrame();
                var timeout=System.Diagnostics.Stopwatch.StartNew();
                var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(80)};
                var busy=program.GetField("driverBusy",flags);
                timer.Tick+=delegate{if(!(bool)busy.GetValue(null)||timeout.Elapsed.TotalSeconds>110)done.Continue=false;};
                program.GetMethod("CheckDriver",flags).Invoke(null,new object[]{false,true});
                timer.Start();
                Dispatcher.PushFrame(done);
                timer.Stop();
                if((bool)busy.GetValue(null))throw new Exception("driver check timeout");
                string actual=program.GetField("installed",flags).GetValue(null).ToString();
                if(actual=="Missing"){
                    var res=program.GetField("result",flags).GetValue(null);
                    if(res==null||res.GetType().GetField("Status").GetValue(res).ToString()!="Verified"||
                       !check.IsEnabled||install.Visibility!=Visibility.Visible||!hint.Text.Contains("公式配布元を確認"))
                        throw new Exception("WPF preflight: "+hint.Text);
                    Console.WriteLine("PASS WPF preflight: "+hint.Text);
                }else if(actual=="Ready"||actual=="Registered"){
                    if(install.Visibility==Visibility.Visible)throw new Exception("installed driver offered for reinstall");
                    Console.WriteLine("SKIP online preflight, existing driver "+actual);
                }else throw new Exception("driver state is unknown");
            }
        }finally{
            program.GetMethod("DisposeTray",flags).Invoke(null,null);
            ((IDisposable)session).Dispose();
        }
    }
}
