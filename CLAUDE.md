# Project progress log

Where we are and where to pick up next time.

## Goal

Faithful cross-platform rewrite of **Circon Visual Integrator** (Windows-only LonWorks building-automation integration tool, decades old). Target: Windows 10+, macOS, Linux. Original install at `C:\Program Files (x86)\Circon\` on the Win 7 workstation stays **untouched** — reverse-engineering only.

Public repo: **https://github.com/Trucker2827/virtual-integrator**

## Stack decisions

| Layer | Choice | Rationale |
|---|---|---|
| Runtime | .NET 8 | Cross-platform, same C# idioms |
| UI | Avalonia 11.2 | Cross-platform WinForms-replacement |
| Database | PostgreSQL + EF Core 8 | Replaces SQL Server + LINQ-to-SQL |
| OPC bridge | ASP.NET Core SOAP (planned) | Replaces OPC XML-DA 1.0 WCF |
| LonWorks | OpenLDV (Windows) + CEA-852 IP (planned) | Legacy LNS COM is Windows-only; CEA-852 is cross-platform |
| Password hashing | Argon2id (planned) | Original was unsalted MD5 |
| Field encryption | AES-GCM / libsodium (planned) | Original was Blowfish |

## Current repo layout

```
src/
  VirtualIntegrator.Core/          Domain + Sites/ (Project, Subsystem, GraphicPage, DeviceInstance, CarvedImage) + Lon/ (LonAddress, ILonChannel) + Lon/Protocol/ (ServiceType, LonDestination, MessageCode, LonMessage)
  VirtualIntegrator.Data/          EF Core + Postgres entities + DbContext + DesignTimeDbContextFactory
  VirtualIntegrator.Lon.OpenLdv/   Windows-only ILonChannel impl via P/Invoke to OpenLDV.dll (NIU wire-layout stubbed)
  VirtualIntegrator.Ui/            Avalonia 11.2 shell (File / Network / Help menus; no tree view yet)
  VirtualIntegrator.Cli/           System.CommandLine: `vi lon scan|read|write`, `vi site open`
tests/
  VirtualIntegrator.Core.Tests/    xunit: LonAddress, LonMessage builders, OleGraphicReader
docs/legacy-research/
  lontalk-protocol.md              Plan for reimplementing CEA-709 / CEA-852
  lontalk-phase0-findings.md       Free specs, reference impls, patent status, hardware
  asset-inventory.md               ~1,315 raster assets catalogued from legacy install
