#!/usr/bin/env bash
set -euo pipefail

repository_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"

ruby - "${repository_root}" <<'RUBY'
require "yaml"
require "tempfile"

root = ARGV.fetch(0)
workflow_dir = File.join(root, ".github", "workflows")

def assert(condition, message)
  raise message unless condition
end

def load_workflow(workflow_dir, name)
  path = File.join(workflow_dir, name)
  document = YAML.load_file(path)
  assert(document.is_a?(Hash), "#{name}: workflow must be a mapping")
  document
end

def triggers(workflow)
  value = workflow["on"]
  assert(value.is_a?(Hash), "workflow trigger must be an explicit mapping")
  value
end

def commands(job)
  rendered = []
  job_env = job.fetch("env", {})
  rendered.concat(job_env.values.map(&:to_s)) if job_env.is_a?(Hash)
  Array(job["steps"]).each do |step|
    next unless step.is_a?(Hash)

    rendered << step.fetch("run", "").to_s
    step_env = step.fetch("env", {})
    rendered.concat(step_env.values.map(&:to_s)) if step_env.is_a?(Hash)
    with_values = step.fetch("with", {})
    rendered.concat(with_values.values.map(&:to_s)) if with_values.is_a?(Hash)
  end
  rendered.join("\n")
end

plan = load_workflow(workflow_dir, "infra-plan.yml")
build = load_workflow(workflow_dir, "build.yml")
mobile = load_workflow(workflow_dir, "mobile.yml")

tofu_version_path = ".tofu/.opentofu-version"
assert(File.read(File.join(root, tofu_version_path)).strip.match?(/\A\d+\.\d+\.\d+\z/),
       "Dev must pin a specific OpenTofu release")
assert(triggers(plan).dig("pull_request", "paths").include?(tofu_version_path),
       "Changing the OpenTofu pin must trigger the infrastructure checks")
setup_steps = plan.fetch("jobs").values.flat_map { |job| Array(job["steps"]) }.select do |step|
  step.fetch("uses", "").start_with?("opentofu/setup-opentofu@")
end
assert(!setup_steps.empty? && setup_steps.all? { |step| step.dig("with", "tofu_version_file") == tofu_version_path },
       "The infrastructure checks must install the pinned OpenTofu version")

%w[
  backend-pr-ci.yml
  backend-main-ci.yml
  frontend-pr-ci.yml
  frontend-main-ci.yml
  hsn-finder-ai-ci.yml
].each do |duplicate_workflow|
  assert(
    !File.exist?(File.join(workflow_dir, duplicate_workflow)),
    "#{duplicate_workflow} duplicates application validation from build.yml",
  )
end

Dir.glob(File.join(workflow_dir, "*.{yml,yaml}")).sort.each do |path|
  workflow = load_workflow(workflow_dir, File.basename(path))
  run_name = workflow.fetch("run-name", "").to_s
  assert(run_name.include?("github.workflow"), "#{File.basename(path)}: run name omits workflow")
  assert(
    run_name.include?("github.event.pull_request.number") &&
      run_name.include?("github.ref_name"),
    "#{File.basename(path)}: run name omits event context",
  )
end

[plan, build, mobile].each do |workflow|
  workflow.fetch("jobs").each do |job_name, job|
    checkout_steps = Array(job["steps"]).select do |step|
      step.is_a?(Hash) && step.fetch("uses", "").start_with?("actions/checkout@")
    end
    checkout_steps.each do |step|
      assert(
        step.dig("with", "persist-credentials") == false,
        "checkout must not persist a workflow token into the build context",
      )
    end
  end
end

plan_triggers = triggers(plan)
assert(plan_triggers.key?("pull_request"), "the infrastructure checks must run for pull requests")
assert(!plan_triggers.key?("pull_request_target"), "the infrastructure checks must reject pull_request_target")
plan_paths = plan_triggers.dig("pull_request", "paths")
assert(
  plan_paths.include?(".tofu/envs/**") &&
    plan_paths.include?(".tofu/modules/**") &&
    plan_paths.include?(".tofu/scripts/**"),
  "the infrastructure checks must cover the Dev root, its modules and scripts",
)
assert(plan["permissions"] == { "contents" => "read" } && plan.fetch("jobs").keys == ["validate"],
       "The infrastructure checks must only read the repository")
