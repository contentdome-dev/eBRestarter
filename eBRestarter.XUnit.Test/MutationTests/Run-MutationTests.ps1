<#
.SYNOPSIS
    Runs the mutation tests with Stryker.NET.

.DESCRIPTION
    Stryker changes the compiled code of one project at a time in small steps (mutants), for example
    ">" to ">=" or "true" to "false", and runs the tests against every mutant. A mutant that no test
    notices points to a gap in the tests. The tests that close these gaps carry the trait
    Category=Mutation and live in this folder.

    The settings are in stryker-config.json next to this script. Calls to logging methods, checks of
    the log level (IsEnabled) and ConfigureAwait are not mutated, and the architecture tests are
    skipped because they cannot detect a changed behavior.

    The HTML reports are written to TestResults\Mutation\<project>\reports\mutation-report.html in the
    test project. At the end, the test project is built again, because Stryker replaces assemblies in
    its output folder.

.PARAMETER Project
    The projects to mutate. Default: Domain, Application, Presentation and Infrastructure.
    The WinUI project cannot be mutated because the tests cannot load WinUI.

.PARAMETER Concurrency
    Number of parallel test sessions. Default: half of the logical processors.

.PARAMETER Since
    Only mutate the files that differ from this branch or commit, for example main.

.EXAMPLE
    .\Run-MutationTests.ps1 -Project Application

.EXAMPLE
    .\Run-MutationTests.ps1 -Since main
#>
[CmdletBinding()]
param(
    [ValidateSet('Domain', 'Application', 'Presentation', 'Infrastructure')]
    [string[]] $Project = @('Domain', 'Application', 'Presentation', 'Infrastructure'),

    [ValidateRange(0, 256)]
    [int] $Concurrency = 0,

    [string] $Since = ''
)

$ErrorActionPreference = 'Stop'

$testProjectDirectory = Split-Path -Parent $PSScriptRoot
$failedProjects = @()

Push-Location $testProjectDirectory
try {
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) {
        throw 'dotnet tool restore failed.'
    }

    foreach ($name in $Project) {
        $strykerArguments = @(
            'stryker',
            '--config-file', 'MutationTests\stryker-config.json',
            '--project', "eBRestarter.$name.csproj",
            '--output', "TestResults\Mutation\$name",
            '--skip-version-check'
        )

        if ($Concurrency -gt 0) {
            $strykerArguments += @('--concurrency', $Concurrency)
        }

        if ($Since) {
            $strykerArguments += "--since:$Since"
        }

        Write-Host "`n=== Mutation tests for eBRestarter.$name ===" -ForegroundColor Cyan
        & dotnet @strykerArguments

        if ($LASTEXITCODE -ne 0) {
            $failedProjects += $name
        }
    }
}
finally {
    try {
        # Stryker keeps a copy of every original assembly next to the mutated one ("*.stryker-unchanged").
        # After an aborted run the mutated assembly is still in place, so the copies are moved back first.
        Write-Host "`nRestoring the regular build output of the test project ..." -ForegroundColor Cyan
        Get-ChildItem -LiteralPath (Join-Path $testProjectDirectory 'bin') -Recurse -Filter '*.stryker-unchanged' -ErrorAction SilentlyContinue |
            ForEach-Object {
                $copy = $_
                try {
                    Move-Item -LiteralPath $copy.FullName -Destination ($copy.FullName -replace '\.stryker-unchanged$', '') -Force
                }
                catch {
                    # A test host that still runs can lock the file; the rebuild below replaces the assembly anyway.
                    Write-Warning "Could not restore $($copy.FullName): $($_.Exception.Message)"
                }
            }

        dotnet build eBRestarter.XUnit.Test.csproj --nologo --verbosity quiet
        $rebuildFailed = $LASTEXITCODE -ne 0
    }
    finally {
        Pop-Location
    }
}

if ($rebuildFailed) {
    throw 'Rebuilding the test project failed, so its bin folder may still contain mutated assemblies. Close running test hosts and build the test project again before running the tests.'
}

foreach ($name in $Project) {
    $report = Join-Path $testProjectDirectory "TestResults\Mutation\$name\reports\mutation-report.html"
    if (Test-Path $report) {
        Write-Host "Report for ${name}: $report"
    }
}

if ($failedProjects.Count -gt 0) {
    throw "Stryker failed for: $($failedProjects -join ', ')"
}
