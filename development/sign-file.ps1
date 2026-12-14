param(
    [Parameter(Mandatory)][ValidateSet('Check','Sign','Verify')][string]$Mode,
    [string]$File, [string]$ToolPath, [string]$Thumbprint, [string]$TimestampUrl,
    [string]$BuildRoot, [string]$Installer
)
$ErrorActionPreference='Stop'
if(!$ToolPath -or !(Test-Path -LiteralPath $ToolPath -PathType Leaf) -or
   [IO.Path]::GetFileName($ToolPath) -ne 'signtool.exe'){
    throw 'Microsoft SignTool のパスを指定してください。'
}
$ToolPath=(Get-Item -LiteralPath $ToolPath).FullName
$toolSignature=Get-AuthenticodeSignature -LiteralPath $ToolPath
if($toolSignature.Status -ne 'Valid' -or
   $toolSignature.SignerCertificate.GetNameInfo('SimpleName',$false) -ne 'Microsoft Corporation'){
    throw 'SignTool の Microsoft 署名が無効です。'
}
if($Thumbprint -notmatch '\A[0-9a-fA-F]{40}\z'){throw '証明書の拇印は40桁の16進数で指定してください。'}
if($Mode -eq 'Sign'){
    # Bind every Inno invocation to the current job, including its exact final EXE path.
    if(!$BuildRoot -or !$Installer -or !$File){throw '署名対象の作業フォルダーを特定できません。'}
    $job=[IO.Path]::GetFullPath($BuildRoot)
    $Installer=[IO.Path]::GetFullPath($Installer)
    $File=[IO.Path]::GetFullPath($File)
    if([IO.Path]::GetRelativePath($PSScriptRoot,$job) -notmatch '^obj\\sign-[0-9a-f]{32}$' -or
       [IO.Path]::GetRelativePath($job,$Installer) -notmatch '^dist\\SilverPalacePad-Setup-\d+\.\d+\.\d+-x64\.exe$' -or
       ($File -ne $Installer -and $File -notin @(
           "$job\bin\SilverPalacePad.exe","$job\bin\SDL3.dll","$job\bin\ViGEmClient.dll","$job\dist\白銀の城 コントローラー変換を起動.exe",
           "$job\dist\uninst.e32.tmp","$job\dist\uninst.e64.tmp"))){
        throw '署名対象は今回のビルドの作業用ファイルだけです。'
    }
    foreach($path in @("$PSScriptRoot\obj",$job,[IO.Path]::GetDirectoryName($File),$File)){
        $item=Get-Item -LiteralPath $path -Force
        if(($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $item.LinkType){
            throw 'リンクを含むファイルには署名できません。'
        }
    }
}
if($Mode -ne 'Verify'){
    $uri=$TimestampUrl -as [uri]
    if(!$uri.IsAbsoluteUri -or $uri.Scheme -ne 'https' -or !$uri.Host -or
       $uri.UserInfo -or $uri.Query -or $uri.Fragment -or $TimestampUrl -match '[\s"\\]'){
        throw 'タイムスタンプには発行元指定の HTTPS URL を指定してください。'
    }
    $cert=Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Where-Object Thumbprint -EQ $Thumbprint
    if(!$cert -or !$cert.HasPrivateKey){throw '指定した秘密鍵付きのコード署名証明書がありません。'}
    if($cert.Subject -eq $cert.Issuer -or $cert.PublicKey.Oid.Value -ne '1.2.840.113549.1.1.1' -or !$cert.Verify()){
        throw '信頼チェーンが有効な RSA コード署名証明書が必要です。'
    }
    if($Mode -eq 'Check'){return}
}
$File=(Get-Item -LiteralPath $File).FullName
if($Mode -eq 'Sign'){
    if((Get-AuthenticodeSignature -LiteralPath $File).Status -ne 'NotSigned'){
        throw '署名があるか状態が不明なファイルは変更できません。'
    }
    if($File -eq $Installer){
        . "$PSScriptRoot\development.ps1"
        Add-DevelopmentArchive -InstallerPath $File
    }
    & $ToolPath sign /sha1 $Thumbprint /fd SHA256 /tr $TimestampUrl /td SHA256 $File
    if($LASTEXITCODE -ne 0){throw "署名またはタイムスタンプの取得に失敗しました。 $File"}
}
$signature=Get-AuthenticodeSignature -LiteralPath $File
if($signature.Status -ne 'Valid' -or $signature.SignatureType -ne 'Authenticode' -or
   $signature.SignerCertificate.Thumbprint -ne $Thumbprint -or !$signature.TimeStamperCertificate){
    throw "発行元、タイムスタンプ、または署名を検証できません。 $File"
}
& $ToolPath verify /pa /all /tw $File
if($LASTEXITCODE -ne 0){throw "SignTool で署名を検証できません。 $File"}
