# .NET Project Intelligence Platform

Analyzes any .NET solution with Roslyn and generates a single, comprehensive
`SOFTWARE_ANALYSIS_REPORT.md` covering architecture, classes, APIs, entities,
dependencies, business logic, workflows, security, database usage and more.

## Solution layout

```
ProjectIntelligence.sln
src/
  ProjectIntelligence.Core/        Plain data models shared by every stage (no Roslyn dependency)
  ProjectIntelligence.Analyzer/    Roslyn/MSBuildWorkspace pipeline: discovery + analysis only
  ProjectIntelligence.Reporting/   Turns the analysis result into Markdown (no Roslyn dependency)
  ProjectIntelligence.Cli/         CLI entry point wiring Analyzer -> Reporting
  ProjectIntelligence.Api/         Web upload page + POST /analyze endpoint wiring Analyzer -> Reporting
```

This mirrors the spec's requirement to keep discovery, analysis and documentation
generation as independent modules: `Reporting` only depends on `Core`, not on
`Analyzer`, so the data model is the sole contract between analysis and documentation.

## Prerequisites

- .NET 8 SDK
- A machine with internet access to `nuget.org` (this environment could not restore
  packages, so the code has **not** been compiled/tested here - see "Known caveats" below)

## Build

```bash
dotnet restore
dotnet build -c Release
```

## Run

```bash
# Point at a folder containing a .sln/.slnx (searched recursively), a .sln/.slnx file directly, or a .zip
dotnet run --project src/ProjectIntelligence.Cli -- <path-to-solution-or-folder-or-zip> --output ./analysis
```

This produces `./analysis/SOFTWARE_ANALYSIS_REPORT.md`.

To use it as a compiled tool from another application (e.g. a Node.js backend):

```bash
dotnet publish src/ProjectIntelligence.Cli -c Release -o ./publish
./publish/project-intelligence <input> --output <output-dir>
# exit code 0 on success, 1 on failure; progress is written to stdout, errors to stderr
```

## Run the web upload UI / API (easiest option if the CLI is fiddly on your machine)

If you'd rather drag-and-drop a zip in a browser instead of using the terminal:

```bash
dotnet run --project src/ProjectIntelligence.Api
```

Then open the URL it prints (typically `http://localhost:5000` or `https://localhost:7xxx`)
in a browser. Upload a `.zip` of your solution (it must contain a `.sln` or `.slnx` somewhere inside)
and it will download `SOFTWARE_ANALYSIS_REPORT.md` when analysis finishes.

The same functionality is available as a raw HTTP endpoint for scripting/automation:

```bash
curl -X POST http://localhost:5000/analyze -F "file=@MySolution.zip" -o SOFTWARE_ANALYSIS_REPORT.md
```

There's also a folder-upload option (`/analyze-folder`, and a second form on the web page) for
when you'd rather point at a raw folder than zip it first - the browser uploads every file with
its relative path preserved, and the server reconstructs the folder structure before analyzing.

Large solutions can take a while to analyze - the request stays open until analysis
completes (there's no separate polling/job-status endpoint in this phase).

## No .sln/.slnx? No problem

If nothing that looks like a solution file is found anywhere under the input (zip, folder, or
loose upload), the loader falls back to searching for `.csproj` files directly (skipping `bin/`
and `obj/`) and analyzes each one it finds, exactly as if they'd been listed in a solution. This
covers partial repo exports, monorepo subfolders, or just a folder of project files with no
`.sln`/`.slnx` at all. If literally no `.sln`, `.slnx`, or `.csproj` exists anywhere in the input,
you'll get a clear error saying so instead of a stack trace.

## Pipeline

`ProjectIntelligence.Analyzer.Pipeline.AnalysisPipeline.RunAsync` implements the
spec's pipeline end-to-end:

```
Locate Solution -> Load MSBuild Workspace -> Load Solution -> Compilation ->
Syntax Analysis -> Semantic Analysis -> Symbol Resolution -> Dependency Analysis ->
Business Logic Analysis -> (Reporting) -> SOFTWARE_ANALYSIS_REPORT.md
```

Each stage after project loading is a standalone static class under
`Analyzer/Analyzers/`, taking the accumulated `SolutionModel` (or a `ProjectModel`)
and adding to it. That makes each stage independently unit-testable against a
hand-built `SolutionModel` fixture, without needing a real solution on disk.

## What's implemented vs. heuristic

- **Structural/semantic** (solid, symbol-resolved via Roslyn): solution/project
  structure, classes, interfaces, records, enums, members, constructors, base
  types, implemented interfaces, attributes.
- **Heuristic** (best-effort, explained in the report itself so a reviewer can
  sanity-check): class categorization, architecture style detection, design
  pattern detection, business-logic step lists, workflow discovery, call-graph
  linking (name-based, not fully symbol-resolved across the whole call graph).

These heuristics are intentionally isolated in their own analyzer classes
(`ClassCategorizer`, `ArchitectureAnalyzer`, `DesignPatternAnalyzer`,
`BusinessLogicAnalyzer`, `WorkflowAnalyzer`, `CallGraphBuilder`) so they can be
improved or replaced independently as the platform matures.

## Known caveats / good next steps

- **Not compiled in this environment.** This sandbox has no access to
  `nuget.org`, so `dotnet restore`/`build` could not be run here to verify the
  code compiles cleanly. Please run `dotnet build` locally as your first step
  and treat any compiler errors as something to fix before relying on this.
- Minimal API endpoints (`app.MapGet(...)`, etc.) are not yet extracted -
  only attribute-routed MVC/Web API controllers are (section 9 notes this).
- The call graph (section 12) links calls by simple member name across the
  whole solution, not by fully resolved `IMethodSymbol`; this is fast on large
  solutions but can over-link when multiple unrelated types share a method name.
  A follow-up could resolve `SemanticModel.GetSymbolInfo` per invocation for a
  fully precise graph at the cost of analysis time.
- Design pattern, architecture, and workflow detection are naming/shape
  heuristics, not proofs - the report says so explicitly.
- ZIP upload support extracts to a temp directory and searches for a `.sln` or `.slnx`;
  Git repository cloning (marked "future support" in the spec) is not implemented.
- **Known from real-world testing (not yet fixed):**
  - Partial class declarations (e.g. a class split across multiple files, or a
    source-generator-emitted partial like `[GeneratedRegex]`) are counted as separate
    classes instead of merged - inflates class counts and duplicates entries.
  - Source-generated code (e.g. regex-generator output under `obj/`) can get pulled into
    analysis and produce noisy/false-positive design-pattern and code-quality findings.
  - `ClassCategorizer` only recognizes common suffixes (`*Service`, `*Repository`, etc.);
    codebases with different naming conventions will under-populate the Service/Repository
    counts and, as a knock-on effect, the Business Logic and Workflow sections (which only
    look at classes categorized as Service/Controller).
  - File paths in the report are absolute (including temp-extraction paths when run via
    the API), not relative to the solution root.
