param([string]$OutFile="..\Shidao.exe")
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try{
 $fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
 & "$fx\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /warn:4 /win32manifest:app.manifest /win32icon:Shidao.ico /out:$OutFile /resource:marks.tsv,marks /lib:"$fx\WPF" /lib:"$env:windir\System32\WinMetadata" /r:Windows.UI.winmd,Windows.Foundation.winmd,Windows.Graphics.winmd,Windows.System.winmd,System.Runtime.dll,System.Runtime.WindowsRuntime.dll,System.Numerics.dll,System.Numerics.Vectors.dll /r:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,UIAutomationClient.dll,UIAutomationTypes.dll,System.Xaml.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Xml.Linq.dll *.cs
 if($LASTEXITCODE){throw "Compile failed"}
}finally{Pop-Location}
