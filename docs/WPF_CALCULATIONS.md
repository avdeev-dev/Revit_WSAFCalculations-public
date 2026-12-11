# WFAS Calculations — WPF migration candidate

All six calculation entrypoints use native WPF windows: Basic, Model, Check, Network, Demand, Smart. The calculation formula bodies, command IDs, model-selection boundary and existing normative resources remain independent of UI. Fluent components vendored from Tools with their source pin; no additional UI DLL. No WinForms hosting in the Core; loader's existing safety checks for old WinForms windows remain unchanged.

CI must compile all years and run engineering regression tests plus shared native WPF control tests. Actual model-driven workflows, large data grids, input editing, owner, DPI, theme and rollback require manual Revit acceptance. Not a published release.
