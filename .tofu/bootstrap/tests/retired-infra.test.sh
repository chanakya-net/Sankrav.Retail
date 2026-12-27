#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/../.."

# The infrastructure identity that could apply from GitHub is deleted. Nothing may bring it back.
ruby <<'RUBY'
refs = Dir["**/*.{tf,tofu,tf.json,tofu.json}"].select do |path|
  File.foreach(path).any? { |line| line.match?(/\b(?:infra_apply|id-retail-infra-dev|dev-infra)\b/) }
end
abort "The deleted infrastructure identity must not return: #{refs.join(', ')}" unless refs.empty?
RUBY
