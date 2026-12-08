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

    Invoke-DotNet test --solution TaskManager.slnx `
        --results-directory artifacts/test-results `
        --results-directory-layout per-module `
        --coverlet `
        --coverlet-output-format cobertura `
        --coverlet-include '[TaskManager.*]*' `
        --coverlet-exclude '[*Tests]*' `
        --coverlet-exclude '[TaskManager.Api]Program' `
        --coverlet-exclude-by-file '**/Migrations/*.cs'

    Invoke-DotNet reportgenerator `
        '-reports:artifacts/test-results/**/*cobertura*.xml' `
        '-targetdir:artifacts/coverage' `
        '-reporttypes:Html;Cobertura;TextSummary'

    Get-Content artifacts/coverage/Summary.txt
    Write-Host 'HTML report: artifacts/coverage/index.html'
}
finally {
    Pop-Location
}
