$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot\.."
try {
 $fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
 $out=Join-Path $env:TEMP ("NestCheck-"+[guid]::NewGuid()+".exe")
 & "$fx\csc.exe" /nologo /platform:x64 /out:$out /resource:marks.tsv,marks /lib:"$fx\WPF" /r:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll,System.Drawing.dll,System.Xml.Linq.dll Library.cs Vault.cs Tests\Checks.cs
 if($LASTEXITCODE){throw "Compile failed"}
 & $out
 if($LASTEXITCODE){throw "Tests failed"}
}finally{Pop-Location}
