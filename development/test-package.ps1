param([switch]$Signed)
$ErrorActionPreference='Stop'
$dist=Join-Path $PSScriptRoot 'dist'
if($Signed){$dist=Join-Path $dist 'signed'}
$jp='白銀の城 コントローラー変換を起動.exe'
$en='Start Silver Palace Pad.exe'
$ver=(Get-Item -LiteralPath "$dist\$jp").VersionInfo.ProductVersion.Trim()
$setup="SilverPalacePad-Setup-$ver-x64.exe"
foreach($english in @($true,$false)){
    if($english){
        $launcher=$en; $guide='How to use.txt'; $base="SilverPalacePad-$ver"
        $zip=Join-Path $dist "SilverPalacePad-$ver-x64-en.zip"
    }else{
        $launcher=$jp; $guide='使い方.txt'; $base="白銀の城 コントローラー変換 $ver"
        $zip=Join-Path $dist "SilverPalacePad-$ver-x64.zip"
    }
    if(!(Test-Path -LiteralPath $zip)){throw "Missing localized ZIP: $zip"}
    $check=Join-Path $PSScriptRoot ('obj\check-zip-'+[guid]::NewGuid().ToString('N'))
    $archive=[IO.Compression.ZipFile]::OpenRead($zip)
    try{
        $names=@($archive.Entries | ForEach-Object {$_.FullName})
        if($names.Count -ne 3 -or (Compare-Object @("$base/$launcher","$base/$setup","$base/$guide") $names -CaseSensitive)){
            throw "Unexpected ZIP entries in $zip"
        }
        if($english -and ($names -match '[^\x20-\x7E]')){throw 'English ZIP requires ASCII paths'}
    }finally{$archive.Dispose()}
    [IO.Compression.ZipFile]::ExtractToDirectory($zip,$check,[Text.Encoding]::UTF8)
    $copy=Join-Path $check $base
    foreach($pair in @(@("$dist\$jp",$launcher),@("$dist\$setup",$setup),@("$PSScriptRoot\$guide",$guide))){
        if((Get-FileHash -LiteralPath $pair[0]).Hash -ne (Get-FileHash -LiteralPath "$copy\$($pair[1])").Hash){throw "ZIP content mismatch: $launcher"}
    }
    & "$copy\$launcher" --verify-package |Out-Null
    if($LASTEXITCODE){throw "Package pairing failed: $launcher"}
    "PASS localized ZIP, exact launcher/installer pair and guide: $launcher"
}
