<#
.SYNOPSIS
    Builds, tests, or publishes the wiki.
.EXAMPLE
    .\scrumpulse.ps1 build
    .\scrumpulse.ps1 test -SkipE2E
    .\scrumpulse.ps1 wiki
#>
param(
    [Parameter(Mandatory, Position = 0)]
    [ValidateSet('build', 'test', 'wiki')]
    [string] $Task,

    [switch] $SkipE2E
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$ui = Join-Path $PSScriptRoot 'src\ScrumPulse.UI'
$wikiRemote = 'https://github.com/RanjithaSavandaiah/ScrumPulse.wiki.git'

function Build {
    dotnet build "$PSScriptRoot\ScrumPulse.slnx" -warnaserror
    npm ci --prefix $ui
    npm run build --prefix $ui
}

function Test {
    dotnet test "$PSScriptRoot\ScrumPulse.slnx"
    npm run test:ci --prefix $ui
    if (-not $SkipE2E) { npm run test:e2e --prefix $ui }
}

# The wiki repository only exists after its first page was created on GitHub.
function Publish-Wiki {
    $clone = Join-Path ([IO.Path]::GetTempPath()) "scrumpulse-wiki-$(Get-Random)"
    git clone --quiet $wikiRemote $clone

    try {
        Remove-Item "$clone\*.md"
        Copy-Item "$PSScriptRoot\wiki\*.md" $clone

        if (git -C $clone status --porcelain) {
            git -C $clone add -A
            git -C $clone commit --quiet -m 'Update wiki'
            git -C $clone push --quiet
        }
    }
    finally {
        Remove-Item $clone -Recurse -Force
    }
}

switch ($Task) {
    'build' { Build }
    'test' { Test }
    'wiki' { Publish-Wiki }
}
