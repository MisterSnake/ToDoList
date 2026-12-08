#!/usr/bin/env bash
# Runs the unit and integration tests and merges their coverage into one report in artifacts/coverage.
# Requires a running Docker engine (integration tests use Testcontainers).
set -euo pipefail

cd "$(dirname "$0")"

# Remove earlier results so that stale coverage is never merged into the new report.
rm -rf artifacts/test-results artifacts/coverage

dotnet tool restore

# A failing test must not cost the report: its status is returned after the report is written.
test_status=0
dotnet test --solution TaskManager.slnx \
  --results-directory artifacts/test-results \
  --results-directory-layout per-module \
  --coverlet \
  --coverlet-output-format cobertura \
  --coverlet-include "[TaskManager.*]*" \
  --coverlet-exclude "[*Tests]*" \
  --coverlet-exclude "[TaskManager.Api]Program" \
  --coverlet-exclude-by-file "**/Migrations/*.cs" || test_status=$?

dotnet reportgenerator \
  "-reports:artifacts/test-results/**/*cobertura*.xml" \
  "-targetdir:artifacts/coverage" \
  "-reporttypes:Html;Cobertura;TextSummary;MarkdownSummaryGithub"

cat artifacts/coverage/Summary.txt
echo "HTML report: artifacts/coverage/index.html"
exit "$test_status"