assert(!plan.to_s.match?(/azure\/login|AZURE_|TF_VAR_|id-token/), "The infrastructure checks must never sign in to Azure")
# The apps run on the cluster, and the owner applies .tofu by hand.
%w[deploy-dev.yml infra-apply.yml oidc-smoke-test.yml].each do |former|
  assert(!File.exist?(File.join(workflow_dir, former)), "#{former} belonged to the former hosting")
end

build_jobs = build.fetch("jobs")
build_triggers = triggers(build)
assert(
  build_triggers.key?("pull_request"),
  "release workflow must validate changed images before merge",
)
publish = build_jobs.fetch("publish_images")
publish_condition = publish.fetch("if")
assert(
  publish.fetch("needs") == %w[changes validate] &&
    publish_condition.include?("needs.validate.result == 'success'") &&
    publish_condition.include?("github.ref == 'refs/heads/main'") &&
    publish_condition.include?("github.event_name == 'push'") &&
    publish_condition.include?("github.event_name == 'workflow_dispatch'") &&
    !publish_condition.include?("inputs."),
  "Only main publication can push images after validation",
)
writers = build_jobs.select { |_, job| job.dig("permissions", "packages") == "write" }
assert(writers.keys == ["publish_images"], "Registry write must be scoped to publication")
assert(
  publish.dig("strategy", "matrix", "image") == "${{ fromJSON(needs.changes.outputs.release_images) }}",
  "Publish the release set selected by change detection",
)
publisher_steps = publish.fetch("steps")
image_build = publisher_steps.find { |step| step.fetch("uses", "").start_with?("docker/build-push-action@") }
scan = publisher_steps.find { |step| step.fetch("uses", "").start_with?("aquasecurity/trivy-action@") }
record = publisher_steps.find { |step| step.fetch("uses", "").start_with?("actions/upload-artifact@") }
assert(image_build.dig("with", "push") == true && image_build.dig("with", "file").include?("matrix.image.dockerfile"),
       "Published images must use the selected Dockerfile")
image_path = publisher_steps.find { |step| step["id"] == "image_path" }
reference = publisher_steps.find { |step| step["id"] == "reference" }
assert(image_path.fetch("run").include?('${GITHUB_REPOSITORY,,}') &&
       image_build.dig("with", "tags") == "${{ steps.image_path.outputs.path }}:${{ github.sha }}" &&
       reference.dig("env", "IMAGE_PATH") == "${{ steps.image_path.outputs.path }}",
       "Use the same lowercase GHCR path for the published tag and the scanned digest")
assert(scan.dig("with", "image-ref").include?("steps.reference.outputs.image") && scan.dig("with", "exit-code") == "1",
       "Scan the published digest and fail on findings before recording it")
assert(publisher_steps.index(scan) < publisher_steps.index(record), "Only record scanned digests")
assert(build_jobs.dig("publish_manifest", "needs") == "publish_images", "Manifest follows the entire publish matrix")
manifest_condition = build_jobs.dig("publish_manifest", "if")
assert(manifest_condition.include?("!cancelled()") &&
       manifest_condition.include?("github.ref == 'refs/heads/main'") &&
       manifest_condition.include?("needs.publish_images.result == 'success'"),
       "Manifest creation must accept skipped upstream checks after all main image jobs succeed")
assert(!build_jobs.fetch("publish_manifest").key?("environment"), "Publishing cannot request deployment approval")
# Validation is scoped: each project is built and tested by its own job, and
# only when a change can affect it. detect-changed-projects.sh owns the mapping
# from changed paths to projects (its own test covers the mapping itself).
validation_job_names = %w[changes contracts backend_analysis backend merchant_web images]
validation_job_names.each do |job_name|
  assert(build_jobs.key?(job_name), "#{job_name} validation job missing")
