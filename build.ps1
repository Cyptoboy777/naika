$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$speech=(Get-ChildItem "$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL\System.Speech" -Filter System.Speech.dll -Recurse | Select-Object -First 1).FullName
& "$fx\csc.exe" /nologo /codepage:65001 /platform:x64 /optimize+ /target:winexe /out:NAIKA.exe /r:System.Security.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll "/r:$speech" "/r:$fx\WPF\WindowsBase.dll" "/r:$fx\WPF\UIAutomationClient.dll" "/r:$fx\WPF\UIAutomationTypes.dll" *.cs
if($LASTEXITCODE){throw 'Compilation failed'}
$p=Start-Process -FilePath "$PWD\NAIKA.exe" -ArgumentList '--test' -Wait -PassThru
Get-Content report.txt
if($p.ExitCode){throw 'Checks failed'}
(Get-FileHash NAIKA.exe).Hash+'  NAIKA.exe' | Set-Content SHA256.txt -Encoding ascii
Get-Content SHA256.txt
