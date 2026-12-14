# Silver Palace Controller Converter

[日本語](README.md)　|　English

Use a DualSense or DUALSHOCK 4 as an Xbox 360 controller in **Silver Palace** on Windows. This unofficial app maps input **only while the game is in focus**. Switching away disconnects the virtual controller. Returning to the game reconnects it.

**[Download the English ZIP · 1.2.0 preview](https://github.com/kawauso9991/SilverPalacePad/releases/download/v1.2.0/SilverPalacePad-1.2.0-x64-en.zip)**　·　[Standalone installer](https://github.com/kawauso9991/SilverPalacePad/releases/download/v1.2.0/SilverPalacePad-Setup-1.2.0-x64.exe)

Requires Windows 10 or 11 (x64) and .NET Framework 4.8. You can install the app before installing the game.

## Getting started

1. Right-click the ZIP and select **Extract All**.
2. Open **Start Silver Palace Pad.exe** in the extracted folder. Leave the installer beside it. The launcher checks the installer, runs setup when needed and opens the app.
3. Connect one DualSense or DUALSHOCK 4 via a USB data cable or Bluetooth. Start Silver Palace, switch to the game and release the buttons, sticks and triggers once.

If ViGEmBus is missing, the app uses [WinGet](https://learn.microsoft.com/en-us/windows/package-manager/winget/install) to download and install [ViGEmBus 1.22.0](https://github.com/nefarius/ViGEmBus/releases/tag/v1.22.0). This requires an internet connection and administrator approval. The app leaves an existing driver in place and never restarts your PC automatically.

ViGEmBus is a [discontinued third-party driver](https://docs.nefarius.at/projects/ViGEm/End-of-Life/). To defer driver installation, open the standalone installer and clear **Open the app and install ViGEmBus if needed** on the last screen. Later, use **Install driver** in the app.

<img src="preview-en.png" width="530" alt="English settings before driver installation. Start at sign-in is on and button swapping is off.">

## Updating from 1.0.0 or later

You can update directly. **Leave the app and ViGEmBus installed.** Close the 1.0.0 window with the X. For versions that run in the tray, choose **Tray menu → Quit for this session** (今回は終了). Extract the new ZIP into a separate folder and run **Start Silver Palace Pad.exe**.

Existing settings, the game path and shortcut names are preserved. If you are upgrading from 1.0.0, the new option to start in the system tray at sign-in is on by default.

## Language

Select **English** or **日本語** in the upper-right corner. The app remembers your selection. On first use, the app opens in Japanese if your Windows display language is Japanese and in English otherwise. You can also select a language when you run the standalone installer.

Both ZIPs include the same bilingual app and installer. The launcher file name and the included guide match the ZIP language. Both guides are installed in the app folder.

## Controls

| PlayStation | Default | Swap ○ and × enabled |
| --- | --- | --- |
| × (Cross) | A | B |
| ○ (Circle) | B | A |
| □ (Square) | X | X |
| △ (Triangle) | Y | Y |

**Swap ○ and ×** is off by default. Change it in the app or the tray menu. The app saves your choice. The PS button, touchpad, vibration and motion controls are not supported. Physical Xbox controllers are not remapped.

## Switching back to the keyboard or mouse

The app ignores slight drift near the center of both sticks. No calibration is needed. Release the controller and try moving with the keyboard and looking around with the mouse. If either stops responding, select **Pause**, return to the game and try again. Select **Resume** to use the controller again.

This correction only applies to stick input sent by this app. The game can still read the physical controller or input from other software. Other apps can see the virtual controller while it is connected. **Using the keyboard and mouse alongside the controller in the game has not been verified.**

## System tray

By default, the app starts in the tray at sign-in. Closing the window keeps it running. To reopen it, click the tray icon or use the shortcut on your desktop or Start menu. Right-click the icon or select **Tray menu** in the app.

| Command | What it does |
| --- | --- |
| Pause | Disconnects the virtual controller until you select Resume. |
| Quit for this session | Quits without changing your startup preference. |
| Turn off auto-start and quit | Quits and disables startup at sign-in. |

If you quit while paused, the app will not start at your next sign-in. Use a shortcut to open it and select **Resume**.

## Troubleshooting

- **Game not detected** — Keep the game open and select **Use running game**. You can also use **Choose .exe** to select `SilverPalaceClient-Win64-Shipping.exe` in `SilverPalace\Binaries\Win64`.
- **Driver unavailable** — Update App Installer in the Microsoft Store and select **Check again**. For manual setup, select **Official download page**. If Windows asks for a restart, save your work first.
- **Input registers twice** — Pause mapping and check for other controller mapping tools such as DS4Windows or Steam Input.
- **Waiting for input** — Release all controls. Check for a stick or trigger that still appears active. Some games may not detect a controller connected after launch.

## Windows security

This preview is **unsigned**. [Smart App Control](https://support.microsoft.com/en-us/windows/security/threat-malware-protection/smart-app-control-frequently-asked-questions) on Windows 11 may block it. This setting affects your entire PC. Keep Microsoft Defender Antivirus enabled. If Windows blocks the app or reports a threat, or if file verification fails, stop.

## Uninstalling

Select **Tray menu → Turn off auto-start and quit**. If auto-start is already off, close the window. Open **Settings → Apps → Installed apps** (Apps & features on Windows 10). Search for the original registered name below and select **Uninstall**.

```text
白銀の城 コントローラー変換
```

Uninstalling removes the app, shortcuts and startup entry. The game, shared ViGEmBus driver, button preference, saved game location and logs stay in place. Opening the extracted launcher again reinstalls the app.

## Verification and source

Input and upgrade tests used simulated controllers and version checks. A live install or upgrade to 1.2.0, in-game testing with a physical PlayStation controller and a fresh driver installation with administrator approval are still unverified.

[Release notes and SHA-256 checksums](https://github.com/kawauso9991/SilverPalacePad/releases/tag/v1.2.0) · [Full instructions](development/How%20to%20use.txt) · [Build notes in Japanese](development/README.md)

The installer includes the source, tests and third-party licenses. To extract them without installing the app, place the installer in an empty folder and run the following in PowerShell.

```powershell
tar.exe -xf "SilverPalacePad-Setup-1.2.0-x64.exe" development
```
