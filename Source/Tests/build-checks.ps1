param([switch]$Menus,[switch]$Unit,[switch]$Release,[switch]$Brand,[switch]$Drop,[switch]$Surface,[string]$OutFile,[switch]$Files,[switch]$Collection,[switch]$Drag,[switch]$Marquee,[switch]$Vault,[switch]$Bounds,[switch]$Gesture,[switch]$Gather,[switch]$Bin)
$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot\.."
try{
 $fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
 $kind=if($Unit -or $Bounds -or $Gesture -or $Marquee){'exe'}else{'winexe'}
 $entry=if($Menus){'MenuChecks'}elseif($Unit){'Checks'}elseif($Release){'ReleaseChecks'}elseif($Brand){'BrandChecks'}elseif($Drop){'DropChecks'}elseif($Surface){"SurfaceChecks"}elseif($Bounds){'BoundsChecks'}elseif($Vault){'VaultChecks'}elseif($Marquee){'MarqueeChecks'}elseif($Gesture){'GestureChecks'}elseif($Gather){'GatherChecks'}elseif($Bin){'BinChecks'}elseif($Drag){'DragChecks'}elseif($Collection){'CollectionChecks'}elseif($Files){'FileChecks'}else{'Settings'}
 & "$fx\csc.exe" /nologo /target:$kind /main:$entry /platform:x64 /optimize+ /win32manifest:app.manifest /win32icon:Shidao.ico /out:$OutFile /resource:marks.tsv,marks /lib:"$fx\WPF" /lib:"$env:windir\System32\WinMetadata" /r:Windows.UI.winmd,Windows.Foundation.winmd,Windows.Graphics.winmd,Windows.System.winmd,System.Runtime.dll,System.Runtime.WindowsRuntime.dll,System.Numerics.dll,System.Numerics.Vectors.dll /r:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,UIAutomationClient.dll,UIAutomationTypes.dll,System.Xaml.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Xml.Linq.dll *.cs Tests\$entry.cs
 if($LASTEXITCODE){throw "Compile failed"}
}finally{Pop-Location}
