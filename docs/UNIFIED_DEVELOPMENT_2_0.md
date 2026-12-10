# Unified development 2.0 — Calculations source baseline

Integration candidate only. Source baseline: 14fe90597cd43397b9e599b823b194209090e025 (0.6.8). Current candidate version: 0.6.8; branch dev/unified-development-2.0, HEAD edc0a8ad8e8f8bf869fda04103fdbc1a67e53cce. Current Core source pin: 0d89fa9b6e1b19473e7bea6800287feb15ca1864. Bootstrap 2.1.0, Loader 0.6.8 and engineering calculations remain product-owned. Owner decision 2026-12-07/08 supersedes all previous Alpha/Stable references: one main branch, no update channels, one release stream. ToolsRegistry statuses are Stable, Experimental, Service and Retired; Stable is only a tool status.

## Update3 first-install pilot

The separate product adapter now uses common Update3 source pin 0d89fa9b6e1b19473e7bea6800287feb15ca1864, contract revision 2 and the independent Calculations Loader. The primary manifest and engineering code remain unchanged. A separate candidate workflow produces first-install pilot artifacts; legacy candidate builds are retained. Joint live acceptance is pending. Existing installations are not overwritten.


## Decision update — 2026-12-10

Alpha/Stable branches and channels are cancelled. Use one main and one release stream. Earlier statements in this file about Alpha/Stable packaging are historical and superseded.

## Update 3 first-install gap

The Update3 Bootstrap adapter, packer and package verifier are present, but the tools/update3 directory does not yet contain CMD-INSTALL-RU.txt or build-first-install.ps1, and no separate Update3 first-install workflow exists for Calculations. The current 4/4 CI run validates the Update2 candidate build only. This is a blocking implementation gap before Update3 employee rollout.

## ToolsRegistry integration — 2026-12-10

WFAS_Calculations now vendors the shared WFAS.ToolsRegistry ToolRegistry.cs source from public Core commit a005a36d02d9182dd7ec948b287088785da3b0ed. The product catalog classifies Basic, Model, Check, Network, Demand and Smart as Stable; Update as Service; the legacy Developer/VersionCommand UI as Retired. The old Alpha-only Developer button and VersionCommand implementation were removed. The product Loader uses the Work mode visibility contract. This is a candidate implementation; the four-year build CI is running, and live Revit acceptance remains pending.
