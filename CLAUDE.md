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
  VirtualIntegrator.Core/          Domain + Sites/ (Project, Subsystem, GraphicPage, DeviceInstance, CarvedImage, OleGraphObject, OleBounds, SiteLoader, OleGraphicReader using OpenMcdf 3) + Lon/ (LonAddress, ILonChannel) + Lon/Protocol/ (ServiceType, LonDestination incl Multicast, MessageCode, LonMessage, LonInboundMessage, InboundKind, LonSource {SubnetNode, NeuronId})
  VirtualIntegrator.Data/          EF Core + Postgres entities + DbContext + DesignTimeDbContextFactory + hand-written Initial migration + model snapshot
  VirtualIntegrator.Lon.OpenLdv/   Windows-only ILonChannel impl via P/Invoke to OpenLDV.dll — MsgOutBuffer (all 5 addr fmts) + MsgInBuffer (SubnetNode + NeuronId sources) + working ScanAsync + ReadNvAsync request/response correlation
  VirtualIntegrator.OpcServer/     ASP.NET Core 8 + SoapCore — OPC XML-DA 1.0 SOAP endpoint at /opc; GetStatus returns real server-state payload, other 6 operations stubbed
  VirtualIntegrator.Ui/            Avalonia 11.2 shell — TreeView + GridSplitter + detail pane with thumbnail preview, Canvas-based floor-plan renderer (decoded OLE bounds → coloured rectangles), File → Open Site folder picker
  VirtualIntegrator.Cli/           System.CommandLine: `vi lon scan|read|write`, `vi site open`
tests/
  VirtualIntegrator.Core.Tests/    xunit: LonAddress, LonMessage builders, OleGraphicReader (synthetic .vbd incl. decoded bounds), SiteLoader, MsgOutBuffer (5 addr fmts), MsgInBuffer (SubnetNode + NeuronId sources + error cases), OpenLdvChannel response-matcher
docs/legacy-research/
  lontalk-protocol.md              Plan for reimplementing CEA-709 / CEA-852
  lontalk-phase0-findings.md       Free specs, reference impls, patent status, hardware
  asset-inventory.md               ~1,315 raster assets catalogued from legacy install
