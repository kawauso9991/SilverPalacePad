# Only these source files go into the extraction-only development archive.
$developmentFiles=@(
    '.gitignore','.gitattributes','App.cs','Ui.cs','WindowText.cs','Game.cs','Pad.cs','Window.xaml',
    'App.manifest','App.config','pad.ico','icon.ps1','Tests.cs','ViewTest.cs',
    'DriverInstall.cs','WinGetPackage.cs','DriverTests.cs','Resident.cs','PadStartup.cs','ResidentTests.cs','Tray.cs','QuickStart.cs','QuickStartTests.cs',
    'viewtest.ps1','build.ps1','package.ps1','test.ps1','test-package.ps1','setup.iss','README.md','使い方.txt','How to use.txt',
    'development.ps1','sign-file.ps1','test-signing.ps1',
    'vendor/SDL3.dll','vendor/ViGEmClient.dll','vendor/SDL-LICENSE.txt','vendor/ViGEm-LICENSE.txt'
)

function Add-DevelopmentArchive([string]$InstallerPath){
    if((Get-AuthenticodeSignature -LiteralPath $InstallerPath).Status -ne 'NotSigned'){
        throw '署名済みのセットアップには追記できません。'
    }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $ms=[IO.MemoryStream]::new()
    try{
        $zip=[IO.Compression.ZipArchive]::new($ms,'Create',$true)
        try{
            foreach($entry in $developmentFiles){
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,(Join-Path $PSScriptRoot $entry),"development/$entry")
            }
        }finally{$zip.Dispose()}
        $out=[IO.File]::Open($InstallerPath,'Append')
        try{$ms.WriteTo($out)}finally{$out.Dispose()}
    }finally{$ms.Dispose()}
}
function Assert-DevelopmentArchive([string]$InstallerPath){
    # Windows tar can print Japanese names in a different code page. Verify the files on disk.
    $entries=@(& tar.exe -tf $InstallerPath)
    if($LASTEXITCODE -ne 0 -or $entries.Count -ne $developmentFiles.Count -or
       $entries -notcontains 'development/README.md'){
        throw 'セットアップから開発資料の一覧を読み取れません。'
    }
    $check=Join-Path $PSScriptRoot ('obj\check-'+[guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $check | Out-Null
    & tar.exe -xf $InstallerPath -C $check development
    if($LASTEXITCODE){throw 'セットアップから開発資料を取り出せません。'}
    foreach($entry in $developmentFiles){
        if((Get-FileHash -LiteralPath "$check\development\$entry").Hash -ne
           (Get-FileHash -LiteralPath "$PSScriptRoot\$entry").Hash){
            throw "同梱ファイルの内容が一致しません。 $entry"
        }
    }
}