compose.yml                        Postgres 16-alpine for local dev
.github/workflows/ci.yml           Matrix: ubuntu/macos/windows — builds + tests on every push
```

Pending modules: `VirtualIntegrator.Lon.Ip852` (CEA-852 cross-platform transport), `VirtualIntegrator.OpcServer` (SOAP endpoint).

## Status at latest commit

Latest: **`e0d46bb`** — `feat(sites): load Circon site tree from OLE compound docs`. CI green on ubuntu/macos/windows.

What works end-to-end on a Win 10+ / Mac / Linux dev box with the .NET 8 SDK:

- `dotnet build` → clean
- `dotnet test` → all xunit tests pass
- `vi site open <path-to-vi/>` → prints the subsystem tree with page/device/image counts
- `vi lon scan --device LON1` → on Windows: opens OpenLdvChannel, throws `NotImplementedException` from `MsgOutBuffer.Encode` (NIU bit layout pending)
- `docker compose up -d postgres` → Postgres on localhost:5432 (vi / vi)
- `dotnet ef migrations add Initial` → migration generation ready (not yet run)

## Local environment on the Win 7 box

| Tool | Path | Notes |
|---|---|---|
| Git | on PATH | |
| GitHub CLI 2.32.1 | `C:\Users\shackleford\bin\gh-cli\bin\gh.exe` | Portable install (Win 7 compatible). Auth already set up as `Trucker2827`. Use `gh auth setup-git` for credential helper. |
| Node 18 | on PATH | |
| Python 3.8.10 | `C:\Users\shackleford\AppData\Local\Programs\Python\Python38\python.exe` | Not on PATH. Last Win 7 compatible release. |
| .NET 8 SDK | **NOT installable on Win 7** | Development/compilation happens on a modern box. CI builds on GitHub Actions. |
| Echelon LNS runtime | `C:\LonWorks\` | Full install. OpenLDV + xDriver + LNS 3.25 all present. |
| Echelon USB Network Interface | Plugged in, status OK | U10/U20/U60 TP/FT-10 adapter. `LdvxBroker` service running. |
| SQL Server 2014 `CIRCON` | Running | Hosts original `circon` DB (140 tables, schema v2.87). READ-ONLY inspection only. |
| CirconSite service | Running | Background Circon runtime. |

## Local-only research artifacts

**NOT in git.** Live at `VirtualIntegrator_Claude/` (inside the repo folder for organizational convenience, excluded via `.gitignore`):

- `extracted/images/` — 68 static HVAC icons from `BIN\Images\`
- `extracted/carved_images/` — 466 bitmaps carved from site OLE files (415 animated GIFs)
- `extracted/pe_resources/` — 377 BMP/ICO/CUR/RCDATA from 44 OCX files
- `extracted/managed_named/` — 393 named .NET resources (`pctDoor.Image.png`, etc.)
- `extracted/site_data/Duke Realty/Building 1835/` — live site (3 floors, 85 devices, 28 backup ZIPs 2019–2026)
- `extracted/managed/`, `extracted/ocx/` — copied legacy binaries
- `extracted/object_graphs/` — per-file class-name catalogs for 79 site OLE files
- `extracted/manifest/` — Node scripts for every extraction pass (`extract_ole.js`, `scan_images.js`, `extract_pe_resources.js`, `extract_resources_named.js`, `walk_ole_objects.js`)

Scripts can be rerun; `MANIFEST.md` inside `extracted/` has absolute paths and totals.

## Non-negotiable constraints

- **Do NOT modify the original Circon install** (`C:\Program Files (x86)\Circon\`, `C:\LonWorks\`, SQL Server `circon` DB, Circon services, LNS runtime). Observe only — `ReflectionOnlyLoad` and read-only queries are fine.
- **Copy-first rule:** any legacy binary or config going into a tool must be copied to an isolated folder first.
- **No `git add -A` / `git add .`** — always stage paths explicitly. Using bulk-add once pushed 548 MB of research data into the public repo (commit `e0d46bb`); the user chose to accept rather than force-push, but the mistake must not recur.

## Where to pick up next

Options in priority order:

1. **Avalonia UI tree view** — surface the `Project` → `Subsystem` → `GraphicPage` / `DeviceInstance` tree in `MainWindow.axaml`. First visible "site loaded" moment. Depends on nothing else.
2. **NIU bit layout for `MsgOutBuffer.Encode`** — cross-reference `izot/lon-stack-ex` (`ni_msg.h`) and the OpenLDV Programmer's Guide §4, implement bit-exact encoding, verify against the attached Echelon USB adapter. First real packet on wire.
3. **Initial EF Core migration** — run `dotnet ef migrations add Initial` on a modern box (not possible on the Win 7 workstation).
4. **OPC XML-DA server project** — ASP.NET Core SOAP endpoint skeleton with the 7 standard operations (Browse, GetStatus, Read, Write, Subscribe, SubscriptionCancel, GetProperties).

Last user pick was **#1 (site loader)** — it shipped with `e0d46bb`. **Next natural pick is the Avalonia tree view** that consumes `SiteLoader.Load(...)`.

## Known open items

- `OpenLdvChannel.ScanAsync` / `ReadNvAsync.SendAndAwaitResponseAsync` — throws `NotImplementedException` until NIU wire layout lands + an inbound message parser is written.
- `MsgOutBuffer.Encode` — stubbed, pending bit-exact cross-check.
- `NetworkManagement` message code map — sourced from izot + LonTalk v3.0 spec; verify against a real device when NIU is wired.
- Full OLE object-graph geometry decoder — deferred to UI render work (need rectangle positions / OCX placements, not just carved bitmaps).
- TeeChart RCDATA palette format — deliberately unreversed; will replace with modern charting lib.

## Reference docs in the repo

- [`docs/legacy-research/lontalk-protocol.md`](docs/legacy-research/lontalk-protocol.md) — reimplementation plan (Options A–D, Phase 0–4)
- [`docs/legacy-research/lontalk-phase0-findings.md`](docs/legacy-research/lontalk-phase0-findings.md) — free specs, iLON pricing, patent status, gotchas
- [`docs/legacy-research/asset-inventory.md`](docs/legacy-research/asset-inventory.md) — full ~1,315-asset inventory + DB BLOB table

---

*Last updated: 2026-11-20. Commit `e0d46bb` on `main`.*
