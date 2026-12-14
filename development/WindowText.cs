using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

static partial class Program {
    static UiMessage gameNote;
    static void SetNote(UiMessage note){
        gameNote=note;
        Label("Note",note);
    }
    static void ChangeLanguage(){
        bool english=!Ui.English;
        bool saved=false;
        try{
            if(settings.Installed){Ui.Save(PadStartup.State,english);saved=true;}
        }catch(Exception){/* Show the new language for this session even if saving failed. */}
        ApplyLanguage(english);
        if(!saved)Label("SettingsNote",Ui.Pick("言語設定を保存できないため、今回だけ切り替えます。","Could not save your language. The change applies to this session only."));
    }
    static void ApplyLanguage(bool english){
        Ui.English=english;
        w.Title=Ui.Title;
        w.FontFamily=new FontFamily(Ui.Pick("Yu Gothic UI","Segoe UI"));
        Get<Button>("LanguageToggle").Content=Ui.Pick("English","日本語");
        Get<Button>("LanguageToggle").ToolTip=Ui.Pick("Switch to English","日本語に切り替える");
        Get<TextBlock>("GameTitle").Text=Ui.Pick("白銀の城","Silver Palace");
        Get<TextBlock>("AppSubtitle").Text=Ui.Pick("コントローラー変換　|　PS → Xbox 360","Controller Converter  ·  PS → Xbox 360");
        Get<TextBlock>("PadHeading").Text=Ui.Pick("PSコントローラー","PlayStation controller");
        Get<TextBlock>("DriftHelp").Text=Ui.Pick("スティックのわずかな傾きは自動で補正します。","Small stick movements near the center are ignored.");
        Get<TextBlock>("DriverHeading").Text=Ui.Pick("仮想パッド用ドライバー","Virtual controller driver");
        Get<TextBlock>("DriverEol").Text=Ui.Pick("ViGEmBus は開発が終了した外部ドライバーです。","ViGEmBus is a third-party driver that is no longer maintained.");
        Get<TextBlock>("GameHeading").Text=Ui.Pick("ゲーム本体","Game executable");
        Get<TextBlock>("StartupText").Text=Ui.Pick("Windows へのサインイン時に自動で起動して常駐する","Start at sign-in and stay in the system tray");
        Get<TextBlock>("OtherApps").Text=Ui.Pick("DS4Windows など他の変換ソフトは終了してください。","Close other controller mapping apps, including DS4Windows.");
        Get<Button>("LeaveInstaller").Content=Ui.Pick("処理を待たずにアプリだけ終了","Quit app and let setup continue");
        Get<CheckBox>("SwapButtons").Content=Ui.Pick("○ と × を入れ替える","Swap ○ and ×");
        Get<Button>("Install").Content=Ui.Pick("自動インストール","Install driver");
        Get<Button>("Check").Content=Ui.Pick("再確認","Check again");
        Get<Button>("Download").Content=Ui.Pick("公式配布ページを開く ↗","Official download page ↗");
        Get<Button>("Find").Content=Ui.Pick("起動中の白銀を登録","Use running game");
        Get<Button>("Browse").Content=Ui.Pick("exe を選ぶ","Choose .exe");
        Get<Button>("Reset").Content=Ui.Pick("自動検出に戻す","Auto-detect");
        Get<Button>("TrayMenu").Content=Ui.Pick("トレイメニュー","Tray menu");
        Label("Note",gameNote);
        ShowPath();
        SyncOptions();
        Refresh();
    }
}
