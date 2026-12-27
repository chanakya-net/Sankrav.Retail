#!/usr/bin/env bash
# Runs the delivery helper and workflow contract tests. Build runs it before it publishes anything.
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/../.."
python3 eng/test-bootstrap-packages.py
.github/scripts/tests/detect-changed-projects.test.sh
.github/scripts/tests/workflow-contracts.test.sh
bash .github/scripts/tests/frontend-image-contract.test.sh
bash .github/scripts/tests/migration-token.test.sh
