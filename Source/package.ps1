# Local-only portable package. Never include a working folder, profile, or test output.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root=Split-Path $PSScriptRoot -Parent
$exe=Join-Path $root 'Shidao.exe'
$bytes=[IO.File]::ReadAllBytes($exe)
$asm=[Reflection.Assembly]::Load($bytes)
$version=[Diagnostics.FileVersionInfo]::GetVersionInfo($exe).ProductVersion
if($version -notmatch '^\d+\.\d+\.\d+$'){throw 'Unexpected version'}
if(($asm.GetManifestResourceNames() -join ',') -cne 'marks'){throw 'Unexpected embedded resources'}
$stream=$asm.GetManifestResourceStream('marks')
try{
 if((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash "$PSScriptRoot\marks.tsv").Hash){throw 'Unexpected icon resource'}
}finally{$stream.Dispose()}
foreach($encoding in [Text.Encoding]::UTF8,[Text.Encoding]::Unicode){
 if($encoding.GetString($bytes).IndexOf($env:USERPROFILE,[StringComparison]::OrdinalIgnoreCase) -ge 0){throw 'Profile path found'}
}
$store=[Activator]::CreateInstance($asm.GetType('Store',$true))
$temp=Join-Path ([IO.Path]::GetTempPath()) ('Shidao-package-'+[guid]::NewGuid())
$store.dir=$temp
try{
 $store.Load()
 if(!$store.items.Count -or @($store.items|Where-Object {$_.uses -ne 0 -or $_.last -ne 0 -or $_.pin -or $_.order -ne 0}).Count -or $store.chosen.Count){throw 'Fresh profile check failed'}
 Write-Output "Clean profile: $($store.items.Count) items, no usage, timestamps, pins, manual order or collection records."
}finally{
 if([IO.Directory]::Exists($temp)){[IO.Directory]::Delete($temp,$false)}
}
$dest=Join-Path $root "Shidao-v$version-x64-portable.zip"
Compress-Archive -LiteralPath $exe -DestinationPath $dest -Force
$zip=[IO.Compression.ZipFile]::OpenRead($dest)
try{
 if($zip.Entries.Count -ne 1 -or $zip.Entries[0].FullName -cne 'Shidao.exe'){throw 'Unexpected package contents'}
 $inputStream=$zip.Entries[0].Open()
 try{if((Get-FileHash -InputStream $inputStream).Hash -ne (Get-FileHash $exe).Hash){throw 'EXE mismatch'}}finally{$inputStream.Dispose()}
}finally{$zip.Dispose()}
Write-Output "Verified EXE-only local package: $dest"
