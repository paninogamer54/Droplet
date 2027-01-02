# Compila Droplet.exe con il compilatore C# incluso in Windows.
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$md = "$env:WINDIR\System32\WinMetadata"
$refs = @(
  "$fw\WPF\PresentationFramework.dll", "$fw\WPF\PresentationCore.dll", "$fw\WPF\WindowsBase.dll",
  "$fw\WPF\UIAutomationClient.dll", "$fw\WPF\UIAutomationTypes.dll", "$fw\System.Xaml.dll", "$fw\System.Net.Http.dll", "$fw\System.Xml.dll", "$fw\System.Xml.Linq.dll", "$fw\System.Security.dll", "$fw\System.Web.Extensions.dll", "$fw\System.Windows.Forms.dll", "$fw\System.Drawing.dll", "$fw\System.Runtime.dll", "$fw\System.Runtime.InteropServices.WindowsRuntime.dll", "$fw\System.Runtime.WindowsRuntime.dll",
  "$md\Windows.Foundation.winmd", "$md\Windows.Data.winmd", "$md\Windows.Graphics.winmd", "$md\Windows.Globalization.winmd", "$md\Windows.Media.winmd", "$md\Windows.Storage.winmd"
) | ForEach-Object { "/r:$_" }
& "$fw\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ "/win32icon:$PSScriptRoot\Droplet.ico" "/resource:$PSScriptRoot\Droplet.ico,Droplet.ico" "/out:$PSScriptRoot\Droplet.exe" "/resource:$PSScriptRoot\Droplet.xaml,Droplet.xaml" "/resource:$PSScriptRoot\GlassEffect.ps,GlassEffect.ps" "/resource:$PSScriptRoot\LetterGlow.ps,LetterGlow.ps" "/resource:$PSScriptRoot\CHANGELOG.md,CHANGELOG.md" "/resource:$PSScriptRoot\CHANGELOG.en.md,CHANGELOG.en.md" $refs "$PSScriptRoot\*.cs"
exit $LASTEXITCODE

