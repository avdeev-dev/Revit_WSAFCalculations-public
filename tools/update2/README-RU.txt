WFAS_Calculations 0.6.8 — Update 2.1 migration candidate
Revit 2024–2027

This artifact contains the one-time Bootstrap migration payload for WFAS_Calculations. It does not change product versioning, Alpha/Stable pointers, tags or Releases.

Contents of MIGRATION_STABLE_DEFAULT:
- WFAS_Calculations.addin — points to WFAS.Calculations.Bootstrap.dll
- WFAS_Calculations/WFAS.Calculations.Bootstrap.dll
- WFAS_Calculations/seed.zip — exact Loader/Core pair for this Revit year
- WFAS_Calculations/seed-release.txt — descriptor for the exact package
- CMD-INSTALL-RU.txt — clean first installation instructions
- CMD-MIGRATION-RU.txt — one-time migration from the existing direct Loader installation
- BUILD_INFO.txt — candidate provenance and target year

For a clean profile, use CMD-INSTALL-RU.txt. For an existing legacy direct-Loader installation, use CMD-MIGRATION-RU.txt. Do not use the clean-install guide over an existing installation. Do not use the migration guide if Bootstrap or an Update 2.1 store already exists.

Close Revit before either procedure. The Bootstrap/Loader migration requires a full restart once. After migration, compatible Core-only updates may be hot-activated only when the installed Loader, Bootstrap, contract, dependencies and exact bytes pass the in-process compatibility gate at a safe Revit idle point. If safe activation is not possible, the package is deferred to the next Revit start. Loader/Bootstrap or incompatible changes require a full update with Revit closed.

The update window supports Stable by default, explicit Alpha opt-in for administrators, GitHub Releases or a configured local folder source, status, storage diagnostics and rollback. No automatic channel promotion occurs.

EmployeeRollout=false. This is a candidate, not an employee Stable release. CI validates build, package identity, SHA256, metadata and synthetic host-independent state transitions; it does not prove a live Revit session, actual hot activation or real rollback. Revit 2024 requires separate practical acceptance of its isolated net48 metadata bridge; Revit 2025–2027 also require live host acceptance.

No EXE, BAT/CMD script, PowerShell, Git, GitHub CLI or .NET SDK is included in the employee payload. CMD files are plain-text instructions only.
