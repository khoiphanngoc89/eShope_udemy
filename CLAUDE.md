## graphify

This project has a knowledge graph at graphify-out/ with god nodes, community structure, and cross-file relationships.

Rules:
- For codebase questions, first run `graphify query "<question>"` when graphify-out/graph.json exists. Use `graphify path "<A>" "<B>"` for relationships and `graphify explain "<concept>"` for focused concepts. These return a scoped subgraph, usually much smaller than GRAPH_REPORT.md or raw grep output.
- If graphify-out/wiki/index.md exists, use it for broad navigation instead of raw source browsing.
- Read graphify-out/GRAPH_REPORT.md only for broad architecture review or when query/path/explain do not surface enough context.
- After modifying code, run `graphify update .` to keep the graph current (AST-only, no API cost).

## Code quality rules

Enforced at build (`.editorconfig` severities = error) and by `.githooks/pre-commit` (run `scripts/install-hooks.sh` once per clone). A commit is blocked if `dotnet build eShop.slnx` fails.

- SOLID: one responsibility per class, small interfaces, depend on abstractions, no wide coupling.
- KISS: low cyclomatic/cognitive complexity, short methods, shallow nesting, no nested ternaries.
- DRY: no duplicated literals, method bodies or branches; extract and reuse.
- Clean code: no unused usings/members/locals, no commented-out code, no empty blocks, meaningful names.
- Do NOT add comments to code you write (no `//`, `///`, `/* */`). Express intent through names and structure. Existing comments stay unless the code under them changes.
- Never bypass the hook (`--no-verify`) or downgrade a rule to pass; fix the code.
