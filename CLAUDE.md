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
  VirtualIntegrator.Core/          Domain + Sites/ (Project, Subsystem, GraphicPage, DeviceInstance, CarvedImage, OleGraphObject+OleBounds with decoded name+bounds, SiteLoader, OleGraphicReader using OpenMcdf 3) + Lon/ (LonAddress, ILonChannel, INvSource+NullNvSource, TagPath) + Lon/Protocol/ (all addr fmts incl Multicast, LonMessage/In/Source) + Xif/ (XifParser, XifDocument) + Snvt/ (SnvtDefinition, 15-entry SnvtLibrary, big-endian SnvtCodec)
  VirtualIntegrator.Data/          EF Core + Postgres entities + DbContext + DesignTimeDbContextFactory + hand-written Initial migration + model snapshot
  VirtualIntegrator.Lon.OpenLdv/   Windows-only ILonChannel via P/Invoke to OpenLDV.dll — MsgOutBuffer (all 5 addr fmts), MsgInBuffer (SubnetNode + NeuronId sources), ScanAsync, ReadNvAsync request/response correlation, OpenLdvNvSource bridging ILonChannel → INvSource
  VirtualIntegrator.Lon.Ip852/     Cross-platform CEA-852 transport skeleton — Ip852Header record, Ip852FrameCodec (16-byte header + extended + inner PDU), Ip852Channel : ILonChannel (UDP socket wired; Scan/Read/Write throw NotImplemented pending CS handshake + inner L2 PDU encoder)
  VirtualIntegrator.OpcServer/     ASP.NET Core 8 + SoapCore — OPC XML-DA 1.0 SOAP endpoint at /opc. Wired: GetStatus, Read, Write (through INvSource), Subscribe / SubscriptionPolledRefresh / SubscriptionCancel (poll-driven via SubscriptionStore). Browse / GetProperties still stubbed. Program.cs registers OpenLdvNvSource when VI_LON_DEVICE is set on Windows, else NullNvSource.
  VirtualIntegrator.Ui/            Avalonia 11.2 shell — TreeView + GridSplitter + detail pane with thumbnail preview, pan+Ctrl-wheel-zoom Canvas floor-plan renderer with per-shape labels (decoded OLE bounds → coloured rectangles), File → Open Site folder picker
  VirtualIntegrator.Cli/           System.CommandLine: `vi lon scan|read|write`, `vi site open`, `vi xif info`, `vi snvt list|decode`
tests/
  VirtualIntegrator.Core.Tests/    xunit across LonAddress / LonMessage builders / OleGraphicReader (incl. decoded name+bounds) / SiteLoader / MsgOutBuffer (5 addr fmts) / MsgInBuffer (SubnetNode + NeuronId + error cases) / Response matcher / Ip852FrameCodec (round-trip + error) / TagPath / SubscriptionStore / XifParser / SnvtCodec
docs/legacy-research/
  lontalk-protocol.md              Plan for reimplementing CEA-709 / CEA-852
  lontalk-phase0-findings.md       Free specs, reference impls, patent status, hardware
  asset-inventory.md               ~1,315 raster assets catalogued from legacy install
compose.yml                        Postgres 16-alpine for local dev
.github/workflows/ci.yml           Matrix: ubuntu/macos/windows — builds + tests on every push
```

All planned modules now exist. Remaining work is filling in TODOs within them.

## Status at latest commit

Latest: **`e2f895c`** — `chore(ci): suppress CA1720` finishing the SNVT library + codec series. CI green on ubuntu/macos/windows.

What works end-to-end on a Win 10+ / Mac / Linux dev box with the .NET 8 SDK:

- `dotnet build` → clean
- `dotnet test` → all xunit tests pass
- **UI:** `vi` GUI → File → Open Site folder picker loads the Duke Realty site. TreeView shows Project → Subsystem → Page / Device; selecting a Page draws the decoded floor plan as labelled rectangles on a Canvas (CRectOb blue, CGenericOcx amber, CBtnRteOb red). Pan via scrollbars; **Ctrl+Wheel to zoom** (10%–800%) with a Reset button. Thumbnail + text detail underneath.
- **CLI:** `vi site open`, `vi lon scan|read|write`, `vi xif info`, `vi snvt list|decode`
- **LonTalk channel (Windows + OpenLDV + attached Echelon USB):** `vi lon scan --device LON1` encodes a NmQueryId broadcast, decodes replies via MsgInBuffer, yields LonSource (SubnetNode OR unconfigured NeuronId). `vi lon write` encodes NvUpdate → ldv_write. `vi lon read` encodes NvFetch REQUEST, polls ldv_read, matches response via IsResponseFrom(expectedSource), returns payload (3 s timeout).
- **OPC XML-DA server** at `http://localhost:5080` (`dotnet run --project src/VirtualIntegrator.OpcServer`):
  - `GET /status` → GetStatus payload (sanity check)
  - SOAP `/opc`: GetStatus, Read, Write, Subscribe, SubscriptionPolledRefresh, SubscriptionCancel all return real responses. Browse / GetProperties still throw NotImplementedException.
  - Default `NullNvSource` → Quality=Bad with "no LonTalk channel configured". Set `VI_LON_DEVICE=LON1` on Windows to swap in `OpenLdvNvSource` → OPC Read/Write hit the real adapter.
