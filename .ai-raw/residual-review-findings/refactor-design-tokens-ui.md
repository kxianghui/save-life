# Residual Review Findings — refactor/design-tokens-ui

Source: `ce-code-review` (autofix mode), run `20261224-172452-5682abe5`
Review plan: `.ai-raw/plans/2026-12-24-003-refactor-design-tokens-settings-popup-plan.md`
Branch: `refactor/design-tokens-ui`
Reviewed against main merge-base `27ea6be`. No git remote is configured, so this file is the durable record (no PR could be opened).

## Applied during review (safe_auto)
- `src/SaveLife/UI/Theme/Tokens.cs` — renamed from `Theme.cs` so the filename matches the `Tokens` type.
- `tests/SaveLife.Tests/ThemeGeometryTests.cs` — test class marked `sealed` to match the repo's other test classes.

Verification after fixes: `dotnet build` 0 warnings / 0 errors; `dotnet test` 48 passed / 0 failed.

## Residual actionable work (downstream-resolver)

| # | Sev | Route | File:Line | Finding |
|---|-----|-------|-----------|---------|
| 1 | P2 | manual | `tests/SaveLife.Tests/ThemeGeometryTests.cs:44` | `CreateRoundedRegion` test is tautological w.r.t. `scale` — asserts only scale-invariant bounds, so it passes even if the DPI radius scaling were ignored. Fix: render region to a Bitmap and assert the transparent corner grows 1.0→1.5, or use `region.IsVisible` on a near-corner point. |
| 2 | P2 | manual *needs-verification* | `src/SaveLife/UI/SettingsForm.cs:142` | ListView owner-draw selection color + subitem text-rect are behavior-bearing but untestable as written (`DrawListView*EventArgs` have internal ctors). Fix: extract static `RowBackColor(ListViewItemStates)` and `SubItemTextRect(Rectangle)` helpers and unit-test them; keep handlers as thin GDI wrappers. |
| 3 | P3 | manual | `src/SaveLife/UI/Theme/RoundedGeometry.cs:16` | Zero/negative-size and non-zero-origin rectangles untested (production uses a 0.5f origin). Fix: add `RectangleF(10,20,100,40)` asserting bounds X==10/Y==20, plus zero/negative-size cases. |
| 4 | P3 | manual | `tests/SaveLife.Tests/ThemeGeometryTests.cs:32` | `NonPositiveRadiusFallsBackToRectangle` tests only `0`, not a negative radius. Fix: `[Theory]` with `InlineData(0f)` and `InlineData(-8f)`. |
| 5 | P3 | manual | `src/SaveLife/UI/Theme/ThemeButton.cs:111` | `ThemeButton.OnPaint` visual-state selection (Enabled/Kind × hover/pressed + focus ring) untested. Fix: extract a pure `ResolveColors(kind, enabled, hover, pressed)` tuple and unit-test the matrix. |
| 6 | P3 | manual *needs-verification* | `src/SaveLife/UI/PopupForm.cs:119` | Rounded-region refresh, `DpiScale`, and card border draw are duplicated across PopupForm/CardPanel/ThemeButton. Fix: add `RoundedGeometry.UpdateRoundedRegion(Control,int)` and `DrawRoundedBorder(Graphics,Size,int,Color)` and replace the three copies; verify corners/border at 100%/150% DPI. |
| 7 | P3 | gated_auto *needs-verification* | `src/SaveLife/UI/SettingsForm.cs:331` | `StyleInput` is duplicated in SettingsForm + ItemEditorForm, plus an inline copy in `ConfigureTimePicker`. Fix: extract one shared `StyleInput` helper and have `ConfigureTimePicker` call it. |

## Pre-existing issues (present before this change, not caused by it)
| Sev | File:Line | Finding |
|-----|-----------|---------|
| P2 | `src/SaveLife/UI/PopupForm.cs:149` | Popup stack overflow: 8+ simultaneous reminders clamp to identical Y and overlap, silently hiding reminders. |
| P2 | `src/SaveLife/UI/PopupForm.cs:149` | Popup stack index is fixed at creation from `_openPopups.Count`; closing a middle card makes the next card land on a still-open card. |
| P3 | `src/SaveLife/UI/PopupForm.cs:147` | Popup always anchored to `Screen.PrimaryScreen`; multi-monitor / PerMonitorV2 reminders appear on the wrong monitor. |
| P3 | `src/SaveLife/UI/PopupForm.cs:99` | `_autoCloseSeconds * 1000` can overflow int if config JSON holds an out-of-range value (`ConfigStore.LoadConfig` does not validate). |

## Coverage
- Reviewers dispatched: correctness, testing, maintainability, project-standards, agent-native (N/A), learnings, reliability (no defects), performance (no defects), adversarial. 0 failed.
- Findings suppressed below confidence anchor 75: 6 (P3/advisory/low-confidence: Region-not-disposed-in-Dispose, DPI-region-recompute-only-on-resize, NumericUpDown height 26-vs-32 token, ThemeButton instant-vs-16ms-lerp (planned deviation per plan A2), redundant implicit usings, list magic insets 10/14).
- No P0/P1 defects found. Change is a clean presentation-layer restyle; business logic and PopupForm invariants (TopMost, no-activate, timer, stacking, sound) are unchanged.
