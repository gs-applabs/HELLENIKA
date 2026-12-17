# Runs one windowless check of the app under a time limit. Dot-source this file.
# A check that hangs is stopped, the app's trace and error files are printed and the build fails,
# instead of waiting until the whole job is cancelled.
function Invoke-AppCheck {
  param(
    [Parameter(Mandatory)][string]$Exe,
    [Parameter(Mandatory)][string]$Argument,
    [int]$TimeoutSeconds = 300
  )
  $watch = [Diagnostics.Stopwatch]::StartNew()
  Write-Host "App check $Argument (limit $TimeoutSeconds s)"
  $process = Start-Process $Exe -ArgumentList $Argument -PassThru
  $null = $process.Handle # Windows PowerShell 5.1 loses ExitCode without an open handle.
  if (!$process.WaitForExit($TimeoutSeconds * 1000)) {
    Write-Host "App check $Argument did not finish. Files written by the app:"
    Get-ChildItem "$env:TEMP/Hellenika-WPF-*.txt" -ErrorAction SilentlyContinue | ForEach-Object {
      Write-Host "--- $($_.Name)"
      Get-Content $_.FullName | Write-Host
    }
    taskkill /PID $process.Id /T /F | Out-Host
    $null = $process.WaitForExit(10000)
    throw "App check timed out after $TimeoutSeconds s: $Argument"
  }
  Write-Host ("App check {0} finished in {1:N1} s, exit {2}" -f $Argument, $watch.Elapsed.TotalSeconds, $process.ExitCode)
  return $process
}
