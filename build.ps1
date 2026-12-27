# Build in a separate checkout. Each run replaces the local executables.
# Compile the agent first so the desktop app can embed the file it installs.
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $fx="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
    $ref=@('System.Xaml.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll','System.Windows.Forms.dll','System.Drawing.dll') | ForEach-Object {"/reference:$fx\$_"}
    $ref+="/reference:$fx\System.Management.dll"
    $ref+="/reference:$fx\Microsoft.CSharp.dll"
    & "$fx\csc.exe" /nologo /codepage:65001 /platform:x64 /optimize+ /target:winexe /out:Dove4Agent.exe @ref Power.cs Firmware.cs Policy.cs Agent.cs
    if ($LASTEXITCODE) { throw 'Agent build failed' }
    & "$fx\csc.exe" /nologo /codepage:65001 /platform:x64 /optimize+ /target:winexe /out:Dove4Daily.exe /resource:Panel.xaml,Panel.xaml /resource:Dove4Agent.exe,Dove4Agent.exe @ref Power.cs Panel.cs Firmware.cs Observation.cs Policy.cs Setup.cs
    if ($LASTEXITCODE) { throw 'App build failed' }
    & "$fx\csc.exe" /nologo /codepage:65001 /platform:x64 /optimize+ /out:Check.exe @ref Power.cs Check.cs Firmware.cs Observation.cs Policy.cs Setup.cs
    if ($LASTEXITCODE) { throw 'Check build failed' }
    # The default suite uses simulated firmware and one live Windows power sample.
    .\Check.exe
    if ($LASTEXITCODE) { throw 'Power read or tests failed' }
} finally { Pop-Location }
