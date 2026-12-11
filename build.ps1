$ErrorActionPreference = 'Stop'

$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'The .NET Framework 4.x C# compiler is required.'
}

Push-Location -LiteralPath $PSScriptRoot
try {
    New-Item -ItemType Directory -Path dist -Force | Out-Null
    $compilerArgs = @(
        '/nologo', '/target:winexe', '/optimize+', '/warnaserror', '/platform:anycpu',
        '/out:dist\Spider-Man Water Reminder.exe', '/win32manifest:app.manifest',
        '/resource:spider-man.png,SpiderMan.png', '/reference:System.Drawing.dll',
        '/reference:System.Windows.Forms.dll', 'Program.cs', 'Overlay.cs', 'Motion.cs', 'Comic.cs'
    )
    & $compiler @compilerArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Build failed with compiler exit code $LASTEXITCODE."
    }
} finally {
    Pop-Location
}