end
validation_job = build_jobs.fetch("validate")
assert(
  validation_job["needs"] == validation_job_names,
  "the validation gate must follow every validation job",
)
assert(
  validation_job.fetch("if").include?("always()"),
  "the validation gate must report even when project jobs are skipped or fail",
)
gate_commands = commands(validation_job)
%w[changes contracts].each do |job_name|
  assert(
    gate_commands.include?("needs.#{job_name}.result"),
    "the validation gate ignores #{job_name}",
  )
end
%w[backend_analysis backend merchant_web images].each do |job_name|
  assert(
    gate_commands.include?("needs.#{job_name}.result"),
    "the validation gate ignores #{job_name}",
  )
  assert(
    build_jobs.fetch(job_name)["needs"] == "changes",
    "#{job_name} must be selected by change detection",
  )
  assert(
    build_jobs.fetch(job_name).fetch("if").include?("needs.changes.outputs."),
    "#{job_name} must run only for the projects a change affects",
  )
end

changes_job = build_jobs.fetch("changes")
changes_commands = commands(changes_job)
assert(
  changes_commands.include?(".github/scripts/detect-changed-projects.sh"),
  "change detection must use the tested detection script",
)
assert(
  changes_commands.include?("--all"),
  "change detection must validate everything when no base commit is comparable",
)
%w[backend_suites images release_images merchant_web].each do |output|
  assert(
    changes_job.dig("outputs", output).to_s.include?("steps.detect.outputs.#{output}"),
    "change detection does not publish #{output}",
  )
end
detect_script = File.read(File.join(root, ".github", "scripts", "detect-changed-projects.sh"))

# A required check cannot rely on workflow-level pull-request filters. The
# detector selects the native builds while the same gate reports on docs-only PRs.
assert(triggers(mobile).fetch("pull_request") == { "branches" => ["main"] },
       "Mobile validation must always return a PR result")
assert(mobile.fetch("permissions") == { "contents" => "read" }, "Mobile builds cannot request write permissions")
assert(triggers(mobile).fetch("schedule").any? { |entry| entry.fetch("cron").match?(/\A\d+ \d+ \* \* \*\z/) },
       "Run full native regression daily")
