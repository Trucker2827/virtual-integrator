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
  VirtualIntegrator.Core/          Domain + Sites/ (Project, Subsystem, GraphicPage, DeviceInstance, CarvedImage, SiteLoader, OleGraphicReader using OpenMcdf 3) + Lon/ (LonAddress, ILonChannel) + Lon/Protocol/ (ServiceType, LonDestination, MessageCode, LonMessage, LonInboundMessage, InboundKind)
  VirtualIntegrator.Data/          EF Core + Postgres entities + DbContext + DesignTimeDbContextFactory
  VirtualIntegrator.Lon.OpenLdv/   Windows-only ILonChannel impl via P/Invoke to OpenLDV.dll — MsgOutBuffer (SubnetNode / Broadcast / Group / NeuronId) + MsgInBuffer (SubnetNode source) + working ScanAsync
  VirtualIntegrator.Ui/            Avalonia 11.2 shell — TreeView + GridSplitter + detail pane with thumbnail preview of first carved image, File → Open Site folder picker via StorageProvider
  VirtualIntegrator.Cli/           System.CommandLine: `vi lon scan|read|write`, `vi site open`
tests/
  VirtualIntegrator.Core.Tests/    xunit: LonAddress, LonMessage builders, OleGraphicReader (synthetic .vbd), SiteLoader (directory walk), MsgOutBuffer (4 addr fmts), MsgInBuffer (decode + error cases)
docs/legacy-research/
  lontalk-protocol.md              Plan for reimplementing CEA-709 / CEA-852
  lontalk-phase0-findings.md       Free specs, reference impls, patent status, hardware
  asset-inventory.md               ~1,315 raster assets catalogued from legacy install
compose.yml                        Postgres 16-alpine for local dev
.github/workflows/ci.yml           Matrix: ubuntu/macos/windows — builds + tests on every push
```

Pending modules: `VirtualIntegrator.Lon.Ip852` (CEA-852 cross-platform transport), `VirtualIntegrator.OpcServer` (SOAP endpoint).

## Status at latest commit

Latest: **`020db4b`** — `feat(lon): outbound Group + NeuronId addressing in MsgOutBuffer`. CI green on ubuntu/macos/windows.

What works end-to-end on a Win 10+ / Mac / Linux dev box with the .NET 8 SDK:

- `dotnet build` → clean
- `dotnet test` → all xunit tests pass
- `vi site open <path-to-vi/>` → prints the subsystem tree with page/device/image counts
- `vi` GUI → File → Open Site folder picker loads the Duke Realty site; TreeView shows Project → Subsystem → Page / Device; selecting a leaf shows a thumbnail preview (first carved PNG/JPEG/GIF) plus path/counts
- **`vi lon scan --device LON1` (Windows + OpenLDV + attached Echelon USB)** → encodes a `NmQueryId` broadcast (`addrFmt=0`), writes via `ldv_write`, polls `ldv_read` for 3 s, decodes `NmQueryId | ResponseBit` replies via `MsgInBuffer`, and prints each respondent's subnet/node
- **`vi lon write <d/s/n> <nvIndex> <hex>`** → encodes `NvUpdate` with SubnetNode addressing and dispatches via `ldv_write`
- `vi lon read` → encode happens but request/response correlation still stubbed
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

Done since the last `CLAUDE.md` update: Avalonia tree view + thumbnail preview, OpenMcdf 3 upgrade, MsgOutBuffer (4 addr fmts), MsgInBuffer, ScanAsync wired.

Remaining options, in priority order:

1. **Request/response correlation in `OpenLdvChannel.ReadNvAsync`** — the encoder is done; just need to wrap `ldv_read` → `MsgInBuffer.Decode` → wait for response with matching service-REQUEST transaction. Pairs naturally with ScanAsync's loop pattern.
2. **Initial EF Core migration** — run `dotnet ef migrations add Initial` on a modern box (needs the .NET SDK — not possible on the Win 7 workstation). Commits the generated migration + model snapshot.
3. **OPC XML-DA server project** — ASP.NET Core SOAP endpoint skeleton with the 7 standard operations (Browse, GetStatus, Read, Write, Subscribe, SubscriptionCancel, GetProperties).
4. **Inbound non-SubnetNode source parsing in `MsgInBuffer`** — currently throws; needs NeuronId/Group/Broadcast source layouts.
5. **Multicast outbound addressing** — only remaining address format that still throws.
6. **Full OLE object-graph geometry decoder** — needed to render floor plans vector-exactly in the UI rather than showing thumbnails.

Last user pick was **(a) inbound message parser + ScanAsync** followed by **(b) Group + NeuronId addressing** — both shipped. Natural next is **#1 (ReadNvAsync correlation)** to finish the bidirectional channel.

## Known open items

- `OpenLdvChannel.ReadNvAsync.SendAndAwaitResponseAsync` — throws `NotImplementedException` until request/response correlation is wired (transaction IDs, timeout handling).
- `MsgInBuffer` — rejects non-SubnetNode source address formats; needs NeuronId/Group/Broadcast source parsing when we care about unconfigured-node QueryId replies.
- `MsgOutBuffer` Multicast — throws; follow-up when Multicast is first used.
- `NetworkManagement` message code map — sourced from izot + LonTalk v3.0 spec; verify against a real device when first scan is run on real hardware.
- Full OLE object-graph geometry decoder — deferred to UI render work (need rectangle positions / OCX placements, not just carved bitmaps).
- NU1902 suppressed globally in `Directory.Build.props` for OpenMcdf — revisit when upstream ships a patched release.
- TeeChart RCDATA palette format — deliberately unreversed; will replace with modern charting lib.

## Reference docs in the repo

- [`docs/legacy-research/lontalk-protocol.md`](docs/legacy-research/lontalk-protocol.md) — reimplementation plan (Options A–D, Phase 0–4)
- [`docs/legacy-research/lontalk-phase0-findings.md`](docs/legacy-research/lontalk-phase0-findings.md) — free specs, iLON pricing, patent status, gotchas
- [`docs/legacy-research/asset-inventory.md`](docs/legacy-research/asset-inventory.md) — full ~1,315-asset inventory + DB BLOB table

---

*Last updated: 2026-12-14. Commit `020db4b` on `main`.*
