param([string]$Output="$PSScriptRoot\bin",[switch]$VerifySource)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$test=Join-Path $PSScriptRoot 'bin\ViewTest.exe'
& "$fx\csc.exe" /nologo /codepage:65001 /platform:x64 /target:winexe /win32manifest:App.manifest /win32icon:pad.ico "/out:$test" /r:"$fx\WPF\PresentationCore.dll" /r:"$fx\WPF\PresentationFramework.dll" /r:"$fx\WPF\WindowsBase.dll" /r:System.Xaml.dll /r:System.Windows.Forms.dll ViewTest.cs
if($LASTEXITCODE){throw 'compile'}
Copy-Item -LiteralPath App.config -Destination ($test+'.config') -Force
$arguments=@($Output)
if($VerifySource){$arguments+='--verify-source'}
& $test @arguments 2>&1 | ForEach-Object {$_}
if($LASTEXITCODE){throw 'view test failed'}
