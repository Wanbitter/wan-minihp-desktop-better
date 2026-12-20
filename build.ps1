$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $compiler = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    if (!(Test-Path $compiler)) { $compiler = "$env:windir\Microsoft.NET\Framework\v4.0.30319\csc.exe" }
    & $compiler /nologo /codepage:65001 /target:winexe /unsafe /optimize+ /win32icon:Dock029.ico /resource:Dock029.ico,Dock.ico /out:Launcher044.exe Dock044.cs
    if ($LASTEXITCODE) { throw 'Build failed' }
} finally { Pop-Location }

