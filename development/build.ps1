param(
    [switch]$Setup, [switch]$SignedSetup,
    [string]$ToolPath, [string]$Thumbprint, [string]$TimestampUrl
)
$ErrorActionPreference='Stop'
if($SignedSetup -and $Setup){throw '署名版は -SignedSetup だけを指定してください。'}
if(!$SignedSetup -and ($ToolPath -or $Thumbprint -or $TimestampUrl)){throw '署名には -SignedSetup が必要です。'}
. "$PSScriptRoot\development.ps1"
$signer=Join-Path $PSScriptRoot 'sign-file.ps1'
if($SignedSetup){
    $options=@{ToolPath=$ToolPath; Thumbprint=$Thumbprint; TimestampUrl=$TimestampUrl}
    & $signer -Mode Check @options
    $options.ToolPath=(Get-Item -LiteralPath $ToolPath).FullName
}
Push-Location -LiteralPath $PSScriptRoot
try{
    $fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
    $build=$PSScriptRoot
    if($SignedSetup){
        $build=Join-Path $PSScriptRoot ('obj\sign-'+[guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $build | Out-Null
        Copy-Item -LiteralPath 'setup.iss','pad.ico','使い方.txt','How to use.txt' -Destination $build
    }
    $bin=Join-Path $build 'bin'
    New-Item -ItemType Directory $bin -Force | Out-Null
    $hashes=@{
        'SDL-LICENSE.txt'='1C040B8271B37E5076359F8FD54240E371114112924D2DF81EF87C7D6A1DFDFD'
        'ViGEm-LICENSE.txt'='445B3BCCD103D39CAB7E9B276DD966D60269CF5C44B4B8A118E48BC4C7C4F0DB'
        'SDL3.dll'='6CFFCF8ABEA2D0368AC7685E1E9BDF02A4F8D02BC33F623801F5898DE70C9AA1'
        'ViGEmClient.dll'='00303F99E1968D523FBD08A7C691D60D145B7335059EC593947841D124C10875'
    }
    foreach($file in $hashes.Keys){
        Copy-Item -LiteralPath "vendor\$file" -Destination $bin -Force
        if((Get-FileHash -LiteralPath "$bin\$file" -Algorithm SHA256).Hash -ne $hashes[$file]){
            throw "依存ファイルの SHA-256 が一致しません。 $file"
        }
    }
    Copy-Item -LiteralPath pad.ico -Destination $bin -Force
    Copy-Item App.config "$bin\SilverPalacePad.exe.config" -Force
    $app=Join-Path $bin 'SilverPalacePad.exe'
    & "$fx\csc.exe" /nologo /codepage:65001 /platform:x64 /optimize+ /target:winexe /win32manifest:App.manifest /win32icon:pad.ico /resource:Window.xaml,Window.xaml "/out:$app" /r:"$fx\WPF\PresentationCore.dll" /r:"$fx\WPF\PresentationFramework.dll" /r:"$fx\WPF\WindowsBase.dll" /r:System.Xaml.dll /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll App.cs Ui.cs WindowText.cs Game.cs Pad.cs DriverInstall.cs WinGetPackage.cs Resident.cs PadStartup.cs Tray.cs
    if($LASTEXITCODE){throw 'compile'}
    if(!$Setup -and !$SignedSetup){return}
    $iscc="$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    if(!(Test-Path $iscc)){$iscc="C:\Program Files (x86)\Inno Setup 6\ISCC.exe"}
    $version=(Get-Item -LiteralPath $app).VersionInfo.ProductVersion
    $installer=Join-Path $build "dist\SilverPalacePad-Setup-$version-x64.exe"
    $flags=@('/Q')
    if($SignedSetup){
        foreach($target in @($app,"$bin\SDL3.dll","$bin\ViGEmClient.dll")){
            & $signer -Mode Sign -File $target -BuildRoot $build -Installer $installer @options
        }
        # Inno calls the same hook for its temporary uninstaller and for the final setup.
        function ConvertTo-SignToolArgument([string]$Value){
            if($Value -match '["\r\n]'){throw '署名ツールの引数が不正です。'}
            '$q'+$Value.Replace('$','$$')+'$q'
        }
        $command=@(
            (ConvertTo-SignToolArgument "$PSHOME\pwsh.exe"),'-NoProfile -NonInteractive -File',
            (ConvertTo-SignToolArgument $signer),'-Mode Sign -ToolPath',
            (ConvertTo-SignToolArgument $options.ToolPath),'-Thumbprint',$Thumbprint,
            '-TimestampUrl',(ConvertTo-SignToolArgument $TimestampUrl),
            '-BuildRoot',(ConvertTo-SignToolArgument $build),'-Installer',(ConvertTo-SignToolArgument $installer),'-File $f'
        ) -join ' '
        $flags+=@('/DSignedRelease',"/SSilverPalaceSign=$command")
    }
    & $iscc @flags "$build\setup.iss"
    if($LASTEXITCODE){throw 'setup'}
    if($SignedSetup){
        & $signer -Mode Verify -File $installer @options
    }else{
        Add-DevelopmentArchive -InstallerPath $installer
    }
    Assert-DevelopmentArchive -InstallerPath $installer
    $launch=Join-Path $build 'dist\白銀の城 コントローラー変換を起動.exe'
    $digest=Join-Path $bin 'Setup.sha256'
    [IO.File]::WriteAllText($digest,(Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash,[Text.Encoding]::ASCII)
    & "$fx\csc.exe" /nologo /codepage:65001 /platform:x64 /optimize+ /target:winexe /win32manifest:App.manifest /win32icon:pad.ico "/resource:$digest,Setup.sha256" "/out:$launch" /r:System.Windows.Forms.dll QuickStart.cs Ui.cs PadStartup.cs
    if($LASTEXITCODE -or (Get-Item -LiteralPath $launch).VersionInfo.ProductVersion -ne $version){throw '起動用アプリを作成できませんでした。'}
    if($SignedSetup){
        & $signer -Mode Sign -File $launch -BuildRoot $build -Installer $installer @options
        & $signer -Mode Verify -File $launch @options
    }
    & $launch --verify-package | Out-Null
    if($LASTEXITCODE){throw '起動用アプリのセットアップ照合に失敗しました。'}
    if($SignedSetup){
        $destination=Join-Path $PSScriptRoot 'dist\signed'
        New-Item -ItemType Directory -Path $destination -Force | Out-Null
        $result=Join-Path $destination (Split-Path $installer -Leaf)
        $launchDest=Join-Path $destination (Split-Path $launch -Leaf)
        if((Test-Path -LiteralPath $result) -or (Test-Path -LiteralPath $launchDest)){throw '署名済みの出力先に同名のファイルがあります。'}
        [IO.File]::Move($launch,$launchDest,$false)
        [IO.File]::Move($installer,$result,$false)
        Write-Output $result
    }else{Write-Output $installer}
}finally{Pop-Location}
