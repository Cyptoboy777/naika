$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$speech=(Get-ChildItem "$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL\System.Speech" -Filter System.Speech.dll -Recurse | Select-Object -First 1).FullName
$resources=@("/resource:THIRD-PARTY.txt,THIRD-PARTY.txt")
if(Test-Path native/voice.bin){
 if((Get-FileHash native/voice.bin).Hash -ne '394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2'){throw 'Model integrity'}
 $resources+=@('/resource:native/voice.bin,voice.bin','/resource:native/ears.exe,ears.exe')
}
$md="$env:WINDIR\System32\WinMetadata"
$meta=@("Windows.Media","Windows.Graphics","Windows.Foundation","Windows.Storage","Windows.Globalization") | ForEach-Object {"/r:$md\$_.winmd"}
& "$fx\csc.exe" @resources @meta /r:System.Runtime.dll /r:System.Runtime.WindowsRuntime.dll /r:System.Runtime.InteropServices.WindowsRuntime.dll /nologo /codepage:65001 /platform:x64 /optimize+ /target:winexe /out:NAIKA.exe /r:System.Security.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll "/r:$speech" "/r:$fx\WPF\WindowsBase.dll" "/r:$fx\WPF\UIAutomationClient.dll" "/r:$fx\WPF\UIAutomationTypes.dll" *.cs
if($LASTEXITCODE){throw 'Compilation failed'}
$p=Start-Process -FilePath "$PWD\NAIKA.exe" -ArgumentList '--test' -PassThru
$timer=[Diagnostics.Stopwatch]::StartNew()
while(!$p.WaitForExit(10000) -and $timer.Elapsed.TotalSeconds -lt 720){
 if(Test-Path progress.txt){Write-Host ('Latest check | '+(Get-Content progress.txt -Tail 1))}
 if($p.MainWindowTitle -match 'Unhandled exception|Microsoft .NET Framework'){throw 'Unattended desktop exception'}
}
if(!$p.HasExited){
 $p.Kill()
 if(Test-Path progress.txt){Get-Content progress.txt}
 throw 'Packaged self-test timeout'
}
Get-Content report.txt
if($p.ExitCode){throw 'Checks failed'}
(Get-FileHash NAIKA.exe).Hash+'  NAIKA.exe' | Set-Content SHA256.txt -Encoding ascii
Get-Content SHA256.txt
