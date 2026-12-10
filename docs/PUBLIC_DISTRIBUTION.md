# Public Distribution 1.0

WFAS_Calculations remains an independent product with its own version, Loader, Bootstrap and release cadence. The fixed public update endpoint is the official WFAS_Calculations repository. Stable is the default employee channel; Alpha is an explicit administrator opt-in. No Stable promotion, tags or Releases are authorized by this candidate work.

## Update 2.1 candidate

WFAS_Calculations now uses the shared WFAS Update 2.1 / Hot Update Simple contract with its own product-pinned Bootstrap and Loader adapter. The product contract revision is 2. The Bootstrap selects an exact verified version from its own local store and delegates startup to the selected Loader.

- A compatible Core-only package may be hot-activated only when exact Loader, Bootstrap, dependencies, product/Revit contract, baseline bytes and candidate metadata pass the in-process gate and the Revit safe-idle conditions are met.
- If safe activation is unavailable, the exact package is deferred to the next Revit startup. The currently loaded Core is not overwritten.
- Bootstrap, Loader, dependency or contract changes require a closed-Revit migration.
- Previous accepted version, storage protection, process pins, acknowledgement, rollback and interrupted-start recovery remain product-owned.
- The legacy WFAS-SIMPLE receipt queue is not registered when the versioned Bootstrap route is active. It remains only for compatibility with the legacy direct-Loader entry point.

## CMD migration

tools/update2/build.ps1 creates separate Revit 2024–2027 candidate artifacts. Each MIGRATION_STABLE_DEFAULT folder contains:
- the Bootstrap .addin manifest;
- WFAS.Calculations.Bootstrap.dll;
- the exact seed ZIP and release descriptor;
- CMD-INSTALL-RU.txt for a clean first installation;
- CMD-MIGRATION-RU.txt for the one-time migration from the legacy direct Loader;
- README, BUILD_INFO, target year and SHA256 inventory.

The employee guides are plain text. The client package contains no executable install script, BAT/CMD file, PowerShell, EXE, Git, GitHub CLI or SDK. Revit must be closed for first install or Loader/Bootstrap migration. The old manifest is preserved as a .bak file outside Revit's .addin scan pattern; old Loader/Core files are not deleted or overwritten during migration.

## Acceptance

The current candidate is built and validated by the Update 2.1 workflow for Revit 2024–2027. CI validates actual product PE metadata, package layout, SHA256, sequential hot compatibility, rollback policy, storage state and WPF smoke. This does not prove a live Revit session, actual hot activation, practical rollback, or corporate workstation installation. Revit 2024 requires separate practical acceptance of the isolated net48 metadata bridge; 2025–2027 require their own live host checks.

EmployeeRollout=false remains mandatory until live Revit and clean-workstation acceptance. Preserve normative data and catalog data unchanged; review source provenance and redistribution terms separately. Public build artifacts are candidates, not releases.
