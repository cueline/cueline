<#
.SYNOPSIS
    Packs Cueline's npm packages into artifacts/npm/*.tgz: @cueline/cli, one @cueline/cli-<platform>
    package per runtime asked for (the standalone cueline program), and @cueline/e2e. Publishes nothing.

.DESCRIPTION
    .github/workflows/release.yml runs it to make the packages it publishes to npmjs.com: once per platform
    with -PlatformsOnly and the program tools/standalone/publish.sh made for the GitHub Release (macOS on
    a macOS runner), and once with -SharedOnly. On a maintainer's machine it packs everything for this
    platform, to try the npm packages from a local registry or straight from the .tgz files:

        npm install --save-dev artifacts/npm/cueline-cli-<version>.tgz artifacts/npm/cueline-cli-win32-x64-<version>.tgz artifacts/npm/cueline-e2e-<version>.tgz
        npx --no-install cueline --version

    A platform package carries the standalone program in bin/: the one -Program names, or, without it, the
    one tools/standalone/publish.sh publishes for each runtime (through bash), so both are published with
    the same settings. Then it builds packages/e2e, copies packages/cli and packages/e2e to a staging
    folder, stamps the version on every package (and on @cueline/cli's optional dependencies) and runs
    npm pack. The package.json files in the repository are left unchanged: their version is a
    placeholder, the version is the release's.

    Every package gets the same version: Cueline's, which is the release tag without its "v" (v2.0.0 →
    2.0.0). @cueline/cli always names all four platform packages; the ones not packed in this run have
    to come from the same version's other runs (release.yml builds Apple silicon on macOS).

    Needs PowerShell 7 (pwsh) on Linux and macOS, or Windows PowerShell 5.1 on Windows.

    Needs node 20 or later and npm on the PATH; without -Program also bash and dotnet (the SDK in
    global.json). A macOS program is signed by the SDK only on macOS, so osx-* runtimes are refused
    anywhere else.

.PARAMETER Version
    The version for every package, e.g. 2.0.0 or 2.1.0-preview.1. Default: the newest v* tag reachable
    from HEAD, without the "v".

.PARAMETER Rids
    The runtimes to pack a platform package for: win-x64 (default), linux-x64, osx-arm64, osx-x64.

.PARAMETER Program
    The standalone program of the one runtime in -Rids, as tools/standalone/publish.sh leaves it in its
    program folder; it is not published again.

.PARAMETER PlatformsOnly
    Packs only the platform packages of -Rids, not @cueline/cli and @cueline/e2e.

.PARAMETER SharedOnly
    Packs only @cueline/cli and @cueline/e2e, no platform package (-Rids is ignored).

.PARAMETER Output
    Where the .tgz files go. Default: artifacts/npm in the repository root (ignored by git).

.EXAMPLE
    powershell -File tools/release/pack-npm.ps1

.EXAMPLE
    powershell -File tools/release/pack-npm.ps1 -Version 2.1.0-preview.1 -Rids win-x64,linux-x64

.EXAMPLE
    pwsh -File tools/release/pack-npm.ps1 -Version 2.0.0 -Rids linux-x64 -Program dist/program/linux-x64 -PlatformsOnly -Output dist/npm
#>
[CmdletBinding()]
param(
    [string] $Version,
    [string[]] $Rids = @('win-x64'),
    [string] $Output,
    [string] $Program,
    [switch] $PlatformsOnly,
    [switch] $SharedOnly
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repository = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$cliSource = Join-Path $repository 'packages/cli'
$e2eSource = Join-Path $repository 'packages/e2e'

function Invoke-Native {
    param([string] $File, [string[]] $Arguments, [string] $In = (Get-Location).Path)
    Push-Location $In
    try {
        & $File @Arguments
        if ($LASTEXITCODE -ne 0) { throw "$File $($Arguments -join ' ') failed with exit code $LASTEXITCODE (in $In)." }
    }
    finally { Pop-Location }
}

function Write-Utf8 {
    param([string] $Path, [string] $Text)
    [System.IO.File]::WriteAllText($Path, $Text, (New-Object System.Text.UTF8Encoding $false))
}

# Preconditions: the tools, the version and the runtimes, before anything is built.
$tools = if ($Program) { 'node', 'npm', 'git' } else { 'dotnet', 'bash', 'node', 'npm', 'git' }
foreach ($tool in $tools) {
    if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) { throw "$tool is not on the PATH; pack-npm.ps1 needs $($tools -join ', ')." }
}

