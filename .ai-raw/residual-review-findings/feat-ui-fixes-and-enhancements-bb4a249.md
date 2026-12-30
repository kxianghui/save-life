# Residual Review Findings

- Branch: `feat/ui-fixes-and-enhancements`
- Head: `bb4a249` (fix(review): apply autofix feedback)
- Source: ce-code-review run `20261230-183500-rev1` (autofix mode)
- Plan: `.ai-raw/plans/2026-12-30-001-feat-ui-fixes-and-enhancements-plan.md`
- Artifact: `/tmp/compound-engineering/ce-code-review/20261230-183500-rev1/`

## Residual Review Findings

- P2 `src/SaveLife/UI/Controls/IntervalBox.cs:116` — Negative sign rejected when replacing selected text or at caret 0 (`manual`) — https://github.com/kxianghui/save-life/issues/1
- P2 `src/SaveLife/UI/SettingsWindow.xaml:13` — Fixed 660-DIP settings window overflows work area on scaled small screens (`manual`) — https://github.com/kxianghui/save-life/issues/2

## Applied Autofixes (this run)

- P3 `tests/SaveLife.Tests/ToastStackLayoutTests.cs:33` — Replaced duplicated two-card test with a real middle-toast-removal reflow test (`ComputeCardTops_AfterMiddleToastClosed_RemainingCardsReflowWithoutGap`); committed in `bb4a249`.
