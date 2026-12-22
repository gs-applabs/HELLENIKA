param([string]$InnoSetup)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
. "$PSScriptRoot/tools/app-check.ps1"
$dist=Join-Path $root 'dist'
$stage=Join-Path ([IO.Path]::GetTempPath()) ('Hellenika-build-'+[Guid]::NewGuid().ToString('N'))
function CheckExit([string]$message) { if($LASTEXITCODE -ne 0){throw $message} }
try {
  $env:PYTHONUTF8='1'
  # Reconstruct the verified immutable base from Git when a fresh checkout lacks Data.
  if (!(Test-Path "$root/Hellenika.Desktop.Wpf/Data/hellenika-content.zip")) {
    python "$root/tools/join_offline_parts.py"
    CheckExit 'Git offline data reconstruction failed'
    $parts=Get-Content "$root/data/offline-parts.json" -Raw | ConvertFrom-Json
    python "$root/tools/import_release_data.py" (Join-Path $root $parts.filename)
    CheckExit 'Git offline data import failed'
  }
  python "$root/tools/verify_consolidated.py"
  CheckExit 'Production data verification failed'
  python "$root/tools/apply_translation_deltas.py" --output "$stage/validated-offline-corpus.zip"
  CheckExit 'Canonical translation verification failed'
  Remove-Item "$stage/validated-offline-corpus.zip" -Force
  python "$root/tools/test_stage_english_candidate.py"
  CheckExit 'English staging tests failed'
  python "$root/tools/generate_source_bibliography.py" --self-test --output "$root/data/source-bibliography/generated.json"
  CheckExit 'Source bibliography generation failed'
  python "$root/tools/test_english_overlay.py"
  CheckExit 'English overlay tests failed'
  $env:HELLENIKA_PRODUCTION='1'
  foreach($script in @('check_visual_contract.py','check_print_contract.py','check_toc_contract.py')) {
    python "$root/tests/$script"
    CheckExit "Static contract failed: $script"
  }
  New-Item -ItemType Directory -Path $stage,$dist -Force | Out-Null
  Copy-Item "$root/Hellenika.Desktop.Wpf" $stage -Recurse
  Copy-Item "$root/tests" $stage -Recurse
  New-Item -ItemType Directory -Path "$stage/data" -Force | Out-Null
  # Stage the exact reader's canonical inputs, including recovery records and
  # consultation bibliography; never silently drop these in the staged build.
  foreach($name in @('translation-deltas','editorial-corrections','english-overlays','english-integration-candidates','source-recovery','source-bibliography')) {
    $source=Join-Path "$root/data" $name
    if(!(Test-Path -LiteralPath $source -PathType Container)){throw "Missing canonical reader input: $name"}
    Copy-Item -LiteralPath $source -Destination "$stage/data" -Recurse
  }
  $artStage=New-Item -ItemType Directory -Path "$stage/docs/art" -Force
  foreach ($series in @(@{Name='thucydides'; Faces=16},@{Name='herodotus'; Faces=18},@{Name='xenophon-anabasis'; Faces=14})) {
    $faces=@(Get-ChildItem "$root/docs/art" -Filter "$($series.Name)-book-*-cover.webp" -File)
    if ($faces.Count -ne $series.Faces) { throw "Missing $($series.Name) volume artwork" }
    Copy-Item -LiteralPath $faces.FullName -Destination $artStage.FullName
  }
  Copy-Item "$root/docs/art/xenophon-*-cover.webp" $artStage.FullName
  foreach ($id in @('qtk-aa','hzi-aa','ubo-aa','lcw-aa','lcw-ab','qta-aa','ezq-ag','ezq-ak','ffk-ap','ffk-am','ffk-at','ffk-ak','ffk-ar','ffk-bd','ffk-bb','ffk-ai','ffk-bg','ffk-bk','ffk-bn','ffk-al','ffk-ay','ffk-bo','ffk-ao','ffk-ba','ffk-an','ffk-aq','ffk-ac','ffk-ad','ffk-ae','ffk-af','ffk-aw','ffk-bl','ffk-be','ffk-aj','ffk-bh','ffk-ah','ffk-aa','ffk-ag','ffk-bj','ffk-bi','ffk-ax','ffk-bm','ffk-bf','ffk-bc','ffk-as','ojw-af','ojw-ac','jsi-aa','jsi-ab','iti-aa','iti-ab','fim-ab','czs-ac','dkc-aa','bmc-aa','big-ac','qok-ac','ojw-ab','apa-ac','pim-ab','hmg-aa','hmg-ab','eyc-aa','eyc-ab','cxk-aa','cxk-ab','dwa-ab','umi-al','tqa-ai','tqa-al','fdc-aa','kfk-aa','ndy-aa','bmw-ab','rye-bl','oec-ab','vmw-am','iru-ai','ngq-ac','vmw-ai','vmw-av','qay-aa','mmg-ao','oba-ac','skw-am','skw-ar','skw-af','skw-as','skw-au','kjq-aj','kjq-ar','iie-ac','lmm-ab','efq-ac','tyc-ap','ola-aa','kzk-ad','qhw-ab','lke-aa','tqa-ar','tqa-ad','apa-ab','iru-af','hfs-ab','hfs-aa','dmk-ab','ccg-ad','uws-ab','cqw-ab','iru-al','rye-bk','kms-aa','ccg-ag','tba-aa','kge-ab','eoc-ab','ojw-ad','epq-aa','tqa-ah','jre-ad','uhs-ap','skw-aa','tqa-an','qvi-ab','rda-ac','skw-aj','mmg-bk','kzk-ae','bcm-ab','cqw-aa','oqa-aa','aqo-aa','rhq-ad','kfu-ae','umi-ag','qvi-ac','pqy-ac','udm-an','otc-aa','cui-ab','mmg-bg','jre-af','vmw-ak','pmi-ac','jho-ae','uws-ac','eyw-aa','mlw-ac','fcs-ac','hps-ad','hps-af','hps-aq','gdg-aa','equ-aa','rrg-be','ccg-aa','eni-ab','hik-aa','nhu-aa','mmg-bc','exs-aa','klo-ab','lcm-aa','lgi-bc','rye-bd','bta-aa','kqe-ac','bhw-ab','ahi-ab','aau-af','iso-ah','kjq-aa','ixo-am','afu-aa','skw-ax')) {
    $faces=@(Get-ChildItem "$root/docs/art" -Filter "$id*cover.webp" -File)
    if ($faces.Count -ne 2) { throw "Missing cover pair for $id" }
    Copy-Item -LiteralPath $faces.FullName -Destination $artStage.FullName
  }
  Copy-Item "$root/THIRD_PARTY_NOTICES.md","$root/LICENSE","$root/Hellenika.Content.props" $stage
  New-Item -ItemType Directory -Path "$stage/installer/languages" -Force | Out-Null
  Copy-Item "$root/installer/languages/INNO-LICENSE.txt" "$stage/installer/languages"
  Remove-Item "$stage/Hellenika.Desktop.Wpf/Data" -Recurse -Force
  python "$stage/tests/make_ci_fixture.py"
  CheckExit 'Fixture creation failed'
  dotnet publish "$stage/Hellenika.Desktop.Wpf/Hellenika.Desktop.Wpf.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:DebugType=None -p:HellenikaProduction=true -p:TreatWarningsAsErrors=true -o "$stage/publish"
  CheckExit 'Publish failed'
  Rename-Item "$stage/publish/Hellenika.Desktop.Wpf.exe" HELLENIKA.exe
  Copy-Item "$root/Hellenika.Desktop.Wpf/Data" "$stage/publish" -Recurse
  foreach($arg in @('--verify-production','--smoke-ui','--smoke-reader','--smoke-print','--smoke-toc','--smoke-a5','--smoke-book-layout')) {
    Remove-Item "$env:TEMP/Hellenika-WPF-*.txt" -Force -ErrorAction SilentlyContinue
    $p=Invoke-AppCheck "$stage/publish/HELLENIKA.exe" $arg
    Get-ChildItem "$env:TEMP/Hellenika-WPF-*.txt" -ErrorAction SilentlyContinue | Get-Content
    if($p.ExitCode -ne 0){throw "Windows verification failed: $arg"}
  }
  if(!$InnoSetup){$InnoSetup=@('C:\Program Files (x86)\Inno Setup 6\ISCC.exe','C:\Program Files\Inno Setup 6\ISCC.exe','C:\Program Files\Inno Setup 7\ISCC.exe')|Where-Object{Test-Path $_}|Select-Object -First 1}
  if(!$InnoSetup){throw 'Inno Setup 6.3+ required (ISCC.exe).'}
  & $InnoSetup /DPayloadDir="$stage/publish" /O"$dist" "$root/installer/HELLENIKA.iss"
  CheckExit 'Setup.exe compilation failed'
  $setup=Join-Path $dist 'HELLENIKA-1.1.2-BETA-Setup.exe'
  if(!(Test-Path $setup)){throw 'Installer missing'}
  foreach($file in @($setup)) {
    (Get-FileHash $file -Algorithm SHA256).Hash.ToLowerInvariant() | Set-Content "$file.sha256" -Encoding ascii
  }
  Write-Host "Production beta built: $setup"
} finally {Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue}
