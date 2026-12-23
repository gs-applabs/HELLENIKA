[CmdletBinding()]
param(
    [string]$WorkRoot = 'E:\HELLENIKA-Preview15-Build',
    [string]$ReaderRef = 'integration/r41-reader-main-reconciled',
    [string]$ContentRef = 'main',
    [string]$InnoSetup
)
$ErrorActionPreference='Stop'
$env:PYTHONUTF8='1'
function Run([string]$Command,[string[]]$Arguments) {
    & $Command @Arguments
    if($LASTEXITCODE -ne 0){throw "$Command failed (exit $LASTEXITCODE)"}
}
function Read-Commit([string]$Folder) {
    $sha=(& git -C $Folder rev-parse HEAD).Trim()
    if($LASTEXITCODE -ne 0 -or $sha -notmatch '^[0-9a-f]{40}$'){throw "Invalid checkout: $Folder"}
    return $sha
}
function Checkout([string]$Ref,[string]$Folder) {
    if($Ref -notmatch '^[A-Za-z0-9][A-Za-z0-9._/-]*$'){throw "Invalid Git ref: $Ref"}
    New-Item -ItemType Directory -Path $Folder | Out-Null
    Run 'git' @('-C',$Folder,'init','--quiet')
    Run 'git' @('-C',$Folder,'remote','add','origin','https://github.com/gs-applabs/HELLENIKA.git')
    Run 'git' @('-C',$Folder,'fetch','--depth','1','origin',$Ref)
    Run 'git' @('-C',$Folder,'checkout','--detach','FETCH_HEAD')
    $actual=Read-Commit $Folder
    if($Ref -match '^[0-9a-f]{40}$' -and $actual -ne $Ref){throw 'Pinned checkout mismatch'}
    Write-Host "Verified checkout: $actual"
}
if($env:OS -ne 'Windows_NT'){throw 'This build requires Windows x64.'}
foreach($tool in @('git','python','dotnet')) { if(!(Get-Command $tool -ErrorAction SilentlyContinue)){throw "Required tool missing: $tool"} }
if(!((& dotnet --list-sdks) -match '^11\.0\.')){throw '.NET 11 SDK required'}
if(!$InnoSetup){
    $InnoSetup=@('C:\Program Files (x86)\Inno Setup 6\ISCC.exe','C:\Program Files\Inno Setup 6\ISCC.exe','C:\Program Files\Inno Setup 7\ISCC.exe') | Where-Object {Test-Path -LiteralPath $_} | Select-Object -First 1
}
if(!$InnoSetup -or !(Test-Path -LiteralPath $InnoSetup)){throw 'Install Inno Setup 6.7.1 or compatible version, or supply -InnoSetup.'}
New-Item -ItemType Directory -Path $WorkRoot -Force | Out-Null
$root=Join-Path (Resolve-Path $WorkRoot).Path ('build-'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'-'+[Guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -ItemType Directory -Path $root | Out-Null
$reader=Join-Path $root 'reader'
$owner=Join-Path $root 'content-owner'
$src=Join-Path $root 'src'
$publish=Join-Path $root 'publish'
$dist=Join-Path $root 'dist'
# New disposable checkouts only. No installed application or existing working copy modified.
Checkout $ReaderRef $reader
Checkout $ContentRef $owner
$readerSha=Read-Commit $reader
$ownerSha=Read-Commit $owner
. "$reader/tools/app-check.ps1"
Push-Location $owner
try {
    Run 'python' @('tools/join_offline_parts.py')
    $parts=Get-Content 'data/offline-parts.json' -Raw | ConvertFrom-Json
    Run 'python' @('tools/import_release_data.py',$parts.filename)
    Run 'python' @('tools/verify_consolidated.py')
    Run 'python' @('tools/apply_translation_deltas.py','--verify-only')
    $index=Get-Content 'data/translation-deltas/index.json' -Raw | ConvertFrom-Json
    $english=Get-Content 'data/english-overlays/index.json' -Raw | ConvertFrom-Json
    $cp=Get-Content 'data/translation-checkpoint.json' -Raw | ConvertFrom-Json
    $sum=($index.deltas | Measure-Object -Property new_el -Sum).Sum
    if($index.deltas[-1].pass -ne $cp.pending_translation_deltas.latest_pass -or $sum -ne $cp.pending_translation_deltas.committed_sections_el){throw 'Content checkpoint mismatch'}
} finally {Pop-Location}
New-Item -ItemType Directory -Path "$src/data","$src/docs","$src/installer",$dist -Force | Out-Null
Copy-Item "$reader/Hellenika.Desktop.Wpf","$reader/tests" "$src/" -Recurse
Copy-Item "$reader/docs/art" "$src/docs/" -Recurse
Copy-Item "$reader/installer/languages" "$src/installer/" -Recurse
Copy-Item "$reader/THIRD_PARTY_NOTICES.md","$reader/LICENSE" "$src/"
foreach($dir in @('translation-deltas','editorial-corrections','english-overlays','english-integration-candidates','source-recovery','source-bibliography')){
    Copy-Item -LiteralPath (Join-Path "$owner/data" $dir) -Destination "$src/data/" -Recurse
}
if(Test-Path "$src/Hellenika.Desktop.Wpf/Data"){Remove-Item "$src/Hellenika.Desktop.Wpf/Data" -Recurse -Force}
Run 'python' @("$src/tests/make_ci_fixture.py")
Run 'python' @("$reader/tools/admit_reader_qa_english.py",'--owner',$owner,'--stage',$src)
Run 'dotnet' @('publish',"$src/Hellenika.Desktop.Wpf/Hellenika.Desktop.Wpf.csproj",'-c','Release','-r','win-x64','--self-contained','true','-p:PublishSingleFile=false','-p:DebugType=None','-p:HellenikaProduction=true','-p:TreatWarningsAsErrors=true','-o',$publish)
Rename-Item "$publish/Hellenika.Desktop.Wpf.exe" 'HELLENIKA.exe'
Copy-Item "$owner/Hellenika.Desktop.Wpf/Data" $publish -Recurse
if((Get-FileHash "$publish/Data/hellenika-content.zip" -Algorithm SHA256).Hash.ToLowerInvariant() -ne $index.base_corpus_sha256){throw 'Base corpus hash mismatch'}
if(Test-Path "$publish/ci-fixture-only.txt"){throw 'Fixture cannot be packaged'}
$verify=Invoke-AppCheck "$publish/HELLENIKA.exe" '--verify-production' -TimeoutSeconds 900
if($verify.ExitCode -ne 0){Get-Content "$env:TEMP/Hellenika-WPF-verify-error.txt" -ErrorAction SilentlyContinue;throw 'Real corpus verification failed'}
$receipt=(Get-Content "$env:TEMP/Hellenika-WPF-verify-success.txt" -Raw).Trim()
$expectedEn=[int]$index.effective_counts.en+[int]$english.expected_new_en
$required="works=4067;overlay=True;translationPass=$($index.deltas[-1].pass);integratedTranslations=$sum;el=$($index.effective_counts.el);en=$expectedEn;integratedEnglish=$($english.expected_new_en)"
if($receipt -ne $required){throw "Runtime coverage mismatch: $receipt"}
foreach($arg in @('--smoke-book-layout','--smoke-real-passage')){
    $result=Invoke-AppCheck "$publish/HELLENIKA.exe" $arg -TimeoutSeconds 900
    if($result.ExitCode -ne 0){Get-ChildItem "$env:TEMP/Hellenika-WPF-*-error.txt" -ErrorAction SilentlyContinue | Get-Content;throw "Preview verification failed: $arg"}
}
Run $InnoSetup @("/DPayloadDir=$publish","/O$dist","$reader/installer/HELLENIKA-1.5-Preview.iss")
$setup=Join-Path $dist 'HELLENIKA-1.5-Preview-Setup-x64.exe'
if(!(Test-Path -LiteralPath $setup -PathType Leaf)){throw 'Installer missing'}
$hash=(Get-FileHash $setup -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $([IO.Path]::GetFileName($setup))" | Set-Content "$setup.sha256" -Encoding ascii
[ordered]@{
 scope='OWNER LOCAL PREVIEW BUILD - NOT PUBLIC RELEASE'
 readerCommit=$readerSha;contentCommit=$ownerSha;coverage=$receipt
 installer=$setup;bytes=(Get-Item $setup).Length;sha256=$hash
 signature=(Get-AuthenticodeSignature $setup).Status.ToString()
} | ConvertTo-Json | Set-Content "$dist/build-receipt.json" -Encoding utf8
Write-Host "Preview setup: $setup"
Write-Host "SHA-256: $hash"
Write-Host 'Local build only. Installer is not launched automatically.'
