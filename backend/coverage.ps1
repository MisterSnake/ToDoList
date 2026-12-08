# Runs the unit and integration tests and merges their coverage into one report in artifacts/coverage.
# Requires a running Docker engine (integration tests use Testcontainers).
$ErrorActionPreference = 'Stop'

function Invoke-DotNet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

Push-Location $PSScriptRoot
try {
    # Remove earlier results so that stale coverage is never merged into the new report.
    foreach ($directory in 'artifacts/test-results', 'artifacts/coverage') {
        if (Test-Path $directory) { Remove-Item -Recurse -Force $directory }
    }

    Invoke-DotNet tool restore

    # A failing test must not cost the report: its status is returned after the report is written.
    & dotnet test --solution TaskManager.slnx `
        --results-directory artifacts/test-results `
        --results-directory-layout per-module `
        --coverlet `
        --coverlet-output-format cobertura `
        --coverlet-include '[TaskManager.*]*' `
        --coverlet-exclude '[*Tests]*' `
        --coverlet-exclude '[TaskManager.Api]Program' `
        --coverlet-exclude-by-file '**/Migrations/*.cs'
    $testStatus = $LASTEXITCODE

    Invoke-DotNet reportgenerator `
        '-reports:artifacts/test-results/**/*cobertura*.xml' `
        '-targetdir:artifacts/coverage' `
        '-reporttypes:Html;Cobertura;TextSummary;MarkdownSummaryGithub'

    Get-Content artifacts/coverage/Summary.txt
    Write-Host 'HTML report: artifacts/coverage/index.html'
    if ($testStatus -ne 0) { exit $testStatus }
}
finally {
    Pop-Location
}
