# Reuse the existing production corpus and native editorial gates on one Windows runner.
param([Parameter(Mandatory)][ValidateSet('Prepare','Build','Render','Validate')][string]$Phase)
$ErrorActionPreference='Stop'
$env:PYTHONUTF8='1'
if ($env:GITHUB_ACTIONS -ne 'true') { throw 'Production audit is restricted to isolated CI' }
switch ($Phase) {
    'Prepare' {
        $ErrorActionPreference='Stop'
        python tools/join_offline_parts.py
        if ($LASTEXITCODE -ne 0) { throw 'Data reconstruction failed' }
        python tools/import_release_data.py HELLENIKA-P110-offline-data.zip
        if ($LASTEXITCODE -ne 0) { throw 'Data import failed' }
        python tools/verify_consolidated.py
        if ($LASTEXITCODE -ne 0) { throw 'Data manifest failed' }
        python tools/apply_translation_deltas.py --verify-only
        if ($LASTEXITCODE -ne 0) { throw 'Translation verification failed' }
    }
    'Build' {
        $ErrorActionPreference='Stop'
        $stage=Join-Path $env:RUNNER_TEMP 'hellenika-editorial-stage'
        New-Item -ItemType Directory -Force $stage | Out-Null
        Copy-Item Hellenika.Desktop.Wpf,tests,installer $stage -Recurse
        New-Item -ItemType Directory -Force "$stage/data" | Out-Null
        Copy-Item data/translation-deltas "$stage/data" -Recurse
        foreach ($dir in @('editorial-corrections','english-overlays','english-integration-candidates','catalogue-scope')) {
          $source=Join-Path 'data' $dir
          if (-not (Test-Path $source -PathType Container)) { throw "Missing production resource directory: $source" }
          Copy-Item -LiteralPath $source -Destination "$stage/data" -Recurse
        }
        if (-not (Test-Path "$stage/data/english-overlays/index.json" -PathType Leaf)) { throw 'Missing staged English overlay index' }
        New-Item -ItemType Directory -Force "$stage/docs/art" | Out-Null
        Copy-Item "docs/art/thucydides-book-*-cover.webp" "$stage/docs/art"
        $faces = Get-ChildItem "$stage/docs/art" -Filter "thucydides-book-*-cover.webp"
        if ($faces.Count -ne 16) { throw 'Expected eight Thucydides cover pairs in the build stage' }
        Copy-Item "docs/art/herodotus-book-*-cover.webp" "$stage/docs/art"
        $herodotusFaces = Get-ChildItem "$stage/docs/art" -Filter "herodotus-book-*-cover.webp"
        if ($herodotusFaces.Count -ne 18) { throw 'Expected nine Herodotus cover pairs in the build stage' }
        Copy-Item "docs/art/xenophon-anabasis-book-*-cover.webp" "$stage/docs/art"
        $anabasisFaces = Get-ChildItem "$stage/docs/art" -Filter "xenophon-anabasis-book-*-cover.webp"
        if ($anabasisFaces.Count -ne 14) { throw 'Expected seven Anabasis cover pairs in the build stage' }
        Copy-Item "docs/art/xenophon-*-cover.webp" "$stage/docs/art"
        foreach ($id in @('qtk-aa','hzi-aa','ubo-aa','lcw-aa','lcw-ab','qta-aa','ezq-ag','ezq-ak','ffk-ap','ffk-am','ffk-at','ffk-ak','ffk-ar','ffk-bd','ffk-bb','ffk-ai','ffk-bg','ffk-bk','ffk-bn','ffk-al','ffk-ay','ffk-bo','ffk-ao','ffk-ba','ffk-an','ffk-aq','ffk-ac','ffk-ad','ffk-ae','ffk-af','ffk-aw','ffk-bl','ffk-be','ffk-aj','ffk-bh','ffk-ah','ffk-aa','ffk-ag','ffk-bj','ffk-bi','ffk-ax','ffk-bm','ffk-bf','ffk-bc','ffk-as','ojw-af','ojw-ac','jsi-aa','jsi-ab','iti-aa','iti-ab','fim-ab','czs-ac','dkc-aa','bmc-aa','big-ac','qok-ac','ojw-ab','apa-ac','pim-ab','hmg-aa','hmg-ab','eyc-aa','eyc-ab','cxk-aa','cxk-ab','dwa-ab','umi-al','tqa-ai','tqa-al','fdc-aa','kfk-aa','ndy-aa','bmw-ab','rye-bl','oec-ab','vmw-am','iru-ai','ngq-ac','vmw-ai','vmw-av','qay-aa','mmg-ao','oba-ac','skw-am','skw-ar','skw-af','skw-as','skw-au','kjq-aj','kjq-ar','iie-ac','lmm-ab','efq-ac','tyc-ap','ola-aa','kzk-ad','qhw-ab','lke-aa','tqa-ar','tqa-ad','apa-ab','iru-af','hfs-ab','hfs-aa','dmk-ab','ccg-ad','uws-ab','cqw-ab','iru-al','rye-bk','kms-aa','ccg-ag','tba-aa','kge-ab','eoc-ab','ojw-ad','epq-aa','tqa-ah','jre-ad','uhs-ap','skw-aa','tqa-an','qvi-ab','rda-ac','skw-aj','mmg-bk','kzk-ae','bcm-ab','cqw-aa','oqa-aa','aqo-aa','rhq-ad','kfu-ae','umi-ag','qvi-ac','pqy-ac','udm-an','otc-aa','cui-ab','mmg-bg','jre-af','vmw-ak','pmi-ac','jho-ae','uws-ac','eyw-aa','mlw-ac','fcs-ac','hps-ad','hps-af','hps-aq','gdg-aa','equ-aa','rrg-be','ccg-aa','eni-ab','hik-aa','nhu-aa','mmg-bc','exs-aa','klo-ab','lcm-aa','lgi-bc','rye-bd','bta-aa','kqe-ac','bhw-ab','ahi-ab','aau-af','iso-ah','kjq-aa','ixo-am','afu-aa','skw-ax','emo-aa','emo-ab','emo-ac','emo-ae','emo-af','emo-aj')) {
          $faces=@(Get-ChildItem 'docs/art' -Filter "$id*cover.webp" -File)
          if ($faces.Count -ne 2) { throw "Missing cover pair for $id" }
          Copy-Item -LiteralPath $faces.FullName -Destination "$stage/docs/art"
        }
        Copy-Item LICENSE,THIRD_PARTY_NOTICES.md $stage
        Remove-Item "$stage/Hellenika.Desktop.Wpf/Data" -Recurse -Force
        python "$stage/tests/make_ci_fixture.py"
        if ($LASTEXITCODE -ne 0) { throw 'Fixture creation failed' }
        dotnet publish "$stage/Hellenika.Desktop.Wpf/Hellenika.Desktop.Wpf.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:DebugType=None -p:HellenikaProduction=true -p:TreatWarningsAsErrors=true -o "$stage/publish"
        if ($LASTEXITCODE -ne 0) { throw 'Windows publish failed' }
        Copy-Item Hellenika.Desktop.Wpf/Data "$stage/publish" -Recurse
        # The compile-time fixture must never substitute for the real sidecar.
        $manifest=Get-Content 'data/consolidated-manifest.json' -Raw | ConvertFrom-Json
        foreach ($name in @('hellenika-content.zip','Manuscripts-Volume-A.pdf')) {
          $expected=$manifest."Hellenika.Desktop.Wpf/Data/$name"
          if ($expected -notmatch '^[a-fA-F0-9]{64}$') { throw "Missing production hash: $name" }
          $installed=Join-Path "$stage/publish/Data" $name
          if (!(Test-Path -LiteralPath $installed -PathType Leaf) -or
              (Get-FileHash -LiteralPath $installed -Algorithm SHA256).Hash -ne $expected) {
            throw "Production sidecar SHA256 mismatch: $name"
          }
          Write-Host "Verified production sidecar $name SHA256 $expected"
        }
        $env:EDITORIAL_EXE="$stage/publish/Hellenika.Desktop.Wpf.exe"
        echo "EDITORIAL_EXE=$env:EDITORIAL_EXE" >> $env:GITHUB_ENV
    }
    'Render' {
        $output=Join-Path $env:RUNNER_TEMP 'editorial-audit'
        New-Item -ItemType Directory -Force $output | Out-Null
        $env:EDITORIAL_OUTPUT=$output
        echo "EDITORIAL_OUTPUT=$output" >> $env:GITHUB_ENV
        $p=Start-Process $env:EDITORIAL_EXE -ArgumentList @('--audit-edition-visuals', ('"'+$output+'"')) -Wait -PassThru
        if ($p.ExitCode -ne 0) {
          Get-Content "$output/audit-error.txt" -ErrorAction SilentlyContinue
          $failureFile=Join-Path $output 'author-cover-failures.json'
          if (Test-Path -LiteralPath $failureFile -PathType Leaf) {
            $failures=Get-Content -LiteralPath $failureFile -Raw | ConvertFrom-Json
            Write-Host "Failed cover/volume pairs: $($failures.count)"
            $failures.failures | Select-Object -First 30 | ForEach-Object {
              Write-Host ("Cover failure {0} ({1}) phase={2}: {3}" -f $_.workId,$_.authorId,$_.phase,$_.error)
            }
          }
          throw 'Real visual audit failed; inspect the artifact'
        }
    }
    'Validate' {
        python -m pip install pypdf==5.4.0 PyMuPDF==1.26.5
        if ($LASTEXITCODE -ne 0) { throw 'Independent renderer install failed' }
        python tests/validate_editorial_artifacts.py "$env:EDITORIAL_OUTPUT"
        if ($LASTEXITCODE -ne 0) { throw 'Final file validation failed' }
    }
}