$nodeMajor = [int]((& node --version).TrimStart('v').Split('.')[0])
if ($nodeMajor -lt 20) { throw "Node.js $(& node --version) is too old: the packages need Node.js 20 or later." }

if (-not $Version) {
    $tag = & git -C $repository describe --tags --abbrev=0 --match 'v*' 2>$null
    if ($LASTEXITCODE -ne 0 -or -not $tag) { throw 'No v* tag is reachable from HEAD; give the version with -Version.' }
    $Version = $tag.Trim().TrimStart('v')
}
if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') { throw "'$Version' is not a version like 2.0.0 or 2.1.0-preview.1." }

$platforms = Get-Content (Join-Path $cliSource 'platforms.json') -Raw | ConvertFrom-Json
$byRid = @{}
foreach ($key in $platforms.PSObject.Properties.Name) { $byRid[$platforms.$key.rid] = $key }

if ($PlatformsOnly -and $SharedOnly) { throw '-PlatformsOnly and -SharedOnly exclude each other.' }
$Rids = if ($SharedOnly) { @() } else { @($Rids | ForEach-Object { $_ -split ',' } | Where-Object { $_ }) }
$onMac = (Get-Variable IsMacOS -ErrorAction SilentlyContinue) -and $IsMacOS
foreach ($rid in $Rids) {
    if (-not $byRid.ContainsKey($rid)) { throw "No npm platform package for '$rid'; the runtimes are $($byRid.Keys -join ', ')." }
    if ($Program) { continue }
    if ($rid -eq 'osx-arm64' -and -not $onMac) { throw "$rid is built on macOS only: the SDK signs the program there, and an unsigned one is killed on Apple silicon." }
}

if ($Program) {
    if ($Rids.Count -ne 1) { throw '-Program is the program of one runtime: name exactly one in -Rids.' }
    if (-not (Test-Path (Join-Path $Program $platforms.($byRid[$Rids[0]]).executable))) { throw "$Program has no $($platforms.($byRid[$Rids[0]]).executable); give the program folder of tools/standalone/publish.sh." }
    $Program = (Resolve-Path $Program).Path
}

if (-not $Output) { $Output = Join-Path $repository 'artifacts/npm' }
New-Item -ItemType Directory -Force $Output | Out-Null
$Output = (Resolve-Path $Output).Path

$stage = Join-Path ([System.IO.Path]::GetTempPath()) "cueline-pack-npm-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory $stage | Out-Null
$packed = @()

function Invoke-Pack {
    param([string] $Folder)
    $json = (& npm pack --pack-destination $Output --json --ignore-scripts --loglevel=error 2>$null | Out-String)
    if ($LASTEXITCODE -ne 0) { throw "npm pack failed in $Folder." }
    $result = ($json | ConvertFrom-Json)[0]
    $script:packed += [pscustomobject]@{
        Package  = $result.name
        File     = Join-Path $Output $result.filename
        Packed   = $result.size / 1MB
        Unpacked = $result.unpackedSize / 1MB
    }
}