compose.yml                        Postgres 16-alpine for local dev
.github/workflows/ci.yml           Matrix: ubuntu/macos/windows — builds + tests on every push
```

Pending modules: `VirtualIntegrator.Lon.Ip852` (CEA-852 cross-platform transport).

## Status at latest commit

Latest: **`18ce949`** — `feat(ui): render decoded OLE bounds as colored rectangles on a Canvas` (building on `6b9d7e5` empirical position decoder). CI green on ubuntu/macos/windows.

What works end-to-end on a Win 10+ / Mac / Linux dev box with the .NET 8 SDK:

- `dotnet build` → clean
- `dotnet test` → all xunit tests pass
- `vi site open <path-to-vi/>` → prints the subsystem tree with page/device/image counts
- `vi` GUI → File → Open Site folder picker loads the Duke Realty site; TreeView shows Project → Subsystem → Page / Device; selecting a Page draws the decoded floor plan as coloured rectangles on a Canvas (CRectOb blue, CGenericOcx amber, CBtnRteOb red), plus thumbnail + text details underneath
- OLE body decoder recovers each object's **instance name** and **bounding box** empirically verified against 92 CHyperFrameOb / 83 CRectOb / 90 CGenericOcx / 5 CBtnRteOb instances in the Duke Realty project
- **`vi lon scan --device LON1`** (Windows + OpenLDV + attached Echelon USB) → encodes a `NmQueryId` broadcast, polls `ldv_read` for 3 s, decodes replies via `MsgInBuffer`, yields `LonSource` for each respondent (SubnetNode OR unconfigured NeuronId — commissioning flow covered)
- **`vi lon write <d/s/n> <nvIndex> <hex>`** → encodes `NvUpdate` via `MsgOutBuffer.Encode` → `ldv_write`
- **`vi lon read <d/s/n> <nvIndex>`** → encodes `NvFetch` REQUEST, writes, polls `ldv_read`, matches response via `IsResponseFrom(expectedSource)`, returns payload bytes; 3 s timeout → `TimeoutException`
- OPC server runs via `dotnet run --project src/VirtualIntegrator.OpcServer` on http://localhost:5080; `GET /` tiny service index, `GET /status` quick sanity, SOAP endpoint at `/opc` (GetStatus works end-to-end, other 6 ops return `NotImplementedException`)
- `docker compose up -d postgres` + `dotnet ef database update --project src/VirtualIntegrator.Data` applies the hand-written `20261214000000_Initial` migration (5 tables, FKs, unique indexes)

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

Done since the last `CLAUDE.md` update:
- ReadNvAsync request/response correlation (bidirectional channel complete)
- Initial EF Core migration (hand-written + model snapshot)
- OPC XML-DA server skeleton (SoapCore, GetStatus working, /status + /opc endpoints)
- Multicast outbound encoding (all 5 addressing formats covered)
- Inbound NeuronId source parsing + `LonSource` discriminated union
- ScanAsync surfaces NeuronId respondents (commissioning flow)
- OLE object-graph marker scan + body length + hex preview
- Empirical body-layout research across 97 live site files → **position decoder**
- UI Canvas renderer drawing decoded bounding boxes

Remaining options, in priority order:

1. **OPC Read / Write wiring** — bind the currently-stubbed OPC ops to the LonTalk NV cache + `OpenLdvChannel`. Requires a tag-namespace model mapping OPC item paths to (subnet/node, nvIndex).
2. **`VirtualIntegrator.Lon.Ip852` transport** — cross-platform CEA-852 UDP channel so Mac/Linux runs don't need Windows/OpenLDV. Reference: izot/lon-stack-ex.
3. **Floor-plan polish** — pan/zoom on the Canvas; render object labels; use carved bitmaps as fills for CGenericOcx of the Image point type instead of amber rectangles.
4. **OPC subscriptions** — the state machine for client subscriptions + sampling-rate aware NV polling, then Read/Write/Subscribe become real.
5. **XIF/DRF parser** — replaces `CirconLdrf.dll`; recovers the device template catalog so new nodes can be commissioned.
6. **SNVT type library** — scale/offset/units for all ~200 standard types.

## Known open items

- OPC server operations Read/Write/Browse/Subscribe/SubscriptionCancel/GetProperties all throw `NotImplementedException`.
- `MsgInBuffer` — rejects Group/Broadcast source address formats; add when we see them in captures from a real device.
- `OleGraphicReader` body decoder — currently handles CRectOb, CGenericOcx, CBtnRteOb, CHyperFrameOb bounds + names. CHyperViewOb carries a background colour (4 bytes) that we don't yet expose. Other MFC classes landing in `.vbd` files will need their own body layouts.
- NU1902 suppressed globally in `Directory.Build.props` for OpenMcdf — revisit when upstream ships a patched release.
- TeeChart RCDATA palette format — deliberately unreversed; will replace with modern charting lib.
- Floor-plan Canvas has no zoom / pan / label rendering yet.

## Reference docs in the repo

- [`docs/legacy-research/lontalk-protocol.md`](docs/legacy-research/lontalk-protocol.md) — reimplementation plan (Options A–D, Phase 0–4)
- [`docs/legacy-research/lontalk-phase0-findings.md`](docs/legacy-research/lontalk-phase0-findings.md) — free specs, iLON pricing, patent status, gotchas
- [`docs/legacy-research/asset-inventory.md`](docs/legacy-research/asset-inventory.md) — full ~1,315-asset inventory + DB BLOB table

---

*Last updated: 2026-12-14. Commit `18ce949` on `main`.*
