#!/bin/sh
# Runs the platform-neutral tests and writes TRX and JUnit reports to /artifacts.
# The exit code is that of the first failing test project, so that "docker compose run" fails too.
set -u
results=/artifacts
mkdir -p "$results"
status=0
for project in LightPOS.UnitTests LightPOS.IntegrationTests; do
    dotnet test --project "tests/$project" -c Release --no-build \
        --results-directory "$results" \
        --report-xunit-trx --report-xunit-trx-filename "$project.trx" \
        --report-xunit-junit --report-xunit-junit-filename "$project.junit.xml"
    code=$?
    if [ "$status" -eq 0 ] && [ "$code" -ne 0 ]; then status=$code; fi
done
exit "$status"
