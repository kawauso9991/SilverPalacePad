param([switch]$Signed)
$ErrorActionPreference='Stop'
$dist=Join-Path $PSScriptRoot 'dist'
if($Signed){$dist=Join-Path $dist 'signed'}
$launcher=Join-Path $dist '白銀の城 コントローラー変換を起動.exe'
$ver=(Get-Item -LiteralPath $launcher).VersionInfo.ProductVersion.Trim()
if($ver -notmatch '^\d+\.\d+\.\d+$'){throw '起動用アプリのバージョンを確認できません。'}
$setup=Join-Path $dist "SilverPalacePad-Setup-$ver-x64.exe"
$help=Join-Path $PSScriptRoot '使い方.txt'
$zip=Join-Path $dist "SilverPalacePad-$ver-x64.zip"
if((Get-Item -LiteralPath $setup).VersionInfo.ProductVersion.Trim() -ne $ver -or
   !(Get-Content -LiteralPath $help -First 1).Contains($ver)){throw 'バージョンが一致しません。'}
foreach($file in $launcher,$setup){
    $meta=(Get-Item -LiteralPath $file).VersionInfo
    if($meta.ProductName.Trim() -ne '白銀の城 コントローラー変換' -or $meta.CompanyName.Trim() -ne 'Mari'){
        throw '製品名または発行元が一致しません。'
    }
}
if($Signed){
    foreach($file in $launcher,$setup){
        if((Get-AuthenticodeSignature -LiteralPath $file).Status -ne 'Valid'){throw '署名を確認できません。'}
    }
}
. "$PSScriptRoot\development.ps1"
Assert-DevelopmentArchive -InstallerPath $setup
& $launcher --verify-package | Out-Null
if($LASTEXITCODE){throw '起動用アプリとインストーラーの組み合わせが異なります。'}
$helpEn=Join-Path $PSScriptRoot 'How to use.txt'
if(!(Get-Content -LiteralPath $helpEn -First 1).Contains($ver)){throw '英語版の使い方の版が一致しません。'}
$zipEn=Join-Path $dist "SilverPalacePad-$ver-x64-en.zip"
if($Signed -and ((Test-Path -LiteralPath $zip) -or (Test-Path -LiteralPath $zipEn))){throw '署名版の同名 ZIP ファイルがあります。'}
function New-PadArchive([string]$OutputPath,[string]$Folder,[string]$LauncherName,[string]$Guide){
    $check=Join-Path $PSScriptRoot ('obj\package-'+[guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $check | Out-Null
    $pending=Join-Path $check 'package.zip'
    $files=[ordered]@{}
    $files[$LauncherName]=$launcher
    $files[[IO.Path]::GetFileName($setup)]=$setup
    $files[[IO.Path]::GetFileName($Guide)]=$Guide
    $archive=[IO.Compression.ZipFile]::Open($pending,[IO.Compression.ZipArchiveMode]::Create,[Text.Encoding]::UTF8)
    try{
        foreach($name in $files.Keys){
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$files[$name],"$Folder/$name")
        }
    }finally{$archive.Dispose()}
    [IO.Compression.ZipFile]::ExtractToDirectory($pending,$check,[Text.Encoding]::UTF8)
    foreach($name in $files.Keys){
        if((Get-FileHash -LiteralPath "$check\$Folder\$name").Hash -ne (Get-FileHash -LiteralPath $files[$name]).Hash){throw $name}
    }
    $starter=Join-Path "$check\$Folder" $LauncherName
    & $starter --verify-package | Out-Null
    if($LASTEXITCODE){throw 'ZIP から展開した起動用アプリで照合できません。'}
    [IO.File]::Move($pending,$OutputPath,!$Signed)
}
New-PadArchive $zip "白銀の城 コントローラー変換 $ver" ([IO.Path]::GetFileName($launcher)) $help
New-PadArchive $zipEn "SilverPalacePad-$ver" 'Start Silver Palace Pad.exe' $helpEn
& "$PSScriptRoot\test-package.ps1" -Signed:$Signed
Get-FileHash -LiteralPath $launcher,$setup,$help,$helpEn,$zip,$zipEn -Algorithm SHA256|ForEach-Object {"$($_.Hash)  $([IO.Path]::GetFileName($_.Path))"}
