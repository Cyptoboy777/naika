$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 $rev='4979e04f5dcaccb36057e059bbaed8a2f5288315'
 if (!(Test-Path upstream)) {
  git init upstream
  git -C upstream fetch --depth=1 https://github.com/ggml-org/whisper.cpp.git $rev
  if($LASTEXITCODE){throw 'Source unavailable'}
  git -C upstream checkout --detach FETCH_HEAD
 }
 if((git -C upstream rev-parse HEAD) -ne $rev -or (git -C upstream status --porcelain)){throw 'Unexpected source'}
 cmake -S . -B out -A x64
 if($LASTEXITCODE){throw 'CMake failed'}
 cmake --build out --config Release --target ears --parallel 4
 if($LASTEXITCODE){throw 'Native build failed'}
 if(!(Test-Path voice.bin)){
  curl.exe -fL --connect-timeout 12 --max-time 90 --retry 2 --retry-max-time 200 'https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-base-q5_1.bin?download=true' -o voice.bin
 }
 if((Get-FileHash voice.bin).Hash -ne '422f1ae452ade6f30a004d7e5c6a43195e4433bc370bf23fac9cc591f01a8898'){throw 'Model checksum mismatch'}
 Copy-Item out/Release/ears.exe . -Force
 $proc=Start-Process -FilePath "$PWD/ears.exe" -ArgumentList 'en' -RedirectStandardInput 'upstream/samples/jfk.wav' -RedirectStandardOutput test-output.txt -PassThru
 if(-not $proc.WaitForExit(45000)){$proc.Kill();throw 'Native speech probe timed out'}
 if($proc.ExitCode -or (Get-Content test-output.txt -Raw) -notmatch 'country'){throw 'Offline recognition failed'}
} finally {Pop-Location}