mobile_paths = triggers(mobile).dig("push", "paths")
%w[
  .github/workflows/mobile.yml .github/scripts/detect-changed-projects.sh .gitignore
  scripts/quality/mobile* scripts/quality/mobile/** scripts/quality/scope.mjs
  scripts/quality/web-packages.mjs src/mobile/** src/backend/sankrav-retail/** src/backend/shared/** src/backend/tests/contracts/**
  src/frontend/shared/ui/styles/tokens.css src/frontend/shared/ui/src/theme/**
  src/frontend/shared/ui/fonts/** src/frontend/sankrav-retail/public/icons/**
  src/frontend/sankrav-retail/public/assets/i18n/** src/frontend/package.json src/frontend/bun.lock
].each { |path| assert(mobile_paths.include?(path), "Missing mobile push filter for #{path}") }
assert(mobile_paths.last == "!**/*.md", "Skip docs-only pushes for native builds")
mobile_jobs = mobile.fetch("jobs")
mobile_detect = mobile_jobs.fetch("changes")
mobile_commands = commands(mobile_detect)
%w[.github/scripts/detect-changed-projects.sh --all --no-renames].each do |expected|
  assert(mobile_commands.include?(expected), "Mobile detection needs #{expected}")
end
%w[checks android ios].each do |name|
  job = mobile_jobs.fetch(name)
  selection = "mobile_#{name}"
  assert(mobile_detect.fetch("outputs").fetch(selection).include?("steps.detect.outputs.#{selection}"),
         "Mobile detector omits #{name}")
  assert(job.fetch("needs") == "changes" && job.fetch("if").include?("needs.changes.outputs.#{selection} == 'true'"),
         "Mobile job #{name} must respect the selector")
  script = name == "checks" ? "mobile" : name
  assert(commands(job).include?("bun run check:#{script}"), "Mobile CI must reuse check:#{script}")
end
android = mobile_jobs.fetch("android")
android_devices = mobile_jobs.fetch("android_devices")
ios = mobile_jobs.fetch("ios")
assert(android_devices.fetch("needs") == "changes" && android_devices.fetch("if") == android.fetch("if"),
       "Each Android change needs the device tests")
assert(android_devices.dig("strategy", "matrix", "include").map { |item| item.fetch("api") }.sort == ["33", "37.2"],
       "Android must test the minimum and current OS")
assert(commands(android_devices).include?("android/emulator.sh"), "Missing Android transitions")
{"checks" => android, "devices" => android_devices}.each do |scope, job|
  assert(job.fetch("runs-on").start_with?("ubuntu-"), "Android builds run on Linux")
  steps = job.fetch("steps")
  wrapper = steps.index { |step| step.fetch("uses", "").start_with?("gradle/actions/wrapper-validation@") }
  cache = steps.index { |step| step.fetch("uses", "").start_with?("actions/cache@") }
  assert(wrapper && cache && wrapper < cache, "Validate the Gradle wrapper before restoring its cached distribution")
  key = steps[cache].dig("with", "key")
  assert(key.include?("-#{scope}-"), "The #{scope} job resolves its own dependency set and needs its own Gradle cache")
  %w[*.gradle.kts *.lockfile gradle/**].each do |input|
    assert(key.include?(input), "Include #{input} in the Gradle cache fingerprint")
  end
end
assert(ios.fetch("runs-on").start_with?("xcode-"), "iOS builds need an Xcode runner")
pin = File.read(File.join(root, "src/mobile/ios/.xcode-version")).strip
assert(ios.dig("env", "DEVELOPER_DIR") == "/Applications/Xcode_#{pin}.app/Contents/Developer", "Xcode pin drifted")
minimum_ios = mobile_jobs.fetch("ios_18")
assert(minimum_ios.fetch("if") == ios.fetch("if") && commands(minimum_ios).include?("ios/minimum.sh"),
       "Each iOS change needs the minimum-version suite on an older simulator host")
shared_mobile = mobile_jobs.fetch("checks")
assert(commands(shared_mobile).include?("mobile/scan.sh"), "Mobile diffs must be scanned")
steps = shared_mobile.fetch("steps")
review = steps.find { |step| step.fetch("uses", "").start_with?("actions/dependency-review-action@") }
assert(review && review.dig("with", "allow-licenses").split(/,\s*/).include?("AGPL-3.0-only"), "Review licenses including our own")
scan = steps.find { |step| step.fetch("uses", "").start_with?("aquasecurity/trivy-action@") }
assert(scan && scan.dig("with", "list-all-pkgs") == true && commands(shared_mobile).include?("reports.py vulnerabilities"),
       "Missing Gradle package vulnerability or coverage check")
mobile_jobs.each_value do |job|
  job.fetch("steps").each do |step|
    next unless step.key?("uses")
    assert(step["uses"].match?(/@[0-9a-f]{40}\z/), "Require immutable mobile action revisions")
  end
