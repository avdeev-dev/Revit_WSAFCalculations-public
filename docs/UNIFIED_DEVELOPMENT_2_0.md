# Unified development 2.0 — Calculations source baseline

Integration candidate only. Source baseline: 14fe90597cd43397b9e599b823b194209090e025 (0.6.8). Current candidate version: 0.6.8; branch dev/unified-development-2.0, HEAD edc0a8ad8e8f8bf869fda04103fdbc1a67e53cce. Current public Core source pin: d3bb31870f36d90076599ba5640df67ca7033c76. Update3 Bootstrap 3.0.0 candidate, Loader 0.6.8 and engineering calculations remain product-owned. Owner decision 2026-12-07/08 supersedes all previous Alpha/Stable references: one main branch, no update channels, one release stream. ToolsRegistry statuses are Stable, Experimental, Service and Retired; Stable is only a tool status.

## Update3 first-install pilot

The separate product adapter now uses common Update3 source pin 0d89fa9b6e1b19473e7bea6800287feb15ca1864, contract revision 1 and the independent Calculations Loader. The primary manifest and engineering code remain unchanged. A separate candidate workflow produces first-install pilot artifacts; legacy candidate builds are retained. Joint live acceptance is pending. Existing installations are not overwritten.


## Decision update — 2026-12-10

Alpha/Stable branches and channels are cancelled. Use one main and one release stream. Earlier statements in this file about Alpha/Stable packaging are historical and superseded.

## Update 3 first-install gap

The Update3 Bootstrap adapter, packer, C# verifier, manual CMD guide, outer package verifier and separate four-year first-install workflow are now present. The first complete CMD package run exposed a bootstrap filename mismatch; this was corrected in the guide. The latest candidate CI is re-running. Live Revit acceptance and migration from the active Update2.1 startup path remain open blockers.

## ToolsRegistry integration — 2026-12-10

WFAS_Calculations now vendors the shared WFAS.ToolsRegistry ToolRegistry.cs source from public Core commit d3bb31870f36d90076599ba5640df67ca7033c76. The product catalog classifies Basic, Model, Check, Network, Demand and Smart as Stable; Update as Service; the legacy Developer/VersionCommand UI as Retired. The old Alpha-only Developer button and VersionCommand implementation were removed. The product Loader uses the Work mode visibility contract. The shared ToolsRegistry source is pinned to public Core and the four-year unified candidate build passed. The new Update3 CMD first-install workflow is under validation; live Revit acceptance remains pending.


## Simple hot update — 2026-12-10

Calculations PortRuntime now uses the Update3 package hash, built-in assembly identity and runtime command-set validation. The new path does not invoke MetadataWorker, Metadata48 or PEReader. The legacy Update2.1 route remains until the Update3 clean-install candidate is accepted.
