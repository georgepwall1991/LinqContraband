# Contributing to LinqContraband

Thank you for your interest in contributing to LinqContraband! This document provides guidelines for contributing to the project.

## Development Setup

### Prerequisites

- .NET 11 SDK (matching `global.json`), plus .NET 8/9/10/11 runtimes for the full multi-target test suite
- An IDE with Roslyn support (Visual Studio 2022, JetBrains Rider, or VS Code with C# extension)

### Optional analyzer review

Run the optional [automated analyzer review](tools/BloodRowLimit/README.md#run-the-automated-review) with `python3 tools/BloodRowLimit/validate.py`.

### Getting Started

1. Fork and clone the repository:
   ```bash
   git clone https://github.com/YOUR_USERNAME/LinqContraband.git
   cd LinqContraband
   ```

2. Restore dependencies and build:
   ```bash
   dotnet restore --locked-mode
   dotnet build
   ```

3. Run tests to verify your setup:
   ```bash
   dotnet test
   ```

## Project Structure

```
src/LinqContraband/
    Analyzers/
        QueryShapeAndTranslation/
            LC001_LocalMethod/
                LocalMethodAnalyzer.cs
                LocalMethodFixer.cs
        MaterializationAndProjection/
            LC002_.../
    Catalog/
        RuleCatalog.cs
        RuleCatalogEntry.cs
    Extensions/
        AnalysisExtensions.cs
        InvocationAnalysisExtensions.cs
        OperationReferenceExtensions.cs
        OperationTraversalExtensions.cs
        SymbolAnalysisExtensions.cs

tools/
    RuleCatalogDocGenerator/
        Program.cs
    NPlusOneBenchmark/
        Corpus/Cases/
        results.md

tests/LinqContraband.Tests/
    Analyzers/
        LC001_LocalMethod/
            LocalMethodSmugglerTests.cs
            LocalMethodFixerTests.cs
    Architecture/
        RuleCatalogIntegrityTests.cs
```

## Adding a New Analyzer

We follow a strict **Test-Driven Development (TDD)** workflow for all analyzers. See [docs/adding_new_analyzer.md](docs/adding_new_analyzer.md) for the complete step-by-step guide.

## Repository Contract

Every rule is now governed by the central catalog in `src/LinqContraband/Catalog/RuleCatalog.cs`. A valid rule contribution keeps all mirrored surfaces in sync:

- analyzer source folder under the domain path recorded in `RuleCatalog` (for example `src/LinqContraband/Analyzers/QueryShapeAndTranslation/LCxxx_Name/`)
- tests under `tests/LinqContraband.Tests/Analyzers/LCxxx_Name/`
- sample under `samples/LinqContraband.Sample/Samples/LCxxx_Name/`
- docs page at `docs/LCxxx_Name.md`

If a rule intentionally has no fixer, record the rationale in the catalog. `tests/LinqContraband.Tests/Architecture/RuleCatalogIntegrityTests.cs` enforces this contract in CI.

`docs/rule-catalog.md`, the rule table in `README.md`, `docs/_data/rules.json` (the severity, code-fix and config box on each rule page), and the rule list at the end of `docs/llms.txt` are generated from `RuleCatalog` and each rule page's `description`. Regenerate them locally with:
```bash
dotnet run --project tools/RuleCatalogDocGenerator/RuleCatalogDocGenerator.csproj -- --write
```
The same command regenerates the severity presets (`src/LinqContraband/build/presets/*.globalconfig` and `src/LinqContraband/build/LinqContraband.targets`) from `RuleCatalogPresets`, so a new rule joins `strict` (and `essentials`, if it is an Info rule) automatically.
CI runs the same tool with `--check` and fails if any of them is stale.
Docs pages never type the number of rules: use `{{ site.data.rules | size }}`, or leave the number out of front matter and copy-paste snippets. `DiscoverabilityMetadataTests` fails on a hard-coded count.

Each rule's `helpLinkUri` (the link an IDE opens from a diagnostic) must be `RuleCatalog.DocumentationSiteUri` plus the docs page name, for example `RuleCatalog.DocumentationSiteUri + "LC001_LocalMethod.html"`. The README is also the NuGet package readme, so keep rule write-ups in `docs/LCxxx_Name.md` rather than in the README.

### N+1 benchmark

`tools/NPlusOneBenchmark` measures how much real N+1 code LC007, LC010 and LC045 report. Each corpus case runs against SQLite at two data sizes, and counts as an N+1 only if the larger database cost it more round trips; the analyzers then run over the same sources. Any change that alters what those rules report on the corpus makes CI fail until the results are regenerated:
```bash
dotnet run --project tools/NPlusOneBenchmark/NPlusOneBenchmark.csproj -- --write
```
Commit `tools/NPlusOneBenchmark/results.md` with the change. Its diff lists every case gained or lost. The same command updates the summary tables published on `docs/ef-core-n-plus-one-query-detector.md`; commit that file too. See [tools/NPlusOneBenchmark/README.md](tools/NPlusOneBenchmark/README.md) for how the ground truth works and how to add a case.

### Quick Summary

1. **Write failing tests first** - Create test cases that should trigger your diagnostic
2. **Implement the analyzer** - Write logic to detect the anti-pattern
3. **Verify tests pass** - Ensure your implementation works
4. **Add a code fixer** (optional) - Implement automatic fix if applicable
5. **Update the catalog contract** - Add the new rule to `src/LinqContraband/Catalog/RuleCatalog.cs`, including domain, docs path, sample path, and code-fix metadata
6. **Document the rule** - Add the rule doc and keep the taxonomy docs current

### Naming Conventions

- **Diagnostic ID**: `LC0XX` (sequential, e.g., LC017, LC018)
- **Source directory**: `src/LinqContraband/Analyzers/<DomainFolder>/LCxxx_DescriptiveName/`
- **Analyzer class**: `{Name}Analyzer.cs`
- **Fixer class**: `{Name}Fixer.cs`
- **Test classes**: `{Name}Tests.cs`, `{Name}FixerTests.cs`

## Branch Naming

Use descriptive branch names with prefixes:

- `feat/lc017-whole-entity-projection` - New analyzer or feature
- `fix/lc009-false-positive` - Bug fix for existing analyzer
- `docs/update-readme` - Documentation changes
- `chore/update-dependencies` - Maintenance tasks

## Commit Messages

Follow [Conventional Commits](https://www.conventionalcommits.org/) format:

```
feat(LC017): add whole entity projection analyzer
fix(LC009): handle edge case with async methods
docs: update README with new analyzer
chore: bump Roslyn to 4.3.1
test: add edge case tests for LC015
```

## Pull Request Checklist

Before submitting a PR, ensure:

- [ ] All tests pass (`dotnet test`)
- [ ] Build succeeds with no warnings (`dotnet build`)
- [ ] New analyzers have both "crime" and "innocent" test cases
- [ ] **If a change makes a new code shape report, that shape was added to the analyzer's fixer-coverage corpus in the same change.** For LC045 that is `MissingIncludeFixerCoverageContractTests`. Nothing enforces this mechanically, and it has been missed twice — a shape that reports but is never asked whether it has a compiling fix is how 5.7.28 shipped a code fix that produced uncompilable code.
- [ ] Code follows existing patterns in the codebase
- [ ] Rule docs page and generated rule catalog/README table are updated if adding a new analyzer
- [ ] RuleCatalog entry was added or updated
- [ ] Architecture integrity tests pass
- [ ] Commit messages follow conventional format

## Review and Security Expectations

All changes use pull requests with passing build/test and CodeQL checks before merge. Security-sensitive changes
also need a review of token permissions, trust boundaries, dependency integrity and any external process or HTML output.
Use the [secure-development guide](docs/secure-development.md) for the relevant design principles and mitigations.
An AI review is useful additional analysis, but it is not an independent human approval for OpenSSF's review-history metric.

A human reviewer must be distinct from the PR author. Once an eligible reviewer accepts the collaboration invitation,
require at least one approval, dismiss approvals after new changes, and require approval of the latest push. Do not
turn that gate on while only one eligible maintainer exists: it would prevent the author from merging their own PRs.
Historical unreviewed changes are not repaired by retroactive approval or rewritten commit metadata.

Report vulnerabilities through the [private reporting form](https://github.com/georgepwall1991/LinqContraband/security/advisories/new),
following [SECURITY.md](SECURITY.md). Document confirmed security fixes and assigned vulnerability identifiers in release notes.

Before a major production release, run CodeQL/static analysis and the full automated suite, including the FsCheck
scanner-input properties. The existing publish workflow executes that suite before packing and publishing. Address
confirmed exploitable findings before release. Update dependency lock files and test-metadata SHA-512 hashes with
intentional package updates; do not bypass their integrity checks.

## Releasing

Releases are driven by the version in `src/LinqContraband/LinqContraband.csproj`:

1. Open a `chore: release X.Y.Z` PR that bumps `<Version>` and `<PackageReleaseNotes>` and renames the `## [Unreleased]` section of `CHANGELOG.md` to `## [X.Y.Z] - YYYY-MM-DD`. CI fails if the csproj version has no CHANGELOG section (`python3 scripts/release_info.py check`).
2. Merge it. When **Build and Test** passes on `master`, `.github/workflows/release.yml` creates the annotated `vX.Y.Z` tag and a GitHub Release whose notes are that CHANGELOG section, then invokes `.github/workflows/publish.yml` as a reusable workflow.
3. `publish.yml` refuses to publish if the tag is not `v<csproj Version>`, runs the full build and tests, and pushes the package to NuGet with [Trusted Publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing) (no stored API key). After the push it downloads both packages back from nuget.org and attests their build provenance. If another commit landed on `master` before the release ran, the run warns that it skipped the attestation. Add it with `gh workflow run publish.yml --ref vX.Y.Z -f tag=vX.Y.Z`.

Do not create tags or releases by hand. Green `master` builds whose version is already released are a no-op. To retry a failed publish, run **Publish to NuGet** manually with the tag. Every release pushes to NuGet as soon as it is published; there is no cooldown between releases, and `--skip-duplicate` makes a re-run for an already-pushed version a no-op.

## Code Style

- We use `.editorconfig` for consistent formatting
- Enable `TreatWarningsAsErrors` - fix all warnings
- Prefer `RegisterOperationAction` over `RegisterSyntaxNodeAction` for semantic analysis
- Use the shared analysis helpers in `src/LinqContraband/Extensions/` when applicable
- Enable concurrent execution and skip generated code analysis:
  ```csharp
  context.EnableConcurrentExecution();
  context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
  ```

## Testing Guidelines

- Each analyzer should have tests covering:
  - **Crime cases**: Code patterns that SHOULD trigger the diagnostic
  - **Innocent cases**: Similar code that should NOT trigger
  - **Edge cases**: Boundary conditions and special scenarios
- Use the `MockNamespace` pattern to simulate EF Core entities and DbContext
- Verify diagnostic spans point to the correct location

## Questions or Issues?

- Open a [GitHub Issue](https://github.com/georgepwall1991/LinqContraband/issues) for bugs or feature requests
- Discussions are welcome for design questions before implementation

## License

By contributing, you agree that your contributions will be licensed under the MIT License.