end
gate = mobile_jobs.fetch("validate")
assert(gate.fetch("needs") == %w[changes checks android android_devices ios ios_18] && gate.fetch("if") == "always()", "Incomplete mobile gate")
assert(gate.fetch("name") == "Mobile validation", "The mobile branch protection context must remain stable")
Tempfile.create("mobile-summary") do |summary|
  state = { "GITHUB_STEP_SUMMARY" => summary.path, "DETECTION" => "success" }
  companions = {"ANDROID" => "ANDROID_DEVICES_RESULT", "IOS" => "IOS_18_RESULT"}
  companions.each_value { |result| state[result] = "skipped" }
  %w[CHECKS ANDROID IOS].each do |key|
    state["#{key}_SELECTED"] = "false"
    state["#{key}_RESULT"] = "skipped"
  end
  run = lambda { |env| system(state.merge(env), "bash", "-c", gate.fetch("steps").first.fetch("run")) }
  assert(run.call({}), "Intentional mobile skips should pass")
  assert(!run.call("DETECTION" => "failure"), "Failed mobile detection must block the gate")
  %w[CHECKS ANDROID IOS].each do |key|
    state["#{key}_SELECTED"] = "true"
    %w[skipped cancelled failure].each do |result|
      assert(!run.call("#{key}_RESULT" => result), "Selected #{key} job cannot finish with #{result}")
    end
    state["#{key}_RESULT"] = "success"
    if (companion = companions[key])
      assert(!run.call({}), "A skipped #{companion} must block validation")
      state[companion] = "success"
    end
    assert(run.call({}), "Mobile gate rejected a selected successful job")
  end
end

backend_job = build_jobs.fetch("backend")
backend_commands = commands(backend_job)
backend_test = backend_job.fetch("steps").find { |step| step["name"] == "Test backend" }
assert(
  backend_job.dig("strategy", "matrix", "suite").to_s.include?("needs.changes.outputs.backend_suites"),
  "backend suites must come from change detection",
)
assert(
  backend_commands.scan("dotnet test").length == 1,
  "backend tests must have exactly one owner in application validation",
)
all_validation_commands = validation_job_names.map { |name| commands(build_jobs.fetch(name)) }.join("\n")
assert(
  all_validation_commands.scan("dotnet test").length == 1,
  "backend tests must have exactly one owner in application validation",
)
assert(
  backend_commands.include?("matrix.suite.roots"),
  "a backend suite must test only its own test roots",
)


# Every runner gets a clean checkout. A restored NuGet cache cannot supply the Docker context.
%w[backend_analysis backend images publish_images].each do |job_name|
  job = build_jobs.fetch(job_name)
  steps = job.fetch("steps")
  fetch = steps.index { |step| step["run"] == "python3 eng/bootstrap-packages.py" }
  consume = steps.index do |step|
    step.fetch("run", "").match?(/dotnet (restore|build)|docker build/) ||
      step.fetch("uses", "").start_with?("docker/build-push-action@")
  end
  assert(fetch && consume && fetch < consume, "#{job_name} must prepare the local feed before restore or Docker build")
  token = steps[fetch].dig("env", "GITHUB_TOKEN")
  assert(token&.include?("github.event.pull_request.head.repo.full_name == github.repository"), "Use public assets for forks")
  assert(job.dig("permissions", "packages") == "read" || job_name == "publish_images", "Scope registry access to each job")
end

# One job saves the package set and the others only restore it, so the quota holds a single copy.
cache_actions = {"backend" => "actions/cache@", "backend_analysis" => "actions/cache/restore@"}
cache_actions.each do |job_name, action|
  steps = build_jobs.fetch(job_name).fetch("steps")
  cache = steps.find { |step| step.fetch("uses", "").start_with?(action) }
  assert(cache && cache.fetch("uses").match?(/@\h{40}\z/), "Pin the NuGet cache action to a full commit SHA")
  assert(cache.dig("with", "path") == "~/.nuget/packages", "Cache package contents, not generated build assets")
  key = cache.dig("with", "key")
  assert(key.include?("runner.os") && key.include?("runner.arch") && key.include?("-backend-"),
         "Use the platform-specific exact key of the shared backend package set")
  %w[eng/identity/SHA256SUMS src/backend/global.json **/Directory.Packages.props **/Directory.Build.props **/*.csproj **/NuGet.Config].each do |input|
    assert(key.include?(input), "Include #{input} in the package-cache fingerprint")
  end
  setup = steps.find { |step| step.fetch("uses", "").start_with?("actions/setup-dotnet@") }
  assert(setup.dig("with", "global-json-file") == "src/backend/global.json" && !setup.fetch("with").key?("cache"),
         "Keep the SDK pin and do not require absent NuGet lockfiles")
