#!/usr/bin/env bash
# Runs what CI runs on a pull request, before pushing.
#
# Usage: Scripts/check.sh [--integration] [--only plain|ai]
#
# Builds the solution in Release twice, the plain build and the AI build, and runs the unit tests of each the way the
# github workflows would. The plain build's unit tests run while the AI build builds, as the two have output folders
# of their own. Every build and test run sets FinTrackAi itself ignoring anything set in the props.
#
# --integration also runs the integration and browser tests, all of them on the plain build and the AI module's on the
# AI build. They need Docker and take a while. The published image tests are left to CI.
# --only checks one build.
#
# Each step's output goes to TestResults/check. A failed step shows the end of its log.
set -euo pipefail

repository="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
logs="$repository/TestResults/check"

usage() {
    echo "Usage: $0 [--integration] [--only plain|ai]" >&2
    exit 1
}

integration=false
only=""

while [[ $# -gt 0 ]]; do
    case "$1" in
        --integration)
            integration=true
            shift
            ;;
        --only)
            [[ $# -ge 2 && ( "$2" == "plain" || "$2" == "ai" ) ]] || usage
            only="$2"
            shift 2
            ;;
        *)
            usage
            ;;
    esac
done

cd "$repository"
rm -rf "$logs"
mkdir -p "$logs"

# Runs a step with its output in its own log, and records it when it fails
run_step() {
    local name="$1"
    shift
    local log="$logs/$name.log"
    local started=$SECONDS

    if "$@" > "$log" 2>&1; then
        echo "  passed  $name ($((SECONDS - started))s)"
        return 0
    fi

    echo "  FAILED  $name ($((SECONDS - started))s), see $log"
    echo "$name" >> "$logs/failures"
    return 1
}

build() {
    dotnet build -c Release -p:FinTrackAi="$1"
}

# The core's unit tests, as the Unit tests workflow runs them
plain_unit_tests() {
    local project
    local pids=()

    for project in Client Domain FinanceTracker Infrastructure; do
        run_step "plain-unit-$project" \
            dotnet test --project "Test/FinanceTracker.Tests.Unit.$project" -c Release --no-build \
            -p:FinTrackAi=false &
        pids+=($!)
    done

    local failed=0
    local pid

    for pid in "${pids[@]}"; do
        wait "$pid" || failed=1
    done

    return $failed
}

# The core's tests that meet the AI module, by category, then the module's own, as the Modules workflow runs them.
# Exit code 8 is no tests matching, fine for a project the module doesn't touch
ai_unit_tests() {
    local project
    local pids=()

    for project in Client FinanceTracker; do
        run_step "ai-unit-$project" \
            dotnet test --project "Test/FinanceTracker.Tests.Unit.$project" -c Release --no-build \
            -p:FinTrackAi=true -- --treenode-filter "/*/*/*/*[Category=AiModule]" --ignore-exit-code 8 &
        pids+=($!)
    done

    for project in Test/Modules/Ai/*/; do
        [[ -d "$project" ]] || continue
        run_step "ai-unit-$(basename "$project")" \
            dotnet test --project "$project" -c Release --no-build -p:FinTrackAi=true &
        pids+=($!)
    done

    local failed=0
    local pid

    for pid in "${pids[@]}"; do
        wait "$pid" || failed=1
    done

    return $failed
}

plain_checks() {
    run_step plain-build build false || return 1
    plain_unit_tests
}

ai_checks() {
    run_step ai-build build true || return 1
    ai_unit_tests
}

started=$SECONDS
echo "Checking like CI, logs in $logs"

# The AI build builds while the plain build's tests run. The two builds don't run together, as they restore the same
# projects
case "$only" in
    plain)
        plain_checks || true
        ;;
    ai)
        ai_checks || true
        ;;
    *)
        plain_tests=""

        if run_step plain-build build false; then
            plain_unit_tests &
            plain_tests=$!
        fi

        ai_checks || true

        if [[ -n "$plain_tests" ]]; then
            wait "$plain_tests" || true
        fi
        ;;
esac

# The integration tests start the app through Aspire, so they run one build at a time
if [[ "$integration" == true && ! -f "$logs/failures" ]]; then
    if [[ "$only" != "ai" ]]; then
        run_step plain-integration \
            dotnet test --project Test/FinanceTracker.Tests.Integration -c Release --no-build -p:FinTrackAi=false \
            || true
    fi

    if [[ "$only" != "plain" ]]; then
        run_step ai-integration \
            dotnet test --project Test/FinanceTracker.Tests.Integration -c Release --no-build -p:FinTrackAi=true \
            -- --treenode-filter "/*/*/*/*[Category=AiModule]" || true
    fi
fi

echo

if [[ ! -f "$logs/failures" ]]; then
    echo "Everything passed in $((SECONDS - started))s"
    exit 0
fi

while read -r name; do
    echo "== $name"
    errors="$(grep -E "error [A-Z]+[0-9]+|failed |FAILED|Failed!" "$logs/$name.log" | sort -u | tail -20 || true)"

    if [[ -n "$errors" ]]; then
        echo "$errors"
    else
        tail -20 "$logs/$name.log"
    fi

    echo
done < "$logs/failures"

echo "Failed in $((SECONDS - started))s"
exit 1
