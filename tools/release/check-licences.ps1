<#
.SYNOPSIS
    Opens every built package under -Path and fails when a licence file it has to carry is missing.

.DESCRIPTION
    Checked: the cueline .NET tool packages (Cueline.Cli*.nupkg), the standalone archives
    (cueline-<version>-<rid>.zip / .tar.gz) and the npm packages (cueline-*.tgz). The library packages
    carry no third-party code and are not checked. .github/workflows/release.yml runs it before anything
    is published.

    Needs PowerShell 7, or Windows PowerShell 5.1, and tar on the PATH.

.PARAMETER Path
    Folders with the packages; subfolders are searched too.

.EXAMPLE
    pwsh -File tools/release/check-licences.ps1 -Path dist
#>
[CmdletBinding()]
param([Parameter(Mandatory)][string[]] $Path)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Get-Entries {
    param([System.IO.FileInfo] $File)
    if ($File.Name -match '\.(nupkg|zip)$') {
        $zip = [System.IO.Compression.ZipFile]::OpenRead($File.FullName)
        try { return @($zip.Entries | Where-Object { $_.Length -gt 0 } | ForEach-Object { $_.FullName.Replace('\', '/') }) }
        finally { $zip.Dispose() }
    }
    # From the file's folder: GNU tar reads "C:\..." as a remote host.
    Push-Location $File.DirectoryName
    try {
        $entries = @(& tar -tzf $File.Name)
        if ($LASTEXITCODE -ne 0) { throw "tar could not read $($File.FullName)." }
        return $entries
    }
    finally { Pop-Location }
}

# What a program that carries Microsoft.Playwright, the MCP SDK and Microsoft's libraries has inside.
$carried = @(
    '.playwright/package/LICENSE'
    '.playwright/package/NOTICE'
    '.playwright/package/ThirdPartyNotices.txt'
    '.playwright/node/LICENSE'
    'licenses/Microsoft.Bcl.AsyncInterfaces/THIRD-PARTY-NOTICES.TXT'
    'licenses/Microsoft.Extensions.Logging.Abstractions/THIRD-PARTY-NOTICES.TXT'
    'licenses/Microsoft.Extensions.DependencyInjection.Abstractions/THIRD-PARTY-NOTICES.TXT'
    'licenses/System.Diagnostics.DiagnosticSource/THIRD-PARTY-NOTICES.TXT'
)
$runtime = @('licenses/dotnet-runtime/LICENSE.TXT', 'licenses/dotnet-runtime/THIRD-PARTY-NOTICES.TXT')
$sdk = 'ocr/WINDOWS-SDK-LICENSE.txt'
$library = 'licenses/dotnet-runtime/DOTNET-LIBRARY-LICENSE.txt'

function Get-Expected {
    param([string] $Name)
    switch -Regex ($Name) {
        '^Cueline\.Cli\.(win|linux|osx)-(x64|arm64)\..*\.nupkg$' {
            $os = $Matches[1]
            $root = "tools/net10.0/$os-$($Matches[2])/"
            $files = $carried + @(if ($os -eq 'win') { $sdk })
            return @('THIRD-PARTY-NOTICES.md') + @($files | ForEach-Object { $root + $_ })
        }
        '^Cueline\.Cli\.\d.*\.nupkg$' { return @('THIRD-PARTY-NOTICES.md') }
        '^cueline-cli-(win32|linux|darwin)-.*\.tgz$' {
            $files = $carried + $runtime + @(if ($Matches[1] -eq 'win32') { $sdk; $library })
            return @('package/LICENSE', 'package/THIRD-PARTY-NOTICES.md') + @($files | ForEach-Object { "package/bin/$_" })
        }
        '^cueline-(cli|e2e)-\d.*\.tgz$' { return @('package/LICENSE') }
        '^cueline-.*-(win|linux|osx)-(x64|arm64)\.(zip|tar\.gz)$' {
            $windows = $Matches[1] -eq 'win'
            $root = ($Name -replace '\.(zip|tar\.gz)$', '') + '/'
            $files = @('LICENSE.txt', 'THIRD-PARTY-NOTICES.md') + $carried + $runtime + @(if ($windows) { $sdk; $library })
            return @($files | ForEach-Object { $root + $_ })
        }
    }
    return @()
}

$checked = 0
$missing = @()
foreach ($file in Get-ChildItem -Path $Path -Recurse -File | Where-Object { $_.Name -match '\.(nupkg|zip|tar\.gz|tgz)$' }) {
    $expected = @(Get-Expected $file.Name)
    if ($expected.Count -eq 0) { continue }
    $entries = @(Get-Entries $file)
    $absent = @($expected | Where-Object { $entries -cnotcontains $_ })
    $missing += @($absent | ForEach-Object { "$($file.Name): $_" })
    $checked++
    Write-Host ('{0}: {1} of {2} licence files' -f $file.Name, ($expected.Count - $absent.Count), $expected.Count)
}

if ($checked -eq 0) { throw "No package to check under $($Path -join ', ')." }
if ($missing.Count -gt 0) { throw "Missing licence files:`n$($missing -join "`n")" }
Write-Host "All licence files are there, in $checked packages."
