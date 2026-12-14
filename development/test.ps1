$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
& .\build.ps1
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /platform:x64 /out:bin\tests.exe Tests.cs Ui.cs Game.cs Pad.cs
if($LASTEXITCODE){throw 'test compile'}
& .\bin\tests.exe
if($LASTEXITCODE){throw 'test failed'}
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /platform:x64 /out:bin\DriverTests.exe /r:System.Web.Extensions.dll DriverTests.cs Ui.cs DriverInstall.cs WinGetPackage.cs Pad.cs
if($LASTEXITCODE){throw 'driver test compile'}
& .\bin\DriverTests.exe
if($LASTEXITCODE){throw 'driver tests failed'}
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /platform:x64 /out:bin\ResidentTests.exe ResidentTests.cs PadStartup.cs
if($LASTEXITCODE){throw 'resident test compile'}
& .\bin\ResidentTests.exe
if($LASTEXITCODE){throw 'resident tests failed'}
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /platform:x64 /main:QuickStartTests /out:bin\QuickStartTests.exe /r:System.Windows.Forms.dll QuickStartTests.cs Ui.cs QuickStart.cs PadStartup.cs
if($LASTEXITCODE){throw 'launcher test compile'}
& .\bin\QuickStartTests.exe
if($LASTEXITCODE){throw 'launcher tests failed'}