- **XIF:** `vi xif info <path>` parses real LonMark XIF files (program id, device name, variable count/list). Tested on a 161-variable Tracer LCI-I.xif from Duke Realty.
- **SNVT:** `vi snvt list` prints 15 seeded types from the LonMark Master List v15; `vi snvt decode 105 08CA` returns `SNVT_temp_p raw=08CA value=22.5 °C`. Big-endian codec, round-trip tested.
- **Ip852:** project compiles cross-platform; Ip852Channel : ILonChannel binds a UDP socket and carries the CEA-852 header codec. Scan/Read/Write throw NotImplementedException pending CS handshake + inner LonTalk L2 PDU encoder.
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

Done since the last `CLAUDE.md` update (10 commits):
- Floor-plan labels + ToolTips on each rectangle
- OPC Read wiring through `INvSource` with `subnet/node/nvIndex` item paths
- OPC Write wiring (symmetric)
- `OpenLdvNvSource` — OPC server talks to the live LonTalk network on Windows via `VI_LON_DEVICE`
- `VirtualIntegrator.Lon.Ip852` skeleton — CEA-852 header codec + UDP-backed `Ip852Channel`
- Pan + Ctrl-wheel zoom on the floor-plan Canvas
- OPC subscriptions MVP (`Subscribe` / `SubscriptionPolledRefresh` / `SubscriptionCancel` via `SubscriptionStore`, poll-driven change detection)
- XIF v4 parser (tested on real 161-variable LCI-I.xif)
- SNVT type library (15 seeded entries) + big-endian scalar codec

Remaining options, in priority order:

1. **Ip852 CS handshake + inner LonTalk L2 PDU encoder** — finish the cross-platform transport so Scan/Read/Write stop throwing on non-Windows.
2. **Timer-driven OPC subscriptions** — replace poll-on-refresh with a background sampler per subscription at the requested rate, buffered push.
3. **Deeper XIF decoding** — extract the SNVT type per VAR, functional blocks, configuration properties.
4. **Full SNVT library** — expand the 15-entry seed to the full ~200 types from the Master List v15 PDF.
5. **UI floor-plan polish** — use carved bitmaps as fills for CGenericOcx of the Image point type instead of amber rectangles; CStaticText rendering.
6. **OPC Browse / GetProperties** — address-space tree + item-metadata exposure.

## Known open items

- OPC `Browse` and `GetProperties` operations throw `NotImplementedException`.
- `Ip852Channel` Scan/Read/Write throw — CS handshake + inner L2 PDU encoder pending.
- `MsgInBuffer` — rejects Group/Broadcast source address formats; add when we see them in real captures.
- `OleGraphicReader` body decoder — handles CRectOb, CGenericOcx, CBtnRteOb, CHyperFrameOb bounds + names. CHyperViewOb carries a background colour (4 bytes) that we don't yet expose. Other MFC classes landing in `.vbd` files will need their own body layouts.
- `SnvtLibrary` seeded with 15 common types; full ~200-entry table from Master List v15 is a follow-up.
- `XifParser` extracts program id / device name / variable list, not SNVT type per VAR or functional blocks.
- NU1902 (OpenMcdf) + CA1720 (SNVT enum names matching primitives) suppressed globally in `Directory.Build.props`.
- TeeChart RCDATA palette format — deliberately unreversed; will replace with modern charting lib.

## Reference docs in the repo

- [`docs/legacy-research/lontalk-protocol.md`](docs/legacy-research/lontalk-protocol.md) — reimplementation plan (Options A–D, Phase 0–4)
- [`docs/legacy-research/lontalk-phase0-findings.md`](docs/legacy-research/lontalk-phase0-findings.md) — free specs, iLON pricing, patent status, gotchas
- [`docs/legacy-research/asset-inventory.md`](docs/legacy-research/asset-inventory.md) — full ~1,315-asset inventory + DB BLOB table

---

*Last updated: 2026-12-14. Commit `e2f895c` on `main`.*
