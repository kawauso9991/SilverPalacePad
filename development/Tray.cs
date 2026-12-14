using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;

static partial class Program {
    static Resident settings;
    static Forms.NotifyIcon tray;
    static Forms.ContextMenuStrip menu;
    static Forms.ToolStripMenuItem openItem,pauseItem,swapItem,autoItem,exitItem,exitOff;
    static Drawing.Icon notifyIcon;
    static bool quitting,endingSession,leaveInstaller;
    enum CloseAction { Close, Hide, Wait }
    static CloseAction DecideClose(bool ending,bool explicitExit,bool resident,bool preparing,bool detach){
        if(ending)return CloseAction.Close;
        if(!explicitExit&&resident)return CloseAction.Hide;
        if(preparing&&!detach)return CloseAction.Wait;
        return CloseAction.Close;
    }
    static void OpenWindow(){
        if(closing||(quitting&&!closeWhenDone))return;
        if(!w.IsVisible)w.Show();
        if(w.WindowState==WindowState.Minimized)w.WindowState=WindowState.Normal;
        w.Activate();
        session.Hidden=false;
    }
    static void SyncOptions(){
        if(settings==null)return;
        Get<CheckBox>("SwapButtons").IsChecked=settings.Swap;
        Get<CheckBox>("AutoLaunch").IsChecked=settings.Enabled;
        Get<CheckBox>("AutoLaunch").IsEnabled=settings.Installed&&!closeWhenDone;
        Get<CheckBox>("SwapButtons").IsEnabled=!closeWhenDone;
        Get<Button>("TrayMenu").IsEnabled=!closeWhenDone;
        Get<Button>("LanguageToggle").IsEnabled=!closeWhenDone;
        Get<Button>("TrayMenu").Visibility=settings.Enabled?Visibility.Visible:Visibility.Collapsed;
        Label("Mapping",settings.Swap?"○ → A　　 × → B　　 □ → X　　 △ → Y":"× → A　　 ○ → B　　 □ → X　　 △ → Y");
        Label("TrayHelp",settings.Enabled?Ui.Pick("「×」でトレイにしまいます。終了方法は「トレイメニュー」で選べます。","Close the window to keep the app in the tray. Use Tray menu to quit."):Ui.Pick("「×」でアプリを終了します。次回はショートカットから起動できます。","Closing the window quits the app. Use a shortcut to open it again."));
        Label("SettingsNote",settings.Enabled&&!settings.WindowsEnabled?Ui.Pick("Windows のスタートアップで無効になっています。Windows の設定も確認してください。","Windows has disabled automatic startup. Check Startup apps in Windows Settings."):settings.Error);
        Get<Button>("Pause").Content=session.Armed?Ui.Pick("一時停止","Pause"):Ui.Pick("再開","Resume");
        if(menu==null)return;
        openItem.Text=Ui.Pick("画面を開く","Open settings");
        swapItem.Text=Ui.Pick("○ と × を入れ替える","Swap ○ and ×");
        autoItem.Text=Ui.Pick("サインイン時に起動して常駐する","Start at sign-in and stay in the tray");
        exitOff.Text=Ui.Pick("常駐をオフにして終了","Turn off auto-start and quit");
        pauseItem.Text=session.Armed?Ui.Pick("一時停止","Pause"):Ui.Pick("再開","Resume");
        swapItem.Checked=settings.Swap;
        autoItem.Checked=settings.Enabled;
        exitItem.Text=settings.Enabled?Ui.Pick("今回は終了","Quit for this session"):Ui.Pick("終了","Quit");
        exitOff.Visible=settings.Enabled;
        exitOff.Enabled=exitItem.Enabled=autoItem.Enabled=swapItem.Enabled=pauseItem.Enabled=!closeWhenDone;
        if(tray==null)return;
        tray.Text=Ui.Title+(session.Armed?"":Ui.Pick("（一時停止中）"," (paused)"));
        tray.Visible=settings.Enabled;
    }
    static void Change(Action action){
        if(closeWhenDone||quitting)return;
        try{action();SyncOptions();}
        catch(Exception){
            OpenWindow();SyncOptions();
            Label("SettingsNote",Ui.Pick("設定を保存できません。Windows の設定とアプリのインストール先を確認してください。","Cannot save settings. Check Windows settings and the installation folder."));
        }
    }
    static void TogglePause(){
        Change(delegate{settings.SetPause(session.Armed);session.Armed=!settings.Paused;});
    }
    static void ToggleSwap(){
        Change(delegate{settings.SetSwap(!settings.Swap);session.Swap=settings.Swap;});
    }
    static void ToggleAuto(){
        Change(delegate{
            if(settings.Enabled)OpenWindow();
            settings.SetEnabled(!settings.Enabled);
        });
    }
    static void ExitApp(bool turnOff){
        if(quitting||closeWhenDone)return;
        try{
            if(turnOff)settings.SetEnabled(false);
            else settings.StopForSession();
        }catch(Exception){
            OpenWindow();SyncOptions();Label("SettingsNote",Ui.Pick("終了の設定を保存できませんでした。もう一度お試しください。","Could not save your exit preference. Try again."));return;
        }
        if(driverBusy&&installing)OpenWindow();
        quitting=true;
        w.Close();
    }
    static Forms.ToolStripMenuItem MenuItem(string text,Action handler){
        var item=new Forms.ToolStripMenuItem(text);
        item.Click+=delegate{w.Dispatcher.BeginInvoke(handler);};
        menu.Items.Add(item);
        return item;
    }
    static void CreateTrayMenu(){
        menu=new Forms.ContextMenuStrip{ShowImageMargin=false,ShowCheckMargin=true};
        openItem=MenuItem("",OpenWindow);
        pauseItem=MenuItem("",TogglePause);
        menu.Items.Add(new Forms.ToolStripSeparator());
        swapItem=MenuItem("",ToggleSwap);
        autoItem=MenuItem("",ToggleAuto);
        menu.Items.Add(new Forms.ToolStripSeparator());
        exitItem=MenuItem("",delegate{ExitApp(false);});
        exitOff=MenuItem("",delegate{ExitApp(true);});
    }
    static void SetupTray(){
        notifyIcon=new Drawing.Icon(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"pad.ico"),Forms.SystemInformation.SmallIconSize);
        CreateTrayMenu();
        tray=new Forms.NotifyIcon{Icon=notifyIcon,Text=Ui.Title,ContextMenuStrip=menu};
        tray.MouseClick+=delegate(object sender,Forms.MouseEventArgs e){
            if(e.Button==Forms.MouseButtons.Left)w.Dispatcher.BeginInvoke(new Action(OpenWindow));
        };
        var menuButton=Get<Button>("TrayMenu");
        menuButton.Click+=delegate{
            if(!settings.Enabled||menu.Visible)return;
            var anchor=menuButton.PointToScreen(new Point(menuButton.ActualWidth,0));
            menu.Show(new Drawing.Point((int)Math.Round(anchor.X),(int)Math.Round(anchor.Y)),Forms.ToolStripDropDownDirection.AboveLeft);
        };
        Get<Button>("LeaveInstaller").Click+=delegate{
            if(!closeWhenDone||pendingJob==null||!pendingJob.StillRunning)return;
            leaveInstaller=true;
            Resident.Log(Ui.Pick("WinGet の完了を待たずにアプリを終了しました。","Closed the app while WinGet was still running."));
            w.Close();
        };
        Get<CheckBox>("AutoLaunch").Click+=delegate{ToggleAuto();};
        Get<CheckBox>("SwapButtons").Click+=delegate{ToggleSwap();};
        Get<Button>("LanguageToggle").Click+=delegate{ChangeLanguage();};
        Get<Button>("Pause").Click+=delegate{TogglePause();};
        w.IsVisibleChanged+=delegate{session.Hidden=!w.IsVisible;};
        w.StateChanged+=delegate{session.Hidden=w.WindowState==WindowState.Minimized||!w.IsVisible;};
        ApplyLanguage(Ui.English);
    }
    static void DisposeTray(){
        if(tray!=null){tray.Visible=false;tray.Dispose();tray=null;}
        if(menu!=null)menu.Dispose();
        if(notifyIcon!=null)notifyIcon.Dispose();
    }
    static void RunWindow(Application app,EventWaitHandle show,bool automatic){
        app.ShutdownMode=ShutdownMode.OnMainWindowClose;
        app.MainWindow=w;
        app.SessionEnding+=delegate{endingSession=true;};
        w.Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){
            switch(DecideClose(endingSession,quitting||closeWhenDone,settings.Enabled&&tray!=null&&tray.Visible,
                driverBusy&&installing,leaveInstaller)){
                case CloseAction.Hide:e.Cancel=true;w.Hide();return;
                case CloseAction.Wait:
                    e.Cancel=true;closeWhenDone=true;SyncOptions();Refresh();return;
                default:closing=true;return;
            }
        };
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(90)};
        int lastCheck=Environment.TickCount;
        timer.Tick+=delegate{
            if(show.WaitOne(0))OpenWindow();
            if(unchecked(Environment.TickCount-lastCheck)>=60000){
                lastCheck=Environment.TickCount;
                settings.Maintain();SyncOptions();
            }
            if(!session.Hidden)Refresh();
            int ms=session.Hidden?240:90;
            if(timer.Interval.TotalMilliseconds!=ms)timer.Interval=TimeSpan.FromMilliseconds(ms);
        };
        try{
            SetupTray();
            if(automatic&&(!settings.Enabled||!tray.Visible))return;
            if(automatic)session.Hidden=true;else w.Show();
            timer.Start();
            app.Run();
        }finally{
            closing=true;timer.Stop();DisposeTray();
        }
    }
}
