[CmdletBinding()]
param([string] $MakeNsis)

$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET'
$compiler = @('Framework64', 'Framework') |
    ForEach-Object { Join-Path $framework "$_\v4.0.30319\csc.exe" } |
    Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } |
    Select-Object -First 1
if (!$compiler) { throw 'The .NET Framework 4.x C# compiler (csc.exe) was not found.' }

if ($MakeNsis) {
    $MakeNsis = (Resolve-Path -LiteralPath $MakeNsis).Path
} else {
    $command = Get-Command makensis.exe -ErrorAction SilentlyContinue
    if ($command) { $MakeNsis = $command.Source }
    if (!$MakeNsis) {
        $MakeNsis = @(${env:ProgramFiles(x86)}, $env:ProgramFiles) |
            Where-Object { $_ } |
            ForEach-Object { Join-Path $_ 'NSIS\makensis.exe' } |
            Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } |
            Select-Object -First 1
    }
}
if (!$MakeNsis) { throw 'Install NSIS 3 or pass -MakeNsis with the full path to makensis.exe.' }

Push-Location -LiteralPath $PSScriptRoot
try {
    [void][IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'build\payload'))
    [void][IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'dist'))
    $common = @('/nologo', '/optimize+', '/target:winexe', '/platform:anycpu', '/codepage:65001',
        '/win32manifest:src\milkfrog.manifest', '/win32icon:assets\MilkFrog.ico',
        '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll')
    $locator = @('src\ShakeDetector.cs', 'src\FrameClock.cs', 'src\InputGuard.cs',
        'src\NativeCursor.cs', 'src\CursorZoom.cs', 'src\Locator.cs')
    & $compiler @common '/out:build\payload\MilkFrogLocator.exe' @locator
    if ($LASTEXITCODE -ne 0) { throw 'Could not compile the cursor locator.' }

    $previews = @('Arrow', 'Hand', 'Wait') |
        ForEach-Object { "/resource:assets\ui\$_.png,preview.$_.png" }
    & $compiler @common '/out:build\payload\MilkFrogApp.exe' @previews 'src\Manager.cs' 'src\Settings.cs' 'src\NativeCursor.cs'
    if ($LASTEXITCODE -ne 0) { throw 'Could not compile the pointer manager.' }

    & $MakeNsis /V2 /INPUTCHARSET UTF8 'installer\MilkFrog.nsi'
    if ($LASTEXITCODE -ne 0) { throw 'Could not create the installer.' }
    Get-FileHash -Algorithm SHA256 -LiteralPath 'dist\MilkFrogCursor-Setup.exe'
} finally {
    Pop-Location
}
