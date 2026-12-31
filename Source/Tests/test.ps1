$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot\.."
try {
 $fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
 $out=Join-Path $env:TEMP ("NestCheck-"+[guid]::NewGuid()+".exe")
 & "$PSScriptRoot\build-checks.ps1" -Unit -OutFile $out
 if($LASTEXITCODE){throw "Compile failed"}
 & $out
 if($LASTEXITCODE){throw "Tests failed"}
}finally{Pop-Location}
