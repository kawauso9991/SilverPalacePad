param([string]$ToolPath)
$ErrorActionPreference='Stop'
$project=$PSScriptRoot
$verify=Join-Path $project 'sign-file.ps1'
if(!(Test-Path $verify)){throw '署名検証機能がありません。'}
# No signing key, time stamp requests or changes to Windows trust stores.
function Assert-ReleaseFailure([scriptblock]$Action,[string]$Pattern){
    try{ & $Action }catch{
        if($_.Exception.Message -notmatch $Pattern){throw}
        Write-Output "PASS $Pattern"
        return
    }
    throw "失敗が必要な検証が成功しました。 $Pattern"
}
$untrusted=Join-Path $project 'vendor\SDL3.dll'
$oldhash=(Get-FileHash $untrusted).Hash
Assert-ReleaseFailure { & $verify -Mode Verify -File $untrusted -Thumbprint ('0'*40) -ToolPath $ToolPath } '署名を検証できません'
Assert-ReleaseFailure { & $verify -Mode Check -Thumbprint ('0'*40) -ToolPath $ToolPath -TimestampUrl 'https://example.invalid/' } '証明書がありません'
Assert-ReleaseFailure { & $verify -Mode Check -Thumbprint ('0'*40) -ToolPath $ToolPath -TimestampUrl 'file:///bad' } 'タイムスタンプ'
Assert-ReleaseFailure { & $verify -Mode Check -Thumbprint ('0'*40) -ToolPath $untrusted -TimestampUrl 'https://example.invalid/' } 'SignTool'
Assert-ReleaseFailure { & "$project\build.ps1" -SignedSetup -ToolPath $ToolPath -Thumbprint ('0'*40) -TimestampUrl 'https://example.invalid/' } '証明書がありません'
if((Get-FileHash $untrusted).Hash -ne $oldhash){throw 'DLL が変更されました。'}
$known=Get-AuthenticodeSignature -LiteralPath $ToolPath
& $verify -Mode Verify -File $ToolPath -Thumbprint $known.SignerCertificate.Thumbprint -ToolPath $ToolPath
Write-Output 'PASS Microsoft の署名とタイムスタンプ'
Assert-ReleaseFailure { & $verify -Mode Verify -File $ToolPath -Thumbprint ('0'*40) -ToolPath $ToolPath } '署名を検証できません'
Assert-ReleaseFailure { & "$project\build.ps1" -Setup -Thumbprint ('0'*40) } 'SignedSetup'
Assert-ReleaseFailure { & $verify -Mode Check -Thumbprint ('0'*40) -ToolPath $ToolPath -TimestampUrl 'https://user:pin@example.invalid/' } 'タイムスタンプ'
Assert-ReleaseFailure { & $verify -Mode Check -Thumbprint 'abc' -ToolPath $ToolPath -TimestampUrl 'https://example.invalid/' } '拇印'
$job=Join-Path $project ('obj\sign-'+[guid]::NewGuid().ToString('N'))
$inputs=@{
    Mode='Sign'; ToolPath=$ToolPath; Thumbprint=('0'*40); TimestampUrl='https://example.invalid/'
    BuildRoot=$job; Installer="$job\dist\SilverPalacePad-Setup-1.2.0-x64.exe"
}
Assert-ReleaseFailure { & $verify @inputs -File $untrusted } '署名対象は今回'
$otherJob=Join-Path $project ('obj\sign-'+[guid]::NewGuid().ToString('N'))
Assert-ReleaseFailure { & $verify @inputs -File "$otherJob\bin\SilverPalacePad.exe" } '署名対象は今回'
Assert-ReleaseFailure { & $verify @inputs -File "$job\dist\SilverPalacePad-Setup-9.9.9-x64.exe" } '署名対象は今回'
New-Item -ItemType Directory -Path "$job\dist" -Force | Out-Null
Copy-Item -LiteralPath $untrusted -Destination "$job\dist\uninst.e32.tmp"
Assert-ReleaseFailure { & $verify @inputs -File "$job\dist\uninst.e32.tmp" } '証明書がありません'
if((Get-FileHash -LiteralPath "$job\dist\uninst.e32.tmp").Hash -ne $oldhash){throw '署名エラー後にファイルが変わりました。'}
$launcher=Join-Path $job 'dist\白銀の城 コントローラー変換を起動.exe'
Copy-Item -LiteralPath $untrusted -Destination $launcher
Assert-ReleaseFailure { & $verify @inputs -File $launcher } '証明書がありません'
Assert-ReleaseFailure { & $verify @inputs -File "$otherJob\dist\白銀の城 コントローラー変換を起動.exe" } '署名対象は今回'
if((Get-FileHash -LiteralPath $launcher).Hash -ne $oldhash){throw '署名エラー後に起動用アプリが変わりました。'}