end
cache_index = backend_job.fetch("steps").index { |step| step.fetch("uses", "").start_with?("actions/cache@") }
restore_index = backend_job.fetch("steps").index { |step| step["name"] == "Restore backends" }
assert(cache_index < restore_index && backend_job.fetch("steps")[restore_index]["run"] == "dotnet restore sankrav-retail/Sankrav.Retail.slnx",
       "Package caching must precede, not skip, normal restore and vulnerability auditing")

# The SDK finds its version pin and test runner from the working directory, so every dotnet step runs beside them.
cache_actions.each_key do |job_name|
  build_jobs.fetch(job_name).fetch("steps").each do |step|
    next unless step.fetch("run", "").match?(/(?:^|[\s(])dotnet (?:build|msbuild|restore|run|test)\b/)
    assert(step["working-directory"] == "src/backend", "#{job_name}: run #{step["name"]} in src/backend, beside global.json")
  end
end

# Analysis is slow, so it runs once. Nothing may skip it unless the analysis job covers the whole solution.
analysis_job = build_jobs.fetch("backend_analysis")
assert(commands(analysis_job).include?("dotnet build sankrav-retail/Sankrav.Retail.slnx") && !analysis_job.to_s.include?("RunAnalyzers"),
       "One job must build the whole solution with its analyzers enabled")
assert(analysis_job.fetch("if") == backend_job.fetch("if"), "Every tested backend change must also be analyzed")
assert(!build.fetch("env", {}).key?("RunAnalyzers"), "A workflow-wide setting would disable the analysis job")
%w[backend].each do |job_name|
  assert(build_jobs.fetch(job_name).dig("env", "RunAnalyzers") == "false", "#{job_name} must not repeat the analysis")
end

backend_steps = Array(backend_job["steps"]).select { |step| step.is_a?(Hash) }
build_step_index = backend_steps.index { |step| step["name"] == "Build backends" }
generate_step_index = backend_steps.index { |step| step["name"] == "Generate Wolverine handlers" }
assert(
  !generate_step_index.nil? && !build_step_index.nil? && generate_step_index < build_step_index,
  "the backend job must generate Wolverine handlers before it builds the solution",
)
generate_command = backend_steps[generate_step_index].fetch("run").gsub(/\\\n\s*/, " ")
{
  "src/backend/sankrav-retail/Sankrav.Retail.Api" => "src/backend/sankrav-retail/Dockerfile",
}.each do |api_project, dockerfile|
  assert(
    generate_command.match?(%r{dotnet run --project #{Regexp.escape(api_project.delete_prefix("src/backend/"))} .*-- codegen write}),
    "the backend job must generate the Wolverine handlers of #{api_project}",
  )
  image = File.read(File.join(root, dockerfile))
  codegen = image.index("-- codegen write")
  publish = image.index("dotnet publish")
  assert(
    !codegen.nil? && !publish.nil? && codegen < publish,
    "#{dockerfile} must generate its Wolverine handlers before it publishes",
  )
end

merchant_paths = %w[
  .github/scripts/**
  .github/workflows/build.yml
  src/backend/sankrav-retail/**
  src/backend/shared/**
  src/frontend/sankrav-retail/**
  src/frontend/shared/**
  src/backend/tests/sankrav-retail/**
  src/backend/tests/release/**
  src/backend/tests/contracts/**
  src/backend/Directory.Build.props
  src/backend/Directory.Build.targets
  .editorconfig
  scripts/quality/SourceSizeAnalyzer.cs
  eng/**
  src/backend/NuGet.Config
  src/docker/**
  scripts/identity/**
  src/backend/Directory.Packages.props
  src/backend/global.json
]
shared_paths = %w[
  src/backend/tests/shared/**
  src/backend/hsn-finder-ai/**
  src/backend/tests/hsn-finder-ai/**
  src/backend/sankrav-retail/Sankrav.Retail.slnx
  src/frontend/package.json
  src/frontend/bun.lock
  scripts/db/**
  scripts/dev/**
  deploy/k3s/**
  .dockerignore
]
documentation_exclusion = "!**/*.md"
pull_request_paths = build_triggers.dig("pull_request", "paths")
(merchant_paths + shared_paths).each do |path|
  assert(
    pull_request_paths.include?(path),
    "pull-request validation does not watch #{path}",
  )
  # Every watched path must select something, or a run would start and
  # validate nothing.
  watched = path.sub(%r{/?\*\*\z}, "")
  assert(
    detect_script.include?(watched),
    "change detection does not classify watched path #{path}",
  )
end
assert(
  pull_request_paths.last == documentation_exclusion,
  "documentation alone must not start pull-request validation",
)
assert(
  build_triggers.dig("push", "paths") == pull_request_paths,
  "main publishes the Retail stack using the validation change filters",
)
assert(
  backend_commands.include?("dotnet restore sankrav-retail/Sankrav.Retail.slnx") &&
    backend_commands.include?("dotnet build sankrav-retail/Sankrav.Retail.slnx"),
  "validation must restore and build the Retail solution with its dependencies",
)
%w[src/backend/tests/sankrav-retail src/backend/tests/shared].each do |test_root|
  assert(
    detect_script.include?(test_root),
    "backend test enumeration omits #{test_root}",
  )
end

{
  "merchant_web" => ["src/frontend/sankrav-retail", "merchant web"],
}.each do |job_name, (directory, consumer)|
  web_steps = Array(build_jobs.fetch(job_name)["steps"]).select { |step| step.is_a?(Hash) }
  workspace = "src/frontend"
  workspace_install = web_steps.select do |step|
    step.fetch("run", "").include?("bun install --frozen-lockfile") && step["working-directory"] == workspace
  end
  assert(workspace_install.length == 1, "#{consumer} dependencies must be installed once from the web workspace")
  assert(
    web_steps.none? do |step|
      step["working-directory"] != workspace && step.fetch("run", "").include?("bun install")
    end,
    "bun install outside src/frontend bypasses the workspace lockfile",
  )
  owned = web_steps.select { |step| step["working-directory"] == directory }
  owned_runs = owned.map { |step| step.fetch("run", "") }.join("\n")
  assert(owned_runs.scan("bun run build").length == 1, "#{consumer} must be built exactly once")
  assert(owned_runs.scan("bun run test").length == 1, "#{consumer} tests must have exactly one owner")
  assert(
    (web_steps - workspace_install).all? { |step| !step.key?("working-directory") || step["working-directory"] == directory },
    "#{job_name} must build and test only the #{consumer}",
  )
end
assert(
  all_validation_commands.scan("bun run test").length == 1,
  "only the Retail web job may own frontend test runs",
)
contracts_script = ".github/scripts/test-delivery-contracts.sh"
contract_commands = File.read(File.join(root, contracts_script))
contracts = build_jobs.fetch("contracts")
assert(
  !contracts.key?("needs") && !contracts.key?("if") && commands(contracts).include?(contracts_script),
  "delivery contracts must be checked on every build",
)
assert(contract_commands.include?("workflow-contracts.test.sh"), "delivery contracts must check the workflows")
assert(
  contract_commands.include?("detect-changed-projects.test.sh"),
  "validation must test the change-detection mapping it relies on",
)

images_job = build_jobs.fetch("images")
images_commands = commands(images_job)
assert(
  images_job.fetch("if").include?("github.event_name == 'pull_request'"),
  "validation images are built for pull requests only; releases publish their own",
)
assert(
  images_job.dig("strategy", "matrix", "image").to_s.include?("needs.changes.outputs.images"),
  "validation images must come from change detection",
)
assert(
  images_commands.include?("matrix.image.dockerfile") && !images_commands.include?("--push"),
  "pull-request validation must build the selected Dockerfile without publishing it",
)
%w[
  src/backend/sankrav-retail/Dockerfile
  src/frontend/sankrav-retail/Dockerfile
  src/backend/sankrav-retail/Dockerfile.migrate
  src/backend/hsn-finder-ai/Dockerfile
].each do |dockerfile|
  assert(
    detect_script.include?(" #{dockerfile} "),
    "pull-request validation does not build #{dockerfile}",
  )
end
%w[
  sankrav-retail-api-pr sankrav-retail-migrate-pr sankrav-retail-web-pr
  sankrav-retail-hsn-finder-pr
].each do |local_tag|
  assert(detect_script.include?(local_tag), "pull-request validation does not build #{local_tag}")
end
image_scan = Array(images_job["steps"]).find do |step|
  step.fetch("uses", "").start_with?("aquasecurity/trivy-action@")
end
assert(
  !image_scan.nil? && image_scan.dig("with", "image-ref").to_s.include?("matrix.image.tag"),
  "pull-request validation does not scan the image it built",
)
assert(image_scan.dig("with", "exit-code") == "1", "pull-request image scan must fail the run")
assert(
  build_jobs.values.none? { |job| job.dig("permissions", "contents") == "write" || commands(job).include?("git push") },
  "Application delivery jobs must leave main under pull request protection",
)
assert(build_jobs.values.none? { |job| job.key?("environment") } && !build.to_s.include?("AZURE_CLIENT_ID"),
       "Build must never sign in to Azure or deploy")
assert(triggers(build).key?("workflow_dispatch") && triggers(build)["workflow_dispatch"].nil?,
       "A manual Build run takes no inputs: it builds, scans and publishes images")
build_group = build.dig("concurrency", "group").to_s
assert(build_group.include?("build-") && build_group.include?("github.event.pull_request.number"),
       "build concurrency missing")
assert(build.dig("concurrency", "cancel-in-progress") == "${{ github.event_name == 'pull_request' }}",
       "Only an obsolete pull-request run may be cancelled, never a main publication")
assert(!build_jobs.to_s.match?(/licensing_startup|admin_web|Sankrav\.Retail\.Admin|tests\/shared/), "Retail builds must be standalone")

# Tests, fixtures and scripts are named for the behaviour they check, never for a phase or slice code such as P04.
phase_path = /(?<![A-Za-z0-9])[Pp]0\d{1,3}(?![A-Za-z0-9])/
phase_identifier = /(?<![A-Za-z0-9])[Pp]0\d{1,3}(?![A-Za-z0-9])|(?<=[a-z0-9])P0\d{1,3}(?=[A-Z_]|\z)/
declaration = /
  ^\s*(?:\[[^\]]*\]\s*)*(?:public|internal|private|protected)\b[^=;{]*?\b
  (?:(?:class|record|struct|interface|enum)\s+(\w+)|(\w+)\s*(?:<[^>(]*>)?\s*\()
/x
assert(!"Latency_p95 P256".match?(phase_path), "Performance and curve names are not phase codes")
assert("Tests.P04.cs".match?(phase_path), "The naming guard must still refuse zero-padded phase codes")
tracked = Dir.chdir(root) { `git ls-files -z -- tests scripts .github/scripts`.split("\0") }
assert(!tracked.empty?, "Naming check found no tracked test or script files")
coded_paths = tracked.select { |path| path.match?(phase_path) }
assert(coded_paths.empty?, "Name these for what they check, not a phase code: #{coded_paths.join(', ')}")
test_sources = tracked.select do |path|
  path.start_with?("tests/") && path.end_with?(".cs") && File.file?(File.join(root, path))
end
coded_identifiers = []
test_sources.each do |path|
  File.foreach(File.join(root, path), encoding: "UTF-8").with_index(1) do |line, number|
    line = line.scrub
    name = line[declaration, 1] || line[declaration, 2]
    coded_identifiers << "#{path}:#{number} #{name}" if name && name.match?(phase_identifier)
  end
end
assert(coded_identifiers.empty?,
       "Name tests for the behaviour they check, not a phase code: #{coded_identifiers.join(', ')}")

puts "Workflow contracts passed."
RUBY
