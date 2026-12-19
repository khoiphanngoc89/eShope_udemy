# Code quality rules (apply to all C# written in this repo)

Enforced by `.editorconfig` (severity = error) at `dotnet build eShop.slnx` and by `.githooks/pre-commit`. Run `dotnet build eShop.slnx` before every commit; commit only on exit 0.

## SOLID
- One responsibility per class and method.
- Small, focused interfaces; depend on abstractions, inject dependencies.
- Extend by adding types, not by editing branching logic.
- Avoid wide coupling (CA1506, S1200).

## KISS
- Cyclomatic complexity <= 15, cognitive complexity <= 15, nesting <= 3, method <= 80 lines, <= 7 parameters.
- No nested ternaries; prefer early return and small helper methods.

## DRY
- No duplicated string literals (use a const), method bodies or branches. Reuse existing code before adding new.

## Clean code
- No unused usings, members or locals. No commented-out code. No empty blocks. Meaningful names.
- Do NOT write comments in code you implement: no `//`, `///`, `/* */`. Express intent through names and structure. Leave existing comments unless the code beneath them changes.

## Gate
- Never use `--no-verify`, never downgrade an analyzer severity or add suppressions to get a build or commit through. Fix the code.
