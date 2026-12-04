# Sonar and Refinement Reference

## Sonar Review Heuristics

Prefer this order of evidence:

1. PR-specific Sonar data
2. branch-specific Sonar data
3. new code metrics in the target project
4. project-level fallback, explicitly marked as fallback

Treat these as blockers:

- quality gate `ERROR` or `FAILED`
- `BLOCKER` or `CRITICAL` issues in `BUG` or `VULNERABILITY`
- new `MAJOR` code smell introduced by the reviewed change

Treat these as non-blocking by default:

- historical project debt not attributable to the reviewed scope
- cosmetic divergence without technical impact

## Refinement Checklist Validation

Validate three dimensions:

1. Scope coherence
- changed projects match impacted projects in refinement
- changed files are compatible with planned implementation

2. Execution coherence
- checklist items marked done have technical evidence
- validations claimed in refinement were actually executed

3. Delivery coherence
- acceptance checklist aligns with implemented behavior
- hidden work outside refinement is called out as deviation

## Refactoring Suggestion Policy

Only suggest refactoring when at least one of these is true:

- reduces duplicated logic
- aligns with existing framework patterns already used nearby
- improves correctness or error handling
- removes accidental complexity
- improves testability without broad churn

Avoid suggestions that:

- rewrite style without practical gain
- introduce a new pattern not already accepted in the codebase
- expand scope of the current delivery