try {
    # The platform packages: the standalone program in bin/, as tools/standalone/publish.sh publishes it.
    foreach ($rid in $Rids) {
        $key = $byRid[$rid]
        $platform = $platforms.$key
        $name = "@cueline/cli-$key"
        $folder = Join-Path $stage "cli-$key"
        $bin = Join-Path $folder 'bin'

        $from = $Program
        if (-not $from) {
            Write-Host "Publishing the standalone cueline for $rid ..."
            $from = Join-Path $stage "program-$key"
            Invoke-Native bash @((Join-Path $repository 'tools/standalone/publish.sh'), $rid, $Version, '-', $from)
        }
        # The licence and the notices go beside bin/, as in every package; the .NET runtime's own licence and
        # notices stay with the program, in bin/licenses/dotnet-runtime/.
        New-Item -ItemType Directory $bin | Out-Null
        # -Force: on Linux and macOS PowerShell treats .playwright as hidden and would leave it out.
        Get-ChildItem -Force $from | Where-Object { $_.Name -notin 'LICENSE.txt', 'THIRD-PARTY-NOTICES.md' } | Copy-Item -Destination $bin -Recurse -Force

        # A Windows program carries Microsoft components under Microsoft's own terms, so "MIT" alone would be wrong.
        $license = 'MIT'
        $terms = ''
        if ($rid -like 'win-*') {
            $license = 'SEE LICENSE IN THIRD-PARTY-NOTICES.md'
            $terms = "`nCueline's own code is MIT; the Microsoft components in it stay under Microsoft's terms, which apply to whoever uses the program. See ``THIRD-PARTY-NOTICES.md``.`n"
        }

        # npm installs this package only where "os" and "cpu" match; @cueline/cli finds it by name.
        $manifest = @"
{
  "name": "$name",
  "version": "$Version",
  "description": "The standalone cueline program for $($platform.os) $($platform.cpu), installed by @cueline/cli.",
  "license": "$license",
  "repository": {
    "type": "git",
    "url": "https://github.com/cueline/cueline.git",
    "directory": "packages/cli"
  },
  "homepage": "https://cueline.maybesolutions.com/docs/",
  "bugs": {
    "url": "https://github.com/cueline/cueline/issues"
  },
  "os": ["$($platform.os)"],
  "cpu": ["$($platform.cpu)"],
  "files": ["bin", "README.md", "THIRD-PARTY-NOTICES.md"],
  "preferUnplugged": true
}
"@
        Write-Utf8 (Join-Path $folder 'package.json') ($manifest -replace "`r`n", "`n")
        Write-Utf8 (Join-Path $folder 'README.md') "# $name`n`nThe standalone ``cueline`` program for $($platform.os) $($platform.cpu). Install ``@cueline/cli``, which picks this package for the machine it runs on, and run ``npx --no-install cueline``.`n$terms"

        # The licence travels with every package (npm packs LICENSE by itself); the program also carries others' code.
        Copy-Item (Join-Path $repository 'LICENSE') $folder
        Copy-Item (Join-Path $repository 'THIRD-PARTY-NOTICES.md') $folder

        Push-Location $folder
        try { Invoke-Pack $folder } finally { Pop-Location }
    }

    if (-not $PlatformsOnly) {
        # @cueline/cli: the launcher, with the version stamped on it and on the platform packages it names.
        $cli = Join-Path $stage 'cli'
        New-Item -ItemType Directory $cli | Out-Null
        foreach ($each in 'bin', 'lib') { Copy-Item -Recurse (Join-Path $cliSource $each) (Join-Path $cli $each) }
        foreach ($each in 'package.json', 'platforms.json', 'README.md') { Copy-Item (Join-Path $cliSource $each) $cli }
        Copy-Item (Join-Path $repository 'LICENSE') $cli
        $stamps = @("version=$Version") + @($platforms.PSObject.Properties.Name | ForEach-Object { "optionalDependencies.@cueline/cli-$_=$Version" })
        Invoke-Native npm (@('pkg', 'set') + $stamps) $cli
        Push-Location $cli
        try { Invoke-Pack $cli } finally { Pop-Location }

        # @cueline/e2e: built from its sources, then packed from a copy with the version stamped.
        Write-Host 'Building @cueline/e2e ...'
        if (-not (Test-Path (Join-Path $e2eSource 'node_modules'))) { Invoke-Native npm @('ci', '--loglevel=error') $e2eSource }
        Invoke-Native npm @('run', 'build', '--silent') $e2eSource
        $e2e = Join-Path $stage 'e2e'
        New-Item -ItemType Directory $e2e | Out-Null
        Copy-Item -Recurse (Join-Path $e2eSource 'dist') (Join-Path $e2e 'dist')
        foreach ($each in 'package.json', 'README.md') { Copy-Item (Join-Path $e2eSource $each) $e2e }
        Copy-Item (Join-Path $repository 'LICENSE') $e2e
        Invoke-Native npm @('pkg', 'set', "version=$Version") $e2e
        Push-Location $e2e
        try { Invoke-Pack $e2e } finally { Pop-Location }
    }
}
finally {
    Remove-Item -Recurse -Force $stage -ErrorAction SilentlyContinue
}

Write-Host "`nVersion $Version, in ${Output}:"
foreach ($each in $packed) {
    Write-Host ('  {0,-26} {1,7:N1} MB packed, {2,7:N1} MB installed  {3}' -f $each.Package, $each.Packed, $each.Unpacked, (Split-Path $each.File -Leaf))
}
