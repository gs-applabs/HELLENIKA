param([string]$InnoSetup)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$dist=Join-Path $root 'dist'
$stage=Join-Path ([IO.Path]::GetTempPath()) ('Hellenika-build-'+[Guid]::NewGuid().ToString('N'))
function CheckExit([string]$message) { if($LASTEXITCODE -ne 0){throw $message} }
try {
  $env:PYTHONUTF8='1'
  python "$root/tools/verify_consolidated.py"
  CheckExit 'Production data verification failed'
  $env:HELLENIKA_PRODUCTION='1'
  foreach($script in @('check_visual_contract.py','check_print_contract.py','check_toc_contract.py')) {
    python "$root/tests/$script"
    CheckExit "Static contract failed: $script"
  }
  New-Item -ItemType Directory -Path $stage,$dist -Force | Out-Null
  Copy-Item "$root/Hellenika.Desktop.Wpf" $stage -Recurse
  Copy-Item "$root/tests" $stage -Recurse
  Remove-Item "$stage/Hellenika.Desktop.Wpf/Data" -Recurse -Force
  python "$stage/tests/make_ci_fixture.py"
  CheckExit 'Fixture creation failed'
  dotnet publish "$stage/Hellenika.Desktop.Wpf/Hellenika.Desktop.Wpf.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:DebugType=None -p:HellenikaProduction=true -p:TreatWarningsAsErrors=true -o "$stage/publish"
  CheckExit 'Publish failed'
  Copy-Item "$stage/publish/Hellenika.Desktop.Wpf.exe" "$stage/HELLENIKA.exe"
  $data=Join-Path $root 'Hellenika.Desktop.Wpf/Data'
  python "$root/tests/append_overlay.py" --exe "$stage/HELLENIKA.exe" --corpus "$data/hellenika-content.zip" --pdf-a "$data/Manuscripts-Volume-A.pdf" --pdf-b "$data/Manuscripts-Volume-A.pdf"
  CheckExit 'Overlay failed'
  foreach($arg in @('--verify-production','--smoke-ui','--smoke-reader','--smoke-print','--smoke-toc','--smoke-a5','--smoke-book-layout')) {
    Remove-Item "$env:TEMP/Hellenika-WPF-*.txt" -Force -ErrorAction SilentlyContinue
    $p=Start-Process "$stage/HELLENIKA.exe" -ArgumentList $arg -Wait -PassThru
    Get-ChildItem "$env:TEMP/Hellenika-WPF-*.txt" -ErrorAction SilentlyContinue | Get-Content
    if($p.ExitCode -ne 0){throw "Windows verification failed: $arg"}
  }
  if(!$InnoSetup){$InnoSetup=@('C:\Program Files (x86)\Inno Setup 6\ISCC.exe','C:\Program Files\Inno Setup 6\ISCC.exe','C:\Program Files\Inno Setup 7\ISCC.exe')|Where-Object{Test-Path $_}|Select-Object -First 1}
  if(!$InnoSetup){throw 'Inno Setup 6.3+ required (ISCC.exe).'}
  & $InnoSetup /DPayloadDir="$stage" /O"$dist" "$root/installer/HELLENIKA.iss"
  CheckExit 'Setup.exe compilation failed'
  $setup=Join-Path $dist 'HELLENIKA-1.1.0-BETA-Setup.exe'
  if(!(Test-Path $setup)){throw 'Installer missing'}
  Copy-Item "$stage/HELLENIKA.exe" "$dist/HELLENIKA.exe" -Force
  foreach($file in @($setup,"$dist/HELLENIKA.exe")) {
    (Get-FileHash $file -Algorithm SHA256).Hash.ToLowerInvariant() | Set-Content "$file.sha256" -Encoding ascii
  }
  Write-Host "Production beta built: $setup"
} finally {Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue}
