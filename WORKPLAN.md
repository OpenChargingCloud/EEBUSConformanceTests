# EEBUS Conformance & Interoperability Tests — Work Plan

**Repository:** `OpenChargingCloud/EEBUSConformanceTests`
**Status:** 2026-07-26 (after analysing ship-go, spine-go, eebus-go, Hermod, Styx, WWCP_EEBUS
and the official specifications in `docs/specs/`)
**Audience:** Autonomous coding agents (Opus 5 / Sonnet 5 et al.) working through the work packages.

---

## 0. Mission and scope

Build the **EEBUS Conformance & Interoperability Tests**: a test bench which measures any EEBUS
device against the official test specifications, together with the complete stack it needs in
order to be able to ask the questions — SHIP client/server, SPINE client/server, a **use case
layer**, and **example simulations for e-mobility** (LPC, MPC, OPEV, …). The suite (NUnit) runs
against our own stack as a self test and against other implementations (ship-go, spine-go,
eebus-go, EVCC, EEBUS.Net, …) as an interoperability test.

**Two repository model (decision by Achim, 2026-07-26):**

| Repository | Role |
|---|---|
| [`OpenChargingCloud/WWCP_EEBUS`](https://github.com/OpenChargingCloud/WWCP_EEBUS) (submodule `libs/WWCP_EEBUS`) | **The stack.** `WWCP_EEBUS_SHIP`, `WWCP_EEBUS_SPINE`, `WWCP_EEBUS_UseCases` (and their unit tests) are built here. The existing code is refactored (→ WP-W0). All "production" work packages (WP01–WP09) deliver into this repository. |
| `OpenChargingCloud/EEBUSConformanceTests` (this repository) | **The test bench.** Conformance catalog (WP11), interoperability harness (WP12), simulations (WP10), device replay, reference submodules, specifications. It primarily tests WWCP_EEBUS, but can test any EEBUS device. |

Changes to `libs/WWCP_EEBUS` are committed and pushed within the submodule (after Achim's
approval); afterwards the submodule pointer is updated here.

### Status (2026-07-26)

| WP | Status |
|---|---|
| **WP-W0** | ✅ done — `WWCP_EEBUS` builds standalone (Styx + Hermod only), `dotnet test` green (13 tests) |
| **WP-W1** | ✅ done — `WWCP_EEBUS_Adapter` joins `WWCP_EEBUS.sln` and builds (0 errors); `WWCP_Core` and `WWCP_POI` added as submodules and drifted. Reverses WP-W0's **variant A**. The first compiler run this project ever had found 30 errors in four families, 34 more behind them, and two defects left deliberately warning — still **untested** |
| **WP-W2** | ⬜ open — **the EEBUS-to-WWCP bridge, and a correction to WP-W1.** The fix WP-W1 named for its own first defect is not available: the overlay base classes are built oppositely (the client inherits Hermod's, the server wraps one), and `Reachability`'s two interfaces are implemented by **no class** in WWCP_Core or WWCP_EEBUS, so the adapter's routing is unreachable regardless. Making them implementable means JSON send methods on a binary transport — a design decision, not a repair. Nothing changed in the adapter |
| **WP00** | ✅ done — `EEBUSConformanceTests.sln`, CLI, conformance and interoperability test projects, GitHub Actions CI; `dotnet test` green (5 tests + 2 interoperability tests reporting "inconclusive" without Go) |
| **WP01** | ✅ done — complete SHIP message set (including init/CMI, the PIN family, `accessMethodsRequest`), **EEBUSJSON** verified against the golden vectors of ship-go, `SHIPFrame` framing, `SHIPMessageExchangeStates` (0–39) |
| **WP02** | ✅ done — `SKI` value type, ECDSA P-256 certificates with subject key identifier, SHA-256 fingerprint, SHIP TLS profile; a real TLS handshake with mutual authentication in the tests; ADR `docs/adr/0001-tls-cipher-suites.md` |
| **WP03** | ✅ done — `SHIPServiceTXT` (SHIP 7.3.2 including `serial`/`cat`, manufacturer keys survive parsing), `SHIPServiceInstance`, `ISHIPDiscovery` with two implementations: **`SHIPMDNSDiscovery`** (real multicast DNS: responder, browser, goodbye with TTL 0) and `InMemorySHIPDiscovery` for environments without multicast. **Own DNS-SD wire encoding** (`SHIPMDNSMessage`), because Hermod's `TXT` carries only *one* string while DNS-SD requires one character string per key/value pair (RFC 6763 §6.1) — including name compression when reading. Live test over real multicast green. |
| **WP04** | ✅ done — `SHIPConnection` with all phases (CMI, hello including prolongation, protocol handshake, PIN, access methods, data, close); **every timer runs on a TimeProvider**, tests use `FakeTimeProvider` without a single real wait |
| **WP05** | ✅ done — `SHIPNode` (connection registry, **double connection rule** SHIP 12.2.2 in both directions, pairing with approve/reject, `ISHIPTrustStore` as in-memory and JSON file variant, protection against connecting to itself) plus **`SHIPWebSocketEndpoint`**: Hermod WebSocket server and client with sub protocol `ship`, the TLS profile of WP02, SKI extraction from the TLS handshake. **End-to-end test green:** two nodes over real TLS WebSockets, from the TLS handshake to the SPINE datagram. |
| **WP06a** | ✅ done — `Apps/EEBUSModelGen` generates the SPINE 1.3.0 model from the 76 official XSDs: **562 complex types, 81 enumerations, 142 functions, 2133 properties** in 121 checked-in files. Extensible string types in the `PredefinedStrings` style, the function registry `SPINEFunctions`, `[EEBUSFunction]`/`[EEBUSKey]` metadata, the ISO 8601 types keeping their text, `SPINEJSON` for the two JSON defaults which are wrong for this protocol. Checked against spine-go through a generated fixture **and** against its 23 recorded datagrams; ADR `docs/adr/0002-spine-model-generation.md`, three findings in `docs/spec-deviations.md` |
| **WP06b** | ✅ done — the generated types are `partial` and serialise **opt-in**, so the hand-written semantics live under `WWCP_EEBUS_SPINE/Additions/` and cannot leak into a datagram: `ScaledNumberType.Value`/`FromValue` (decimal, exact), the address `ToString`/`Matches`/`Clone`, `TimePeriodType.Duration(TimeProvider)`, `PossibleOperationsType`, `CmdType`/`FilterType`/`CmdControlType` reaching every function through the generated `[EEBUSFunction]` metadata, the one-line datagram overview, the SPINE error numbers, `UseCaseInformationDataType` set/find/supports/remove |
| **WP06c** | ✅ done — the **restricted function exchange** (SPINE 1.3.0, § 5.3.4) as one generic engine over the model metadata, `WWCP_EEBUS_SPINE/Update/`: selector matching (including the exact-match rule for entity addresses), element filters which reach into nested elements, merging by identifiers, the "list item without identifier applies to all entries" rule, the write marks, and `SPINERead` for the answering half of a partial read. **All 29 official example datagrams of Annex A** are tests: read by the model, written back unchanged, put through the EEBUS JSON transformation of SHIP and back, and applied to a defined state. ADR `docs/adr/0003-spine-update-system.md`, four further findings (S4–S7) in `docs/spec-deviations.md` |
| **WP07** | ✅ done — the **SPINE core** in `WWCP_EEBUS_SPINE/Core/`: the device/entity/feature tree on both sides, `SPINEFunctionData` (one class for all 142 functions), `SPINESender` (message counter, deduplication of unanswered requests, results and replies), `SPINELocalDevice.ProcessDatagram` (addressing, permissions, routing, and a SPINE result for every refusal), **node management** complete (detailed discovery in both directions including the entity add/remove notifies, use case data, destination list, subscription and binding calls), the subscription and binding registries, the **event bus** with core/application levels and the **heartbeat** on a TimeProvider. ADR `docs/adr/0004-spine-core.md`. 47 new tests over a loopback pair of devices which records every datagram |
| **WP08** | ✅ done — the **use case framework** in `WWCP_EEBUS_UseCases/`: `UseCaseNames`/`UseCaseActors` (SPINE leaves both enumerations deliberately empty), `UseCaseVersion` with the discovery rules of section 3.1.2 which every use case specification repeats, `AUseCase` (registration, availability, partner discovery, scenario matching against the partner's server features, events) and `UseCaseFeature` — one helper instead of the nine typed ones of eebus-go. The rules of `EEBus_UC_IG_GeneralGuidelines_V1.0.0` are applied where they are code and written down in the ADR where they are conformance checks for WP11. ADR `docs/adr/0005-use-case-framework.md`, finding S8 |
| **WP09/1** | ✅ done — **LPC on both sides** (`WWCP_EEBUS_UseCases/LPC/`): the energy guard and the controllable system, all four scenarios, and the **state machine of section 2.3** which eebus-go leaves to the application. 28 tests: the twelve transitions and Table 1 against a fake clock, and the whole use case over the wire from discovery through binding to the failsafe fallback |
| **WP09/2** | ✅ done — **OPEV on both sides** (`WWCP_EEBUS_UseCases/OPEV/`), including the **EV side, which eebus-go does not have**: the specification's chapter 3 behaviour of falling back to a safe current when the energy guard goes quiet ([OPEV-005], four seconds) or announces a failure ([OPEV-007]). 12 tests |
| **WP09/3** | ✅ done — **MPC on both sides** (`WWCP_EEBUS_UseCases/MPC/`): the five scenarios (power, energy, current, voltage, frequency), of which only the first is mandatory. The plainest use case and therefore the one where all the work is in the **descriptions** - a measured value is a number under an identifier, and what it means comes from two descriptions in two features. 11 tests |
| **WP09/4** | ✅ done — **LPP and MGCP** (`WWCP_EEBUS_UseCases/LimitationOfPower/`, `Monitoring/`, `LPP/`, `MGCP/`): both are a use case we already had, pointed elsewhere, so both were **generalised rather than copied** — LPC/LPP now share one profile-driven state machine and pair of actors, MPC/MGCP one profile-driven measuring and watching side. Doing so made "two use cases on one entity" normal (a battery is limited in both directions; a grid meter is regularly an MPC monitored unit too) and turned up **three places which assumed they were alone** on a shared feature, each now pinned by a test. ADR `docs/adr/0006-one-feature-many-use-cases.md`. 16 new tests, 97 in the use case suite |
| **WP09/5** | ✅ done — **EVSECC, EVCC, EVCEM and EVSOC** (`WWCP_EEBUS_UseCases/Commissioning/`, `EVSECC/`, `EVCC/`, `EVCEM/`, `EVSOC/`): the commissioning pair got a shared profile-driven layer for the two facts every commissioning use case carries (manufacturer data, operating state), the measuring pair became two more `MonitoringProfile`s. EVSOC is where the monitoring shape stops — **not every measured quantity is on a wire**, so a state of charge gets no phase, no electrical connection parameter description and no commodity type. This is also the work package where one entity playing four server actors becomes the normal case, which turned up a **defect in OPEV from WP09/2**: it replaced three shared list functions wholesale and deleted the charging power limits of EVCC. ADR `docs/adr/0007-monitoring-is-not-always-electrical.md`, findings U1–U3. 42 new tests, 139 in the use case suite |
| **WP09/6** | ✅ done — **OSCEV and CEVC** (`WWCP_EEBUS_UseCases/ChargingCurrent/`, `OSCEV/`, `CEVC/`). OSCEV is OPEV with a **recommendation** instead of an obligation, so the two now share a profile-driven pair of actors; the one real difference is behaviour and it follows from that word — a car which loses its energy guard falls back to a safe current, a car which loses its energy manager just stops taking the advice. CEVC is the largest use case in the family: **three actors**, the TimeSeries and IncentiveTable models, and `updateRequired` — the only way a SPINE server can ask anybody for anything. It also broke an assumption the use case framework had held since WP08: **a partner may play two actors of one use case**, and the second entry was overwriting the first. ADR `docs/adr/0008-one-partner-many-actors.md`. 25 new tests, 164 in the use case suite |
| **WP09/7** | ✅ done — **EVCS** (`WWCP_EEBUS_UseCases/EVCS/`), and with it **WP09 is complete**: all thirteen use cases of the plan on both sides. The only one with no Go reference, so purely specification driven — which was the point of doing it. Two things in it are the reverse of what one expects and both are tests now: the **EVSE is the server** and the broker writes into it, and the positions of a charging summary are **percentages of the total** rather than amounts of their own. The generated model had every type and value the document names, so the specification-to-code pipeline held; the one thing needing judgement rather than transcription was that percentage reading. 11 new tests, 175 in the use case suite |
| **WP10** | ✅ done — **the e-mobility simulations** (`EEBUSSimulations/`, `eebus sim <name>`): the five scenarios of § 5 on one `FakeTimeProvider`, each producing a story with rule numbers and a table of numbers over time. The most valuable of them is `device-replay`, which feeds the **recorded answers of real products** through the ordinary datagram path and reports not what the device said but **what our stack could do with it** — a real Elli wallbox announces seven use cases and we can play all seven, including the EV charging summary, which has no Go reference and was written from the specification alone. It also turned finding U3 into U5. 15 smoke tests |
| **WP11a** | ✅ done — **the conformance test suite, protocol half** (`EEBUSConformance/`, `eebus conform`): the **whole official catalog** — 33 `TC_SHIP_*` and 31 `TC_SPINE_*` cases with their 52 requirements, roles, applicability and preconditions — as checked-in data, and **every one of the 64 executable** against a device. The test tool is deliberately not a SHIP node: half the catalog consists of things a well behaved node would never do, and all of it runs on a `FakeTimeProvider`, so twenty minutes of protocol take a few hundred milliseconds. Against our own stack: **60 passed, 1 warning, 1 failed, 2 not applicable** — and the run found **four real defects** (findings 4–7 in `docs/spec-deviations.md`), the worst of them one line which failed five test cases at once: the data exchange state refused every SME control message, so a perfectly legal access methods request killed the connection. The one failure is `TC_SHIP_CONN_001` and it stays: the specification's double connection rule and the one ship-go implements disagree, and following the specification would break us against the entire installed base (finding C1). 75 conformance tests |
| **WP11b** | ✅ done — **the conformance test suite, use case half**: `EEBus_UC_HighLevel_TestSpecification_{LPC,LPP,MGCP,MPC}_V1.0.2` — **203 abstract test cases** (LPC 51, LPP 51, MGCP 47, MPC 54) and their **216 requirements**, all of them executable, together with the four `EEBus_UC_ParameterSheet_*_V1.0.2` worksheets as JSON. The whole catalog is now **267 entries, 267 executable**. Against our own stack: **231 passed, 3 warnings, 1 failed, 32 not applicable, 0 inconclusive** — and the run found **six more real defects** (findings 8–13), the largest of them a rule which was not implemented at all: in "init", the failsafe state and "unlimited/autonomous", nothing but the limit may be written before a heartbeat and a limit have arrived, and the failsafe values were writable by anybody who could open a connection. The identifiers are `ATC_*` rather than `TC_*` — these specifications define *abstract* test cases, out of which the data sets of their section 6.11 derive **452 specific** ones, and the catalog carries both counts |
| **WP12** | 🟡 begun — the stack talks to a foreign implementation for the first time: **the `controlbox` of eebus-go limits our charging station by LPC** over real TLS, WebSocket and SHIP, is refused in a way it understands, and **when it disappears the station falls back to its failsafe limit until it is back**. What was missing for it was `SPINEOverSHIP` in WWCP_EEBUS, the connection between the two halves of the stack; until then every SPINE test ran over a loopback. Getting there found three defects the loopback had hidden (findings 16–18 in `docs/spec-deviations.md`). Since 2026-12-29 it **limits our production by LPP** as well, which showed that our production limit had had the wrong sign on the wire all along (finding 19). All of it runs against two control boxes, the one of enbility and the one of evcc's fork. Since 2026-12-30 they also **find us via mDNS and connect to us**, which showed that nobody could have: our endpoint only listened on `localhost` (finding 21). When both sides connect at once, **the same connection survives on both** (C1, findings 23 and 24). Since 2026-12-31 **we connect again by ourselves** as well, to an address or to whoever announces the SKI via mDNS; the latter showed that we forgot the addresses of others (finding 25). The other rows of the matrix are open |
| WP13–WP14 | open (order see § 10) |

**Test inventory (2026-12-31):** 151 SHIP + 109 SPINE + 206 use case tests within the stack (12 of
them `[Category("Loopback")]`: real sockets on this machine; 1 `[Category("LocalNetwork")]`:
multicast), 265 conformance tests
within the test bench, 12 simulation smoke tests, 37 interoperability tests (green in WSL; 14 of
them are `LocalNetwork` as well, because one side has to find the other). The CI runs `Loopback` and excludes `LocalNetwork`, because runners
provide neither multicast nor a free port 5353 reliably.

**Wire format bugs found in the existing code and fixed** (all of them uncovered by the new
tests — exactly what this repository is for):
1. `messageProtocolHandshake.formats` was serialised as a flat array instead of the complex
   type `{"formats":{"format":[…]}}` (XSD `MessageProtocolFormatsType`).
2. The access methods **response** used the element `accessMethodsRequest` instead of
   `accessMethods` — which made the handshake loop forever.
3. `connectionClose.reason` was read from the JSON property `"dns"` (copy and paste).

Decisions taken in WP-W0 (details in the work package): **variant A** (core without
`WWCP_Core`, adapter parked), `customData` removed from all SHIP wire types, one dedicated
`Version` class per project stating the implemented specification versions.

> **Variant A was reversed in WP-W1.** `WWCP_Core` and `WWCP_POI` are submodules now and
> the adapter is in the solution. Variant A was right while the core was being built — it
> is what kept WP01–WP09 free of `WWCP_Core` — but it also put this one project beyond the
> reach of every compiler for the whole of that time, and that part was never weighed. The
> `Version` decision in the same line is what the adapter then tripped over: it still asked
> for the shared `EEBUS.Version` that this split had removed.

Open points for Achim: both repositories have `commit.gpgsign=true`, so commits have to be
signed by Achim — the WP-W0 changes are **staged** on the submodule branch `wp-w0-refactoring`.

**Go environment (set up 2026-07-26):** Go **1.26.5** lives in WSL/Debian 13 below
`~/.local/go` (tarball, SHA-256 verified, installed without sudo; `~/.local/bin/go` is on the
login PATH via Debian's `~/.profile`). ship-go, spine-go and eebus-go build there without
errors, and WSL already has the **.NET 10 SDK** (10.0.302) — so the interoperability tests run
locally, entirely within WSL (verified: 2/2 green).
*Since the move to .NET 11 (2026-11-19):* the SDK that counts in WSL is the one on the
default PATH, `/usr/bin/dotnet` with 11.0.100. `~/.dotnet` there holds only 10.0.400, which
cannot target `net11.0`.
*Since 2026-12-28:* the interoperability tests run there on .NET 11 (11.0.101), 5/5 green. The Go
which counts is Debian's `/usr/bin/go` 1.24.4 by now; `~/.local/go` no longer exists. The three
reference repositories ask for `go 1.25.0`, which 1.24.4 downloads by itself on the first build.
**Important:** a Go toolchain inside WSL cannot sensibly be driven from a test run on Windows —
the Go peer would live in the WSL network namespace, which breaks mDNS discovery and the
direction where the Go peer connects to us. Therefore, for WP12: **always run the
interoperability suite on Linux or within WSL**
(`wsl -e bash -lc "cd … && dotnet test --filter TestCategory=Interop"`), just like the CI does.
On Windows, `GoToolchain.Require()` reports "inconclusive" together with that hint. The
reference repositories require Go >= 1.24 (spine-go and eebus-go even pin
`toolchain go1.24.4`) — the CI was corrected from 1.23 to 1.26 accordingly. *Since the pins of
2026-12-28 all three ask for `go 1.25.0`.*

Guiding principles:

1. **Hermod and Styx as the foundation** (git submodules below `libs/`): WebSocket client and
   server, TLS, DNS, logging, Illias helpers. Adopt the coding conventions of Hermod and Styx.
2. **NUnit 5.x** for all tests (like `HermodTests`).
3. **`System.TimeProvider` everywhere** time is involved (timers, timeouts, heartbeats,
   failsafe durations, timestamps). Tests use `FakeTimeProvider`. No `DateTime.Now`, no
   `Task.Delay(...)` without a TimeProvider, no `Thread.Sleep` in tests.
4. **Reference implementations as submodules** below `libs/` (ship-go, spine-go, eebus-go):
   the source for protocol details, golden files, and as interoperability peers. The fork of
   eebus-go by evcc is a peer only: where this document says "the Go behaviour", it is enbility's.
5. The stack has to master **both roles** (client *and* server) on the SHIP and SPINE level —
   only then can conformance tests be run against arbitrary devices.

---

## 1. Reference material

### 1.1 Submodules (already cloned)

| Path | Content | Most important files/folders |
|---|---|---|
| `libs/Styx` | Base library (Illias, CLI, …), Apache-2.0 | `Styx/Illias/` (helpers, `Time/Timestamp.cs`), `Styx/CLI/` |
| `libs/MetrologicalCBOR.NET`, `libs/COSE.NET` | SI units, CBOR and COSE, Apache-2.0, net11.0; part of Styx until 2026-12-16 | nothing here uses them directly: Styx references the first, `WWCP_CoreData` the second |
| `libs/TOTP.NET` | Time-based one-time passwords, Apache-2.0, net11.0; part of Hermod until 2026-12-28 | nothing here uses it directly: Hermod references it |
| `libs/Hermod` | Networking stack, Apache-2.0, net11.0 | `Hermod/HTTP1/WebSocket/` (client + server), `Hermod/DNS/` (client + server, multicast capable, SRV/PTR/TXT), `Hermod/TLS/`, `Hermod/PKI/`, `Hermod/Logging/` |
| `libs/ship-go` | SHIP 1.0.1 reference (Go, enbility) | `model/model.go` (SHIP messages), `ship/` (state machines `hs_init.go`, `hs_hello.go`, `hs_prot.go`, `hs_pin.go`, `hs_access.go`, timers in `ship/types.go`), `mdns/mdns.go` (TXT records), `cert/cert.go` (TLS/SKI), `hub/` (double connections, pairing), `ws/` (framing), `docs/SPEC_COMPLIANCE.md`, `ARCHITECTURE.md`, `examples/` |
| `libs/spine-go` | SPINE 1.3.0 reference (Go, enbility) | `model/` (~26k lines of data model including `datagram.go`, `commandframe.go`, `commondatatypes.go`, `PRIMARYKEY_TAG_GUIDELINES.md`, `UPDATE_SYSTEM_GUIDE.md`), `spine/` (DeviceLocal/Remote, NodeManagement, subscription/binding/heartbeat managers, `send.go`), `spine/testdata/` + `integration_tests/testdata/` (golden JSON!) |
| `libs/eebus-go` | Use case layer + service (Go, enbility) | `service/` (assembly of SHIP + SPINE), `api/configuration.go`, `usecases/` (`cs/lpc`, `cs/lpp`, `eg/lpc`, `eg/lpp`, `cem/opev`, `cem/oscev`, `cem/evcc`, `cem/evcem`, `cem/evsecc`, `cem/evsoc`, `cem/cevc`, `cem/ohpcf`, `cem/vabd`, `cem/vapd`, `ma/mpc`, `ma/mgcp`, `ma/mdt`, `mu/mpc`, `gcp/mgcp`, `usecase/usecase.go` = UseCaseBase), `features/` (client and server feature helpers), `examples/` (`hems`, `evse`, `controlbox`, `ced`, `heatpump`, `remote`) |
| `libs/evcc-eebus-go` | The fork of `libs/eebus-go` which evcc maintains (Go, evcc-io, since 2026-12-29 here): ahead of enbility in the use cases, with its own forks of ship-go and spine-go as Go modules. Its README calls it a permanent replacement; evcc itself had not switched to it by that day | `examples/controlbox` as a second peer; its default branch is `rollup` |
| `libs/devices` | **Recorded answers of real devices** (MIT): `NodeManagementDetailedDiscoveryData` + `NodeManagementUseCaseData` of series devices (Elli, EVCC, Kostal, Porsche PMCC, SMA, Spelsberg, Vaillant, Viessmann) | per device `device.json`, `discovery-data.json`, `usecase-data.json`; `schema/` (JSON schemas), `devices.json`/`usecases.json` (aggregates). **Windows note:** `vaillant/arotherm-vwl-75:6a/` contains a colon → cannot be checked out; the content is readable via `git -C libs/devices show "HEAD:vaillant/arotherm-vwl-75:6a/discovery-data.json"` (which is why the submodule is set to `ignore = dirty`) |
| `libs/devices-app` | GUI test tool (Go + Vue 3, MIT): pairing through a web UI, shows the SPINE data, use cases and features of the communication partner | `main.go` (HTTP :7050, EEBUS :4815, automatic certificates); an ideal **manual peer** for our server |
| `libs/WWCP_EEBUS` | **Target repository of the stack** (C#, Apache-2.0, net11.0), namespace `cloud.charging.open.protocols.EEBUS.SHIP/.SPINE` | `WWCP_EEBUS_SHIP/` (SHIP messages as TryParse/ToJSON types, `PredefinedStrings/`, OCPP-like `EEBUSAdapter/`, `WebSocket/SHIPWebSocketClient/-Server.cs`, `AEEBUSNode.cs`), `WWCP_EEBUS_SPINE/` (only `Version.cs` — empty), both `*_Tests/` are placeholders. **Note:** the csproj expects `WWCP_Core` siblings — parked in WP-W0, resolved in WP-W1, where they became submodules |
| `libs/WWCP_Core` | **WWCP core + overlay networking** (C#, Apache-2.0), the foundation `WWCP_EEBUS_Adapter` bridges onto (→ WP-W1) | `WWCP_Core/` (roaming network, charging station operator, EVSE, charging sessions), `WWCP_CoreData/`, `WWCP_OverlayNetworking/` (`AOverlayNetworkingNode`, `Reachability`, the JSON/binary request and response messages, `IWebSocketClient`/`IWebSocketServer`). `WWCP_HTTPAPI`/`WWCP_WebAPI`/`WWCP_Node` are **not** in the adapter's dependency chain, which is what keeps its Node/npm/TypeScript build steps out of our builds |
| `libs/WWCP_POI` | **Points of interest / e-mobility identifiers** (C#, Apache-2.0), reached by `WWCP_Core` itself (→ WP-W1) | `WWCP_POI2/` is the one project in the chain: `EMobilityAccount_Id`, `RoamingNetwork_Id`, the transparency software types. Without it `WWCP_Core` does not compile — which is what an earlier attempt's 3168 errors had been about |

### 1.2 Specifications — **available locally below `docs/specs/`!**

> `docs/specs/` is working material (EEBUS download license) and is **not committed**
> (`.gitignore`). Every agent working here can and should look into it directly.

Structure: five category folders (`E-Mobility/`, `Grid/`, `HVAC/`, `Inverter/`, `SHIP SPINE/`),
each containing `Technical Specifications/`, partly `Implementation Guides/` and
`Test Specifications/`. All ZIP archives are **extracted locally** (folder of the same name
next to the archive; extract again after a fresh checkout).

| Path (below `docs/specs/`) | Content |
|---|---|
| `SHIP SPINE/Technical Specifications/EEBus_SHIP_TS_Specification_v1.0.1-1/EEBus_SHIP_TS_Specification_v1.0.1/` | **SHIP TS 1.0.1** (96 pages, PDF + `EEBus_SHIP_TS_TransferProtocol.xsd`). Chapters: 5 registration, 6 reconnection, 7 discovery (7.3 mDNS/TXT), 8 TCP, 9 TLS (9.1 cipher suites, **9.2 maximum fragment length**), 10 WebSocket (10.2 sub protocol), **11 JSON format (11.4/11.5 = the normative EEBUS JSON rules)**, 12 key management (12.2 SKI, 12.5 PIN, 12.6 QR code), 13 data exchange (13.4 the SME state machines), 14 well-known `protocolId`. **The interoperability target version.** |
| `SHIP SPINE/Technical Specifications/EEBus_SHIP_TS_Specification_v1.1.0_public/EEBus_SHIP_TS_Specification_v1.1.0_public/` | **SHIP TS 1.1.0** (122 pages, PDF + XSD). Same chapter structure, new among others: 7.4 re-discovery recommendations, 9.7 TLS ECC extension, **9.8 TLS probing**, 12.6 SHIP commissioning tool, 6.1 key changes. Delta review task in WP01/WP04; the implementation target remains 1.0.1 |
| `SHIP SPINE/Technical Specifications/EEBus_SPINE_V1.3.0/EEBus_SPINE_V1.3.0_Final_hp/` | **SPINE 1.3.0 FINAL**: `Documentation/` (introduction, protocol specification, resource specification), `XSDs/` (**76 XSDs — the primary source for the model generation in WP06**, namespace `http://docs.eebus.org/spine/xsd/v1`), `ExampleXMLs/RestrictedFunctionExchange/` (30 official partial update datagrams → fixtures for WP06/07) |
| `SHIP SPINE/Technical Specifications/EEBUS_TS_ShipRequirementsForInstallationProcess_V1.1.0.pdf` + `EEBus_SHIP_Pairing_Service_TS_Specification_V1.0.0.pdf` | Installation process **v1.1.0** + **SHIP pairing service** — the basis of WP14 |
| `SHIP SPINE/Test Specifications/` | **The official protocol test specifications** (each a PDF + a parameter sheet XLSX): `EEBus_SHIP_TestSpecification_V1.0.0` (test cases `TC_SHIP_*`: MDNS, CONN, ROLE, SEC, MSG, CMI, HELLO, PROT, PIN, TERM, AM, AMDATA — with a requirement ↔ test case mapping), `EEBus_SPINE_TestSpecification_V1.0.0` (`TC_SPINE_*`: COMP, DATA, FC, DDISC, BIND, SUBS, ENTITY, RTS, RTC), `EEBus_SHIP_Pairing_Service_TestSpec_V1.0.0`. **The foundation of WP11!** |
| `SHIP SPINE/Implementation Guides/EEBus_UC_IG_GeneralGuidelines_V1.0.0.pdf` | **Cross-cutting rules (13 pages) — required reading for WP07/WP08!** Defines "client actor"/"server actor", the handling of secondary functions (**heartbeats**), several energy management devices in one setup, the obligation to provide use case specific mandatory data, **subscriptions take precedence over polling + redundant polling is prohibited**, the definition of "relevant" features, binding partner clarifications. Partly replaces the missing `UseCaseBaseSpecification` in content (but is *not* identical to it) (+ copies of the LPC/LPP implementation guides) |
| `Grid/Technical Specifications/` | **LPC V1.0.0**, **LPP V1.0.0**, **MGCP V1.0.0**, **MPC V1.0.0** (public) as well as **new grid use cases: PowerDemandForecast V1.0.0, PowerEnvelope V1.0.0, TimeOfUseTariff V1.0.0** |
| `Grid/Implementation Guides/` | **IG LPC V1.1.0**, IG LPP V1.0.0 — practical guides (§14a!) for WP09/1 and `sim lpc-chain` |
| `Grid/Test Specifications/` | **The use case high level test specifications V1.0.2** for LPC, LPP, MGCP, MPC (each a PDF + a parameter sheet XLSX) — the use case part of the WP11 catalog |
| `E-Mobility/Technical Specifications/` | The eight EV use case specifications: OPEV V1.0.1b, OSCEV V1.0.1b, CEVC V1.0.1, EVCC V1.0.1, EVSECC V1.0.1, EVCEM V1.0.1, EVSOC V1.0.0 RC1, **EVCS V1.0.1** (not in eebus-go, see § 2.3) |
| `HVAC/Technical Specifications/` | OHPCF V1.0.0, IncentiveTableBasedPowerConsumptionManagement V1.0.0, **NodeIdentification V1.0.0**, VisualizationOfHeatingAreaName V1.0.0 + the archives `EEBUS_HVAC_SystemFunction_UseCases` / `…_Temperature_UseCases` (each a complete use case family) |
| `Inverter/Technical Specifications/` | ControlOfBattery V1.0.0, MonitoringOfBattery V1.0.0, MonitoringOfInverter V1.0.0, MonitoringOfPVString V1.0.0 RC4, VABD V1.0.0 RC1, VAPD V1.0.0 RC1 |

Still missing (nice to have): `EEBus_UC_TS_UseCaseBaseSpecification.pdf` — referenced in
chapter 1.1.1 ("EEBUS documents", tag `[UseCaseBaseSpecification]`) of exactly **9** of the
local PDFs: the seven e-mobility specifications OPEV, OSCEV, CEVC, EVCC, EVSECC, EVCEM, EVCS
as well as VABD/VAPD (inverter, RC1). It is **not** referenced by the grid family (LPC/MPC:
only the SPINE protocol and resource specification + SHIP 1.0.1), by EVSOC RC1 (which still
references SHIP 1.0.0!) and by HVAC — there the generic use case rules sit directly in
chapter 2.4. Also still missing — if they exist at all — the high level test specifications of
the e-mobility family.

Conflict rule: where a PDF or XSD contradicts the Go reference, the Go behaviour decides for
**wire compatibility** (it is proven in certification), the specification decides for the
**conformance tests** — such cases are documented as findings in `docs/spec-deviations.md`
(modelled after `libs/ship-go/docs/SPEC_COMPLIANCE.md`).

### 1.3 The EEBUS ecosystem (research result, as of July 2026)

| Project | Language | Scope | Value for us |
|---|---|---|---|
| [enbility/ship-go](https://github.com/enbility/ship-go) + [spine-go](https://github.com/enbility/spine-go) + [eebus-go](https://github.com/enbility/eebus-go) | Go | complete, in production (EVCC) | reference + primary interoperability peer |
| [evcc-io/evcc](https://github.com/evcc-io/evcc) | Go | HEMS product using eebus-go; §14a EnWG via LPC/MPC, EEBUS wallboxes (among others Porsche PMCC, Elli) | a realistic end-to-end interoperability peer |
| [digitaltwinconsortium/EEBUS.Net](https://github.com/digitaltwinconsortium/EEBUS.Net) | C#/.NET 6 | SHIP complete, SPINE started; MIT | a second independent SHIP peer; a source of ideas for C# idioms (but ASP.NET based, a different architecture) |
| [NIBEGroup/openeebus](https://github.com/NIBEGroup/openeebus) | C | SHIP + SPINE (heat pump manufacturer) | an optional third interoperability peer |
| [LMF-DHBW/go_eebus](https://github.com/LMF-DHBW/go_eebus) | Go | an older framework | historical only |
| [openmuc/jeebus.spine](https://github.com/openmuc/jeebus.spine), [arasgungore/EEBUS-in-Java](https://github.com/arasgungore/EEBUS-in-Java) | Java | SPINE respectively SHIP + SPINE, older | comparison material |
| [OpenChargingCloud/WWCP_EEBUS](https://github.com/OpenChargingCloud/WWCP_EEBUS) | C# | an early skeleton (SHIP messages, an OCPP-like adapter; SPINE empty) | **the target repository of the stack** (§ 0 two repository model, WP-W0 refactoring); included as `libs/WWCP_EEBUS` |
| KEO Connectivity, [EEBUS Tester](https://eebustester.com/) | commercial | certified stack / the official test tool | the certification target; mind the KEO peculiarities (see risks) |

---

## 2. Protocol digest (distilled from the analysis)

> This section summarises what the agents need to know, with pointers to the authoritative
> files within the submodules. **When in doubt: read the Go source.**

### 2.1 SHIP (Smart Home IP) 1.0.1

**Transport:** WebSocket over TLS (`wss://`), **sub protocol `ship`** (SHIP 10.2), the path
taken from the mDNS TXT record (`path`, by default `/ship/`), the usual port 4712 (freely
choosable). **Binary frames**; every SHIP message is **one prefix byte (message type) +
JSON (UTF-8)**:

| Byte | Type | Content |
|---|---|---|
| `0` | `init` | exactly `[0x00, 0x00]` (value 0) |
| `1` | `control` | handshake messages (`connectionHello`, `messageProtocolHandshake[Error]`, `connectionPinState/-Input/-Error`, `accessMethodsRequest`, `accessMethods`) |
| `2` | `data` | `{"data":{"header":{"protocolId":"ee1.0"},"payload":<SPINE datagram>}}` |
| `3` | `end` | `{"connectionClose":{"phase":"announce"\|"confirm","maxTime":…,"reason":…}}` |

ship-go limits incoming messages to 100 KiB (`ws/types.go`) — a sensible hardening, adopted.

**"EEBUS JSON"** (normative: SHIP TS **chapter 11**, "Message Representation Using JSON Text
Format", 11.4/11.5 XML↔JSON transformation): every JSON object is encoded on the wire as an
**ordered array of single property objects** (an inheritance from XML; the order is
significant!):

```json
// ordinary JSON:
{"messageProtocolHandshake":{"handshakeType":"announceMax","version":{"major":1,"minor":0},"formats":{"format":["JSON-UTF8"]}}}
// EEBUS JSON (as it goes on the wire, after the type byte):
[{"messageProtocolHandshake":[{"handshakeType":"announceMax"},{"version":[{"major":1},{"minor":0}]},{"formats":[{"format":["JSON-UTF8"]}]}]}]
```

ship-go implements the reverse transformation naively with string replacements
(`ship/helper.go`) — **we build it structurally** (JObject ↔ EEBUS form, order preserving,
with the special case `[]`→`{}`) and tolerantly (known device quirks: the PMCC appends `0x00`
bytes; see `JsonFromEEBUSJson`).

**Discovery (SHIP 5/7):** mDNS/DNS-SD, service type **`_ship._tcp`**, TXT records (SHIP 7.3.2):
`txtvers=1`, `path=/ship/`, `id=<unique identifier>`, `ski=<hex>`, `brand=`, `model=`, `type=`,
`register=true|false` (the auto accept signal), optionally `serial=`, `cat=` (installation
process specification).

**TLS (SHIP 9):** TLS >= 1.2, self-signed **ECDSA P-256** certificates with a
**subject key identifier** extension; mutual certificates are mandatory (a client certificate
is required). Cipher suites: `TLS_ECDHE_ECDSA_WITH_AES_128_CBC_SHA256` (required),
`TLS_ECDHE_ECDSA_WITH_AES_128_GCM_SHA256` (optional). The identity is the **SKI** (40
hexadecimal characters, extracted from the certificate and normalised, presented in groups of
four). Trust means: the user confirmed the SKI (pairing), or auto accept is on.
Reference: `libs/ship-go/cert/cert.go`, `hub/hub_connections_cert*`.

**Connection setup (SHIP 13.4), states in `libs/ship-go/model/types.go`:**

1. **CMI** (13.4.3): both sides send `init` (`[0,0]`); timeout **10 s** (`cmiTimeout`).
   The client sends immediately, the server waits, validates, and answers.
2. **SME hello** (13.4.4.1): `connectionHello` with `phase` ∈ `ready|pending|aborted`,
   `waiting` (ms), `prolongationRequest`. Trust logic: if the peer is already trusted → `ready`,
   otherwise `pending` and waiting for the user's approval, with the prolongation mechanism.
   Timers (from `ship/types.go`): `tHelloInit` **60 s**, `tHelloInc` **60 s**,
   `tHelloProlongThrInc` **30 s**, `tHelloProlongMin` **1 s**, `tHelloProlongWaitingGap` **15 s**,
   `tAbortDelay` **1 s**. The complete state machine: `ship/hs_hello.go` (with the client and
   server tests next to it).
3. **Protocol handshake** (13.4.4.2): the client sends `announceMax` with
   `version {major:1,minor:0}` and `formats:["JSON-UTF8"]` → the server answers `select`
   (JSON-UTF8) → the client confirms (an echo). Errors → `messageProtocolHandshakeError`
   (`error`: 1 = timeout, 2 = unexpected message, 3 = selection mismatch). UTF-16 is optional
   and — like in ship-go — **not** supported.
4. **PIN** (13.4.5): `connectionPinState` with `pinState` ∈ `required|optional|pinOk|none`.
   Like ship-go: implement **only `none`**; a `required` from the other side aborts the
   connection (document this).
5. **Access methods** (13.4.6): `accessMethodsRequest` → `accessMethods {id, dnsSd_mDns?, dns{uri}?}`.
   The `id` serves among other things to detect duplicates.
6. **Data exchange** (13.4.7): SPINE datagrams within `data` messages.
7. **Close**: `connectionClose` `announce` (optionally with `maxTime`) → `confirm`, then the
   WebSocket close.

**Double connections (SHIP 12.2.2):** if both sides connect at the same time, exactly one
connection wins, decided by comparing the SKI values: the side with the bigger SKI keeps the
**most recent** one, the other side waits up to 3 seconds for that. ship-go had a rule of its own
until 0.7.0 ("the connection initiated by the higher SKI is kept"), and so had we; see C1 in
`docs/spec-deviations.md`.

**Reconnection:** chapter 6 names it but, according to ship-go, gives no algorithm (not checked, as
`docs/specs` was not at hand). ship-go waits longer with every attempt which fails, and a random
time each (1st / 2nd / 3rd+ attempt: 0–3 s / 3–10 s / 10–20 s). `SHIPReconnector` does the same, for
the partners it is told to: `SHIPWebSocketEndpoint.Reconnector.KeepConnectedTo(...)`. A connection
opened by `ConnectToAsync` alone stays a single attempt. A partner which vanishes without a word is
only noticed after about 90 seconds of silence, by the pings of Hermod (read in its code, not tested).

**SHIP pairing service** (an optional extension, the "installation process"): QR code payload,
HMAC-SHA256 keyring, the `register` flag, the 15 minute AddCu replacement logic —
`libs/ship-go/ARCHITECTURE_SHIPPAIRING.md`, `api/shippairing.go`. A separate, later work package.

### 2.2 SPINE 1.3.0

**Datagram** (`libs/spine-go/model/datagram.go`):

```
datagram
├── header: specificationVersion (e.g. "1.3.0"), addressSource/addressDestination
│           {device: string, entity: uint[], feature: uint}, addressOriginator?,
│           msgCounter (monotonic per device), msgCounterReference (for reply/result/notify
│           on a request), cmdClassifier ∈ read|reply|notify|write|call|result,
│           ackRequest?, timestamp?
└── payload.cmd[]: one function payload per cmd (a choice out of ~100 functions)
                   + optional filter[] (partial reads/writes: cmdControl partial|delete,
                   *ListDataSelectors, *DataElements) + optional function
```

**Device model:** `Device` → `Entity[]` (the address is an index path, entity 0 is
`DeviceInformation`) → `Feature[]` (role `client|server|special`). **NodeManagement** is
entity 0 / feature 0, with the functions `nodeManagementDetailedDiscoveryData`,
`…SubscriptionRequestCall/DeleteCall/Data`, `…BindingRequestCall/DeleteCall/Data`,
`…UseCaseData`, `…DestinationListData`.
The feature types (33) and entity types (including `EV`, `EVSE`, `CEM`, `GridGuard`,
`ControllableSystem`, `GridConnectionPointOfPremises`, …):
`libs/spine-go/model/commondatatypes.go` (around line 620).

**Communication rules:**

* `read` → `reply`; `write` (requires a **binding**) → optionally `result` (with `ackRequest`);
  changes → `notify` to the **subscribers**; `call` for the RPC-like functions
  (subscriptions and bindings).
* `result` datagrams (`resultData` with `errorNumber`, 0 = ok) reference the request via
  `msgCounterReference`.
* **Partial updates** are the trickiest part: selectors and elements per function; the read and
  write logic and the merge semantics are documented in
  `libs/spine-go/model/UPDATE_SYSTEM_GUIDE.md` and `PRIMARYKEY_TAG_GUIDELINES.md` — required
  reading for WP06/WP07.
* **Heartbeat:** `deviceDiagnosisHeartbeatData` (timeout as an ISO 8601 duration, counter,
  timestamp), sent to the subscribers; the default check window of eebus-go is 2 minutes
  (`IsHeartbeatWithinDuration`).
* **Use case announcement:** `nodeManagementUseCaseData` with `useCaseInformation[]`
  (actor + useCaseSupport[]: name, version, available, scenarioSupport[], documentSubRevision).

**Golden files:** `libs/spine-go/spine/testdata/*.json` (node management discovery,
subscriptions, destination list) and `libs/spine-go/integration_tests/testdata/*.json`
(electrical connection, measurement, partial notifies) — in ordinary JSON; the EEBUS JSON
transformation happens on the SHIP level only. These files are used one to one as fixtures of
our serialisation tests.
**In addition `libs/devices`:** real `discovery-data.json`/`usecase-data.json` files of series
devices (Porsche PMCC, Elli, SMA, Kostal, Vaillant, Viessmann, …) — mandatory fixtures for
parser robustness (among other things older `specificationVersion` 1.1.x/1.2.x!) and the basis
of the device replay mode (§ 5).

### 2.3 The use case layer (eebus-go)

`usecases/usecase/usecase.go` (**UseCaseBase**) encapsulates the actor (`UseCaseActorType`),
the use case name, version and sub revision, the scenarios (number, mandatory, the server
features required at the other side), the valid remote actor and entity types, and the event
callback; it registers the use case within `useCaseData`, checks the compatibility when a
remote entity appears, and raises events.

Relevant for e-mobility (actor → package in eebus-go):

| UC | Name (SPINE) | Actors (client ↔ server) | Scenarios (the core) |
|---|---|---|---|
| **LPC** | `limitationOfPowerConsumption` | EnergyGuard (`eg/lpc`) ↔ ControllableSystem (`cs/lpc`) | 1 power limit (LoadControl, obligation, W), 2 failsafe values (DeviceConfiguration: `failsafeConsumptionActivePowerLimit`, `failsafeDurationMinimum`), 3 heartbeat (DeviceDiagnosis), 4 constraints (`ElectricalConnectionCharacteristic` → `ConsumptionNominalMax`) — the basis of §14a EnWG |
| **LPP** | `limitationOfPowerProduction` | EnergyGuard ↔ ControllableSystem | the mirror image for production (PV and storage, §9 EEG) |
| **MPC** | `monitoringOfPowerConsumption` | MonitoringAppliance (`ma/mpc`) ↔ MonitoredUnit (`mu/mpc`) | 1 active power (mandatory), 2 energy, 3 current per phase, 4 voltage, 5 frequency (Measurement + ElectricalConnection) |
| **MGCP** | `monitoringOfGridConnectionPoint` | MonitoringAppliance ↔ GridConnectionPoint (`gcp/mgcp`, `ma/mgcp`) | the grid connection point: consumption and feed-in, energy, current/voltage/frequency + the PV curtailment factor |
| **OPEV** | `overloadProtectionByEvChargingCurrentCurtailment` (v1.0.1b) | per the specification: **Energy Guard** ↔ EV (eebus-go announces the client actor as "CEM" — cover both in the catalog!); only one Energy Guard per EV | 1 "Energy Guard curtails charging current of EV" (LoadControl obligation per phase, A; minimum and maximum from `ElectricalConnectionPermittedValueSet`), 2 "EV checks Energy Guard availability" (heartbeat), 3 "Energy Guard sends error state" (`deviceDiagnosisStateData`). **Latency budgets:** submeter/EG <= 2 s, EG→EV <= 1 s, EV <= 2 s (specification chapter 2.1) — timing assertions for conformance and the simulations |
| **OSCEV** | `optimizationOfSelfConsumptionDuringEvCharging` | CEM (`cem/oscev`) ↔ EV | current **recommendations** (LoadControl category `recommendation`) for charging from PV surplus |
| **EVCC** | `evCommissioningAndConfiguration` | CEM (`cem/evcc`) ↔ EV | identification, communication standard (ISO 15118 / IEC 61851), asymmetric charging, manufacturer data, sleep/standby |
| **EVSECC** | `evseCommissioningAndConfiguration` | CEM (`cem/evsecc`) ↔ EVSE | manufacturer data, operating state and failures (DeviceDiagnosis) |
| **EVCEM** | `measurementOfElectricityDuringEvCharging` | CEM (`cem/evcem`) ↔ EV | current, power and energy per phase while charging |
| **EVSOC** | `evStateOfCharge` | CEM (`cem/evsoc`) ↔ EV | state of charge (Measurement) |
| **CEVC** | `coordinatedEvCharging` | CEM (`cem/cevc`) ↔ EV | charging planning: `TimeSeries` (constraints and plan), `IncentiveTable` (tariffs and incentives) |
| **EVCS** | `evChargingSummary` (v1.0.1) | **Energy Broker** → EVSE (+ EV via EVCC/EVCEM) | scenario 1: "Energy Broker sends Charging Session Summary to EVSE" (billing and session data, the Bill feature). **Not in eebus-go** → implemented purely from the specification (`docs/specs/E-Mobility/Technical Specifications/EEBus_UC_TS_EVChargingSummary_V1.0.1.pdf`); low priority, but a unique selling point |

A memory aid for feature reuse: **LoadControl** (LPC/LPP/OPEV/OSCEV),
**Measurement + ElectricalConnection** (MPC/MGCP/EVCEM/EVSOC/VABD/VAPD),
**DeviceConfiguration** (LPC failsafe, EVCC), **DeviceDiagnosis** (heartbeat and state
everywhere), **TimeSeries + IncentiveTable** (CEVC), **Identification** (EVCC).

---

## 3. Target architecture (C#)

### 3.1 Projects and namespaces (the two repository model)

**Stack → `libs/WWCP_EEBUS`** (commit there; namespaces as they already are,
`cloud.charging.open.protocols.EEBUS.SHIP` / `.SPINE`, newly `.UseCases`):

```
WWCP_EEBUS/
├── WWCP_EEBUS_SHIP/               # SHIP: messages, EEBUSJSON, state machines, mDNS, PKI, SHIPNode
├── WWCP_EEBUS_SHIP_Tests/         # NUnit (placeholders today → WP01/02/03/04/05)
├── WWCP_EEBUS_SPINE/              # SPINE: model (XSD generated), core, node management
├── WWCP_EEBUS_SPINE_Tests/        # NUnit (+ golden files from spine-go and the example XMLs)
├── WWCP_EEBUS_UseCases/           # NEW: UseCaseBase + LPC/LPP/MPC/MGCP/OPEV/… (+ _Tests)
├── WWCP_EEBUS_Adapter/            # NEW (later): the bridge to WWCP_Core/OverlayNetworking
└── WWCP_EEBUS.sln
```

**Test bench → this repository** (references the stack projects through the submodule path):

```
EEBUSConformanceTests/
├── libs/                          # submodules (including WWCP_EEBUS!)
├── EEBUSSimulations/              # the simulation library (§ 5)
├── Apps/EEBUSCLI/                 # the console runner (sim …, conformance …; Styx.CLI)
├── Tests/
│   ├── EEBUSConformance_Tests/    # the conformance catalog (against a configurable target device)
│   └── EEBUSInterop_Tests/        # orchestrates Go and .NET peers as processes
├── docs/                          # specs/ (not committed), notes, ADRs, reports/
├── EEBUSConformanceTests.sln
├── WORKPLAN.md
└── redo.sh
```

* The csproj style follows `libs/Hermod/Hermod/Hermod.csproj` exactly: `net11.0`,
  `ImplicitUsings`, `Nullable`, `RootNamespace`/`AssemblyName` set; references as
  `ProjectReference` to Styx and Hermod. Keep the package references minimal
  (Newtonsoft.Json and BouncyCastle arrive through Hermod).
* Tests: `NUnit` 5, `NUnit3TestAdapter`, `Microsoft.NET.Test.Sdk`,
  `Microsoft.Extensions.TimeProvider.Testing` (FakeTimeProvider).
* **License (decided 2026-07-26):** Apache-2.0, the file header template is
  `libs/WWCP_EEBUS/WWCP_EEBUS_SHIP/Messages/ASHIPMessage.cs`
  ("Copyright (c) 2014-… GraphDefined GmbH … This file is part of WWCP EEBUS").
  New files in this repository use the same header (with the project name adjusted).

### 3.2 Layers and core abstractions

```
┌────────────────────────────────────────────────────────────────┐
│ Simulations / EEBUSCLI / conformance tests                     │
├────────────────────────────────────────────────────────────────┤
│ EEBUS.UseCases   UseCaseBase, LPC/LPP/MPC/MGCP/OPEV/OSCEV/…    │
│                  + reusable feature helpers                    │
├────────────────────────────────────────────────────────────────┤
│ EEBUS.SPINE      SPINEDevice (local/remote), entity, feature,  │
│                  node management, subscription/binding/        │
│                  heartbeat managers, sender, data model        │
├────────────────────────────────────────────────────────────────┤
│ EEBUS.SHIP       SHIPNode (hub), SHIPConnection (state machine),│
│                  EEBUSJSON, mDNS discovery and announcement,    │
│                  certificates/SKI, trust store/pairing         │
├────────────────────────────────────────────────────────────────┤
│ Hermod           WebSocketClient/AWebSocketServer, DNS, TLS    │
│ Styx             Illias helpers, CLI                           │
└────────────────────────────────────────────────────────────────┘
```

Important interfaces (mirroring the ship-go and spine-go APIs, adapted to C# idioms):

* `ISHIPNode` (≈ the ship-go `HubInterface`): `StartAsync/ShutdownAsync`,
  `RegisterRemoteService`, `SetAutoAccept`, `CancelPairing`, `DisconnectService`, events
  (`OnRemoteServiceConnected/-Disconnected`, `OnVisibleServicesUpdated`,
  `OnPairingDetailUpdate`, the `AllowWaitingForTrust` callback). **Important:** remote services
  must be registrable **without mDNS** as well, by an explicit `ws(s)://host:port/path` address
  (for CI and conformance test rigs!).
* `ISHIPConnectionDataReader/-Writer` — the handover point between SHIP and SPINE (raw SPINE
  payloads).
* `ISPINEDeviceLocal/-Remote`, `IEntityLocal/-Remote`, `IFeatureLocal/-Remote`, `ISender`,
  `IEventBus` (≈ the spine-go `api/`).
* `IUseCase`, `UseCaseBase` (≈ the eebus-go `usecases/usecase`).
* **Every** time dependent component receives a `TimeProvider` through its constructor (see § 9).

### 3.3 JSON strategy

* **Newtonsoft.Json** (the house standard of Hermod; `JObject`/`JProperty` preserve the
  insertion order — a precondition for EEBUS JSON).
* SPINE model: C# classes with `JsonProperty(..., NullValueHandling.Ignore)` attributes (field
  names exactly like the Go `json:` tags), plus a few custom converters: ISO 8601 durations
  (`DurationType` ↔ `TimeSpan`), `AbsoluteOrRelativeTimeType`, hex binary, and the numeric
  `ScaledNumberType`.
* The **EEBUSJSON** class within `EEBUS.SHIP`: a structural, lossless conversion between
  ordinary JSON and the EEBUS array form (recursive; the `{}`↔`[]` special case; trimming
  `0x00` bytes when reading). Property based tests: a roundtrip over all golden files.
* The public envelope types (SHIP messages, the SPINE datagram) additionally follow the
  GraphDefined style with `TryParse(JObject, out T, out String? errorResponse)` / `ToJSON()`.

---

## 4. Work packages

> Effort: S (<= half a day for an agent), M (~1 day), L (several days), XL (more than a week,
> or to be split). Every work package ends with: green tests (`dotnet test`), no warnings, a
> short piece of documentation in `docs/`.
> **WP01–WP09 deliver into `libs/WWCP_EEBUS`** (submodule commits, pushed after approval),
> WP00 and WP10–WP13 into this repository.

### WP-W0 — refactoring WWCP_EEBUS *(M; first, together with WP00)* ✅ **done**

> **Result:** the branch `wp-w0-refactoring` within the submodule, everything staged (the
> commit is waiting for Achim's GPG signature). `dotnet build WWCP_EEBUS.sln` is green without
> warnings in our own sources, `dotnet test` is green: 11 SHIP + 1 SPINE + 1 use case test.
> Implemented in addition to the table below: `generated.cs` deleted (it carried a wrong AGPL
> header from WWCP_ChargingStation; the PIN types it contained arrive properly in WP01), the
> `Version` classes decoupled (before, SHIP and SPINE declared the **same** class
> `EEBUS.Version` → a conflict as soon as both are referenced), and two nullability analysis
> errors after removing CustomData fixed.

An inventory of `libs/WWCP_EEBUS` (2026-07-26) and the refactoring tasks:

| Existing code | Assessment → action |
|---|---|
| `WWCP_EEBUS_SHIP/DataStructures/` (Complex, Enums, `PredefinedStrings/` such as `SHIP_Id`, `ConnectionHelloPhase`) | **Keep and extend** — the PredefinedStrings style (extensible string types instead of C# enums) matches the XSD pattern `EnumExtendType` exactly (§ WP06). Add the missing types: `ConnectionPinState/-Input/-Error`, `AccessMethodsRequest`, the waiting/prolongation fields per WP01 |
| `Messages/ASHIPMessage.cs` + the control/data/close messages | **Keep, but:** remove `CustomData` — an OCPP concept; SHIP messages have a fixed schema (only `ShipData` has an `extension`), and wire fidelity is mandatory for conformance. Keep the TryParse/ToJSON pattern |
| `EEBUSAdapter/` (IN/OUT/FORWARD), `AEEBUSNode.cs`, `IEEBUSNetworkingNode.cs` | **Move out** into `WWCP_EEBUS_Adapter/` (a new project, for now not part of the solution): it depends on `WWCP_Core`/`WWCP_OverlayNetworking`, which are not available here. To be revived once the core stands |
| `IOCPPWebSocketAdapterIN/OUT/FORWARD.cs`, `generated.cs` | **Delete** (leftovers copied from OCPP), or inspect and delete |
| `WebSocket/SHIPWebSocketClient/-Server.cs` | **Rebuild** on a plain Hermod foundation (sub protocol `ship`, TLS and client certificates from WP02); the state machine is attached in WP04/05 |
| `WWCP_EEBUS_SHIP.csproj` | **Remove** the `WWCP_Core` and `WWCP_OverlayNetworking` references; Styx and Hermod only (the paths `..\..\Styx\…`, `..\..\Hermod\…` already work within the `libs/WWCP_EEBUS` layout) |
| `WWCP_EEBUS_SPINE/` (empty), `*_Tests/` (the placeholder `Class1.cs`) | Set up the projects per § 3.1 (NUnit packages, first smoke tests); **create** `WWCP_EEBUS_UseCases(+_Tests)`; create `WWCP_EEBUS.sln` |

* **Architectural decision (default A, to be confirmed by Achim):**
  (A) the SHIP/SPINE/UseCases core **standalone** (Styx and Hermod only), with the WWCP
  integration as a separate adapter project later ↔ (B) keep the OverlayNetworking foundation
  and carry `WWCP_Core` along as another submodule. The plan assumes **A**.
  *(A was chosen and held through WP01–WP09. **WP-W1 moved to B for the adapter alone:**
  `WWCP_Core` and `WWCP_POI` are submodules, the core itself still depends on neither.)*
* **Acceptance:** `dotnet build WWCP_EEBUS.sln` green **inside this repository** (with only
  `libs/Styx` and `libs/Hermod` as neighbours); both test projects run; the commit within the
  submodule is prepared and pushed after Achim's approval.

### WP-W1 — the adapter joins the solution *(M; after WP09)* ✅ **done**

> **Result:** `WWCP_EEBUS_Adapter` is part of `WWCP_EEBUS.sln` and builds — **0 errors** —
> on both CI legs of both repositories. `WWCP_Core` and `WWCP_POI` are submodules
> `libs/WWCP_Core` and `libs/WWCP_POI` and are checked out beside Hermod and Styx. The
> stack suite is unchanged and green (108 SPINE + 115 SHIP + 175 use case tests, 398 with
> `LocalNetwork` excluded).

This reverses the architectural decision of WP-W0. **Variant A** — core without
`WWCP_Core`, adapter parked — was the right call then and is recorded as such; what it
also did, and what nobody weighed at the time, was take this project out of every solution
and therefore out of reach of every compiler. It stayed there for the whole of WP01–WP09.
In that time it was edited exactly once, by a repository-wide `EEBus` → `EEBUS` rename, and
nothing noticed that the rename had covered only one side of a cross-repository property
name, because nothing could.

**The dependency chain turned out to be two repositories deep, not the open-ended tree it
looked like.** An earlier attempt had built `WWCP_Core` on its own, got 3168 errors, none
of them in the adapter, and concluded the chain was unknowable. Reading the
`ProjectReference` graph instead of building it gives the answer in full:

```
WWCP_EEBUS_Adapter
├─ Hermod, Styx, WWCP_EEBUS_SHIP            ← already here
├─ WWCP_Core/WWCP_Core          ← new ──┬── WWCP_POI/WWCP_POI2   ← new
│                                       └── WWCP_Core/WWCP_CoreData
└─ WWCP_Core/WWCP_OverlayNetworking ─────┘
```

`WWCP_POI2` is where `EMobilityAccount_Id`, `RoamingNetwork_Id` and the transparency
software types live, which is exactly what those 3168 errors were about. With it present
the count fell to 30, all of them inside the adapter. `WWCP_HTTPAPI`, `WWCP_WebAPI` and
`WWCP_Node` are **not** in the chain, which is worth knowing: they are what pulls in
`WWCP_Core`'s Node/npm/TypeScript build machinery, and none of it is triggered here.

**What the first compiler run found** — thirty errors in four families:

| Family | Errors | What it was |
|---|---|---|
| `IEEBUSWebSocketAdapter{IN,OUT,FORWARD}` | 9 | three interfaces the classes declare they implement, existing nowhere in any repository |
| `On*Delegate` | 11 | seven delegate types for the adapter's events, likewise nowhere |
| `EEBUS.Version` | 2 | WP-W0 gave each project its own `Version` class; the adapter still asked for the shared one |
| Hermod API drift | 8 | `ServerThread*Delegate` and `ConnectionIdBuilder` had moved namespace; `ProcessText/BinaryMessage` had changed shape |

Then, once those unblocked type checking, 34 more in three further families — which is the
normal shape of this work, not a setback: a file that cannot resolve its own types never
reaches the errors behind them.

| Family | What it was |
|---|---|
| `Reachability.EEBUSWebSocket{Client,Server}` | **the half-finished rename.** `WWCP_Core` spells these `EEBusWebSocketClient`/`EEBusWebSocketServer`. The July rename renamed the call sites here and could not reach the declarations, which live in another repository |
| the two `base(...)` calls | long **positional** argument lists into Hermod's `WebSocketServer`/`WebSocketClient`, both slid out of alignment — the client's by far enough to offer a `LogfileCreatorDelegate` to a parameter wanting `IEnumerable<SslApplicationProtocol>` |
| `HTTPResponse.Builder()` | the parameterless form is gone; a response is built from the request it answers |

**Decisions worth recording:**

* **Both `base(...)` lists are now named, not positional.** This is the actual fix for that
  family. A positional list slides silently whenever the constructor it calls changes
  shape, and what the compiler reports then — "argument 11 wants a `UInt32?`" — names
  neither the cause nor the remedy. A named argument whose parameter goes away is an error
  that says which one.
* **Four parameters were dropped** from `SHIPWebSocketServer`'s constructor, because the
  base has nowhere left to put them: the three `ServerThread*` ones (the delegate types
  still exist in `Hermod.TCP`, but a WebSocket server no longer runs a thread per
  connection) and `ConnectionTimeout`, whose job the `Receive`/`SendTimeout` pair now does.
  Nothing anywhere constructs these two classes, so this breaks no caller.
* **`ProcessBinaryMessage` returns `Task`, so it sends its own answer.** Hermod awaits it
  and discards the result; the former return value had no reader. The response now goes out
  on the connection, which is the idiom `SHIPWebSocketEndpoint` in the live SHIP project
  already follows.
* **Three delegate signatures are inferred and say so.** Four of the seven were read
  straight off their own invocation sites. The three on `EEBUSWebSocketAdapterFORWARD` have
  no invocation site — nothing raises them — so their shape was taken from the four that
  do, and `EEBUSAdapter/Delegates.cs` records that at the point of declaration rather than
  leaving a reader to assume it came from an upstream original.
* **`WWCP_Core` and `WWCP_POI` are drifted** by `upstream-drift.yml` alongside Styx, Hermod
  and WWCP_EEBUS. Without that they would rot exactly as Hermod did for fifteen nights.
* **The adapter is deliberately not pinned in the WWCP_EEBUS repository's own CI.** Like
  Hermod and Styx there, `WWCP_Core` and `WWCP_POI` are checked out at master, so a
  breaking change below turns that workflow red at once.

**Two defects were found and deliberately left warning rather than fixed:**

1. `AEEBUSNode.EEBUSWebSocketClients` / `.EEBUSWebSocketServers` **can only ever return
   nothing.** They filter lists of `OverlayWebSocketClient`/`OverlayWebSocketServer` for
   `SHIPWebSocketClient`/`SHIPWebSocketServer`, which descend from Hermod's
   `WebSocketClient`/`WebSocketServer` — unrelated hierarchies, so the filter matches
   nothing whatever is registered. The compiler states this precisely (CS0184, CA2021).
   This entry first named the fix as "let the SHIP client and server descend from
   `AOverlayWebSocketClient`/`AOverlayWebSocketServer`". That is wrong, and why it is
   wrong is → **WP-W2**: the two overlay base classes are built oppositely, and the two
   interfaces `Reachability` wants have no implementation anywhere, so the routing stays
   dead whatever the SHIP classes descend from. Nothing in the adapter was changed on the
   strength of the original claim.
2. Four crypto methods on `AEEBUSNode` **hide non-virtual base members** (CS0108) and return
   a hard-coded key. `new` would silence the warning by asserting the hiding is intended,
   and that is exactly what is unknown.

Neither is suppressed. Until somebody decides, the compiler repeating itself on every build
is the most reliable record of them there is. Two smaller things *were* fixed, both
verifiable: `HandleErrors` now `override`s the base methods it was shadowing (the base is
`virtual` and calls them itself, so the shadowing meant the node's handler was never
reached), and a `catch` on the incoming message path that swallowed every exception —
its only use of the variable was commented out — now logs.

* **Acceptance:** `dotnet build WWCP_EEBUS.sln` green with 0 errors; the stack suite
  unchanged; `EEBUSConformanceTests.sln` unchanged and green; all three workflows of this
  repository and both of WWCP_EEBUS check out the two new siblings.
* **Explicitly NOT in this work package:** any test against the adapter. It compiles. That
  is the entire claim, and the 24 events it declares and never raises — 48 `CS0067`
  warnings, their raise sites still sitting commented out — are the next thing a reader
  should expect to meet.
* **2026-11-19 — `SignaturePolicy` moved.** WWCP_Core `ba19994` (2026-11-10) dropped the
  copy of the signature classes in `WWCP.OverlayNetworking` in favour of the ones in
  WWCP_CoreData. The adapter had used the copy, and imports only `WWCP.OverlayNetworking`,
  so `AEEBUSNode.cs` and `EEBUSAdapter.cs` now alias that one type from
  `cloud.charging.open.protocols.WWCP`. Importing the whole namespace instead does not
  work: it has a `Request_Id` of its own, which collides with the overlay one the adapter
  means (`CS0104`).
* **2026-11-25 — `IIPAddress` gone.** Hermod `86b8b083` (2026-11-22) replaced the
  interface `IIPAddress` with a single value type `IPAddress`, IPv4 or IPv6. The one place
  the adapter named it, the `IPAddress` parameter of `SHIPWebSocketServer`'s constructor,
  now takes `IPAddress?`, as Hermod's own servers do. That one line was the whole of the
  upstream-drift failure from 2026-11-22 on (issue #2).

### WP-W2 — the EEBUS-to-WWCP bridge *(L; needs a decision before any code)* ⬜ **open**

> **This work package exists because the fix WP-W1 proposed for its own first defect turned
> out not to be available.** WP-W1 wrote down "the real fix is for the SHIP client and
> server to descend from `AOverlayWebSocketClient`/`AOverlayWebSocketServer`". Examined,
> that is wrong twice over, and nothing in the adapter was changed on the strength of it.

**Why deriving does not work.** The two overlay base classes are built oppositely:

```
AOverlayWebSocketClient : WebSocketClient, IEventSender    ← derives from Hermod's client
AOverlayWebSocketServer : IEventSender
    private readonly WebSocketServer webSocketServer;      ← holds one, derives from none
```

On the client side the change would genuinely be an insertion into an existing chain. On
the server side `AOverlayWebSocketServer` keeps a Hermod `WebSocketServer` in a private
field and re-exposes its surface (`IPAddress`, `IPPort`, `IsRunning`,
`WebSocketConnections`, …). Deriving from it means `SHIPWebSocketServer` stops being a
Hermod server: every `override`, the `base.OnValidate*` wiring and `SendBinaryMessage`
would have to move onto the wrapped instance. That is a rewrite of exactly the TLS and
handshake path WP02 and WP05 were built on, and no test covers it.

**Why it would not help even then.** `Reachability` declares

```csharp
public IWebSocketClient?  EEBusWebSocketClient  { get; }
public IWebSocketServer?  EEBusWebSocketServer  { get; }
```

and, being in `WWCP.OverlayNetworking`, those are **that namespace's own** interfaces, not
Hermod's. No class in WWCP_Core or in WWCP_EEBUS implements either of them —
`AOverlayWebSocketClient` included — and `WWCP.OverlayNetworking.IWebSocketServer` extends
Hermod's `IWebSocketServer`, which no Hermod class implements either. Both properties can
therefore only ever be null, and the eight `if (reachability.EEBusWebSocket… is not null)`
branches in `EEBUSAdapter.cs` are unreachable regardless of what the SHIP classes descend
from. The cause is not in the adapter.

**What the work package therefore is.** Satisfying those interfaces means implementing
`SendJSONRequest`, `SendJSONResponse`, `SendJSONRequestError` and `SendJSONResponseError`
on a transport that is **binary**, plus `ProcessWebSocketTextFrame` /
`ProcessWebSocketBinaryFrame`. That is not a repair, it is the design of the bridge, and it
decides a JSON message shape for EEBUS that SHIP does not define. Three questions have to
be answered before any of it is written:

1. **Does EEBUS get a JSON envelope at all, or does the overlay learn to carry binary?**
   SHIP's data phase is binary by specification. The OCPP-shaped `JSONRequestMessage` /
   `JSONResponseMessage` pair is what `WWCP.OverlayNetworking` assumes everywhere. Either
   EEBUS payloads are wrapped in that envelope — in which case the envelope is ours to
   define and to keep stable — or `WWCP_OverlayNetworking` grows a binary-only path and the
   four JSON methods are explicitly unsupported on an EEBUS node.
2. **Which side changes?** `Reachability` and the two unimplemented interfaces live in
   WWCP_Core. Making them implementable may be a change there rather than here, and
   WWCP_Core is a submodule shared with other projects.
3. **Inheritance or composition for the server?** If the bridge is built, the question from
   the first half of this entry returns, and the answer that keeps the SHIP server a Hermod
   server is composition — the adapter holding a SHIP server rather than being one.

**Until it is decided**, the adapter stays as WP-W1 left it: compiling, untested, and with
four warnings standing (CS0184 ×2, CA2021 ×2) which GitHub surfaces as annotations on every
run of both repositories. That is deliberate. A `new` or a suppression would assert an
intent nobody holds, and the warnings are a better record of an open decision than a
comment is.

* **Not blocked by this:** the first test against the adapter, and clearing out the 24
  events it declares and never raises (48 × `CS0067`, raise sites still commented out).
  Neither needs this decision.

### WP00 — the test bench skeleton and CI *(S; in parallel with WP-W0)* ✅ **done**

> **Result:** `EEBUSConformanceTests.sln` with `EEBUSSimulations`, `Apps/EEBUSCLI`,
> `Tests/EEBUSConformance_Tests`, `Tests/EEBUSInterop_Tests`; `dotnet run --project
> Apps/EEBUSCLI -- version` reports SHIP 1.0.1 / SPINE 1.3.0 through the complete reference
> chain. Infrastructure already usable: `TestEnvironment` (finds the repository root, the
> specifications, `libs/devices`, the spine-go golden files; **`Assert.Inconclusive` instead of
> a failure** when licensed specifications or submodules are missing) and `GoToolchain`
> (likewise without Go).
> **An important trick:** `libs/Directory.Build.props` (empty) stops the MSBuild search, so
> that `TreatWarningsAsErrors` from the root `Directory.Build.props` does **not** reach the
> submodules (Hermod/Styx/WWCP_EEBUS) — otherwise the build fails on Hermod's warnings.
> The CI (`.github/workflows/ci.yml`) initialises the submodules **individually**
> instead of using `submodules: recursive`, because `libs/devices` cannot be checked out on
> Windows (§ 9).

* `EEBUSConformanceTests.sln`: the projects from § 3.1 (EEBUSSimulations, EEBUSCLI,
  EEBUSConformance_Tests, EEBUSInterop_Tests) + a `ProjectReference` into the
  `libs/WWCP_EEBUS` projects.
* `Directory.Build.props`: net11.0, LangVersion latest, Nullable, TreatWarningsAsErrors,
  shared versions. `.gitignore`: among others `docs/specs/`.
* GitHub Actions: `ci.yml` gates every push — submodules, `dotnet build` + `dotnet test`
  on Windows and inside a `debian:13` container (production parity, and the OpenSSL the
  SHIP handshake actually meets); a second job installs Go for the interoperability
  tests (`actions/setup-go`). `nightly.yml` repeats that on a schedule and adds the
  `LocalNetwork` tests non-fatally. `upstream-drift.yml` runs the same suite against the
  submodules' upstream default branch instead of the pins, so a breaking change in
  WWCP_EEBUS, Hermod, Styx, WWCP_Core, WWCP_POI or the Go references is reported the
  night it lands rather than at the next pin bump. All three upload their `.trx` results as artifacts.
* **2026-11-19 — .NET 11.** Hermod, Styx, WWCP_Core and WWCP_POI moved every project to
  `net11.0` on 2026-11-11 (Hermod `62704cc`). A `net10.0` project cannot reference a
  `net11.0` one, so from that night no foundation pin could move until this repository
  and WWCP_EEBUS followed: `Directory.Build.props`, the seven WWCP_EEBUS projects, and
  `dotnet-version: '11.0.x'` in all five workflows of the two repositories. The gated
  nightly stayed green the whole time; `upstream-drift.yml` was red from the first night
  and opened issue #1, the first time its issue path ran on a runner. Its streak counter
  was one too high, because `gh` reports a running run's conclusion as `""` rather than
  `null`; fixed in the same change.
* **2026-12-27 — MetrologicalCBOR.NET and COSE.NET.** Styx moved its CBOR and COSE code
  into two repositories on 2026-12-16 (`89a9fbb7`, `47306f84`) and expects the first one
  beside itself; `WWCP_CoreData` expects the second. From the 17th on every upstream build
  failed inside Styx: `upstream-drift.yml` (issue #3) and the WWCP_EEBUS nightly. Both are
  submodules now, checked out by all three workflows and moved by the drift run.
  `libs/Directory.Build.props` sets `MetrologicalCBORProject`, because COSE.NET would
  otherwise build against a second copy below its own `libs/`. The foundation pins did not
  move with this. They followed the same night, once `upstream-drift.yml` was green again
  (run 52180825966, which also closed issue #3); from those pins on Styx and
  `WWCP_CoreData` do reference the two.
* **2026-12-28 — TOTP.NET.** The same again one floor up: Hermod moved its TOTP core into a
  repository of its own (`8f6fab38`) and expects it beside itself. The CI of WWCP_EEBUS, which
  builds against the upstream heads, was red within two hours (run 52320399156), on a commit
  which had changed a README. TOTP.NET is a submodule now, checked out by all three workflows
  and moved by the drift run. The foundation pins could not move with this, because
  `WWCP_CoreData` still looked for `TOTPHTTPHeader` in Hermod's namespaces (CS0246 in
  `WWCPWebSocketServer.cs`) and the adapter needs it. One `using` in WWCP_Core (`2627e94`) was
  enough, and all six foundation pins followed the same evening.
* An `.editorconfig` modelled after the Hermod style.
* **Acceptance:** the CI is green on both operating systems (the interoperability category
  excluded for now).

### WP01 — the SHIP message model and EEBUSJSON *(M; only WP00 needed)* ✅ **done**

* Port `libs/ship-go/model/model.go` + `model/types.go` into `WWCP_EEBUS_SHIP/Messages/`
  (ConnectionHello, MessageProtocolHandshake(+Error), ConnectionPinState/…,
  AccessMethodsRequest/AccessMethods, ShipData, ConnectionClose; the
  `ShipMessageExchangeState` enumeration with the same values 0–39, so that log data can be
  compared).
* `EEBUSJSON` (see § 3.3) including its tolerance modes.
* Framing: `SHIPFrame.TryParse(ReadOnlyMemory<byte>)` / `.ToBytes()` (type byte + payload).
* **Tests:** golden roundtrips for every message; the EEBUS JSON examples from § 2.1;
  fuzz-like robustness (empty, only the type byte, more than 100 KiB, invalid UTF-8, a `0x00`
  suffix).

### WP02 — certificates, SKI, the TLS profile *(M; in parallel with WP01)* ✅ **done**

* `SHIPCertificates`: creation of self-signed ECDSA P-256 certificates **with a subject key
  identifier** (BouncyCastle through Hermod, or
  `System.Security.Cryptography.X509Certificates.CertificateRequest` — prefer the latter, use
  BouncyCastle only where necessary); SKI extraction and normalisation (reference
  `libs/ship-go/cert/cert.go`, `fingerprint.go`; the presentation format with and without
  spaces).
* The TLS configuration of both roles: the required and optional cipher suites, the TLS 1.2/1.3
  behaviour, `RemoteCertificateValidation` = "accept every certificate, the identity is the
  SKI, trust is decided by the hello phase and the trust store".
* **Note for Windows:** `CipherSuitesPolicy` is **not** supported by SChannel → fall back to
  the operating system defaults on Windows (the GCM suite is available there); on Linux set
  both suites explicitly — **together with the TLS 1.3 suites**, otherwise .NET rejects every
  connection as long as TLS 1.3 is enabled. Record the risk and the fallback (BouncyCastle
  TLS) in `docs/adr/0001-tls-cipher-suites.md`.
* **Tests:** a certificate roundtrip, the SKI of known certificates (fixtures from the ship-go
  tests), a TLS handshake C# ↔ C# with a mandatory client certificate; cipher suite
  verification by inspecting the `SslStream`.

### WP03 — mDNS / DNS-SD for `_ship._tcp` *(L; in parallel)* ✅ **done**

* An inventory of the Hermod DNS: `DNS/Server/DNSServer.cs` (UDP multicast available),
  `DNSServiceInstanceName`, the SRV/PTR/TXT/A/AAAA records. Add what is missing (within
  Hermod, as an extension fit for a pull request, or for now within
  `WWCP_EEBUS_SHIP/Discovery/`):
  * **Responder:** announce and unannounce `<instance>._ship._tcp.local` (PTR, SRV, TXT,
    A/AAAA), including goodbye packets (TTL 0), with minimal probing and conflict handling.
  * **Browser:** a continuous search and resolution, with events on add/update/remove; TXT
    parsing into `SHIPServiceTXT` (ski, id, path, register, brand, model, type, serial, cat).
* Document the Windows peculiarity: port 5353 is shared with the responder of the operating
  system (`SO_REUSEADDR`); the CI has no multicast → exclude the discovery tests with
  `[Category("LocalNetwork")]` and build a loopback test mode (responder and browser
  in-process).
* **Tests:** record encoding against known bytes; an in-process announce → browse roundtrip;
  TXT parser robustness (missing keys, upper and lower case).
* **Interoperability check (manual, local):** make `libs/ship-go/examples/quickstart` visible ↔
  find it.

### WP04 — the SHIP connection: the state machines *(XL → split into 4a–4d; needs WP01 + WP02)* ✅ **done**

The heart of it. One `SHIPConnection` per WebSocket, role `Client|Server`, the complete SME
state machine:

* **4a CMI** (`hs_init.go`): the 10 s timeout, byte validation, the role logic.
* **4b hello** (`hs_hello.go` and both of its test files!): ready/pending/aborted, `waiting`,
  prolongation (requested at "waiting − 30 s", the minimum values, the
  `AllowWaitingForTrust` callback, an abort below 1 s), the timers exactly as in § 2.1.
* **4c** the protocol handshake (`hs_prot.go`), PIN `none` (`hs_pin.go`), access methods
  (`hs_access.go`).
* **4d** the data phase and the close handshake (`connection_messaging.go`,
  `connection_lifecycle.go`): forwarding the SPINE payload through
  `ISHIPConnectionDataReader`, `connectionClose` announce/confirm with `maxTime`, the WebSocket
  ping/pong keepalive, a clean teardown.
* Every timer runs through `TimeProvider.CreateTimer`; the state machine is an explicit
  `switch` machine using the same state values as ship-go (so that logs can be compared!).
* **Tests (with FakeTimeProvider!):** every ship-go state machine test (`hs_*_client_test.go`,
  `hs_*_server_test.go`, `handshake_timer_*`) gets a C# counterpart: the timeout paths, series
  of prolongations, an abort in every phase, unexpected messages, a double close. An in-memory
  transport stub instead of a real socket.

### WP05 — SHIPNode (hub), pairing and the trust store *(L; needs WP03 + WP04)* ✅ **done**

* `SHIPNode`: a WebSocket server (Hermod `AWebSocketServer`; enforce the sub protocol `ship`,
  path routing, TLS with a mandatory client certificate) plus outgoing connections (Hermod
  `WebSocketClient` with `SecWebSocketProtocols=["ship"]` and a client certificate).
* Management: the known remote services (by SKI; from mDNS and/or manual registration), the
  connection registry, the **double connection rule** (§ 2.1), the reconnect backoff, the
  pairing states (≈ the ship-go `api/connectionstate.go`:
  `None/Queued/Initiated/ReceivedPairingRequest/Pin?/Trusted/…`), a persistent trust store
  (a JSON file; an interface for other backends).
* Events towards the application (≈ the `HubReaderInterface`).
* The reconnect backoff was missing until 2026-12-31, although this package was called done:
  `SHIPReconnector`.
* **Tests:** a full handshake C# client ↔ C# server, in memory and over real sockets
  (localhost, throwaway certificates); a double connection in both directions; a rejected
  trust decision; a reconnect after a kill.
* **First interoperability milestones:** `dotnet EEBUSCLI ship-listen` ↔
  `go run ./examples/quickstart` (from `libs/ship-go`) in both directions, up to
  `SmeStateComplete`.

### WP06 — the SPINE data model *(XL → parallelisable; needs WP-W0)*

The goal: the complete SPINE 1.3.0 model within `WWCP_EEBUS_SPINE/Model/`. **The primary
strategy is code generation from the 76 official XSDs** (for the path see appendix B, "SPINE
XSDs"); spine-go serves as the oracle for the JSON field names and behavioural details.

* **6a the generator (first, M):** ✅ **done** — see `docs/adr/0002-spine-model-generation.md`
  for what was decided and why. Regenerate with `dotnet run --project Apps/EEBUSModelGen`
  (`--list` reports without writing). Two rules turned out to matter more than expected:
  an anonymous type declared inline is the named type it restricts (119 properties were
  silently typed as `String` before that was handled — the fixture comparison could not see it,
  the roundtrip over the recorded datagrams did), and `SPINEJSON` has to be used for reading and
  writing, because `DateParseHandling` mangles every timestamp and an empty list arrives as
  `{}`. WP06c added one thing to the generator: the `eebus:"writecheck"` marks, which say
  whether a remote peer may change a data type at all (S7 in `docs/spec-deviations.md`).
  <br>The original plan for 6a, for reference: a small tool `Apps/EEBUSModelGen` (in this repository,
  because the XSDs live here): it parses the XSDs (`System.Xml.Schema`/`XmlSchemaSet`) and
  generates one C# file per resource, following fixed rules:
  * `xs:simpleType` enumerations with an `EnumExtendType` union → **extensible string types**
    in the existing `PredefinedStrings` style of WWCP_EEBUS (no C# `enum`! Unknown values have
    to remain transportable);
  * complex types → classes with nullable properties + `JsonProperty` (camel case like the XSD
    element names; the comparison against the spine-go `json:` tags is a generator test);
  * generate the `…ElementsType`/`…SelectorsType`/`…ListDataType` mechanically as well;
  * the function metadata (function name ↔ type ↔ selectors ↔ elements, the primary keys from
    `PRIMARYKEY_TAG_GUIDELINES.md`) as a generated registry
    (`[EEBUSFunction("loadControlLimitListData", …)]`).
  * The generated code is **checked in** (the generator runs on demand, not during the build).
* **6b the core review (M):** ✅ **done** — the generated types are `partial`, so the manual
  sharpening happens **next to** them under `WWCP_EEBUS_SPINE/Additions/` and never by editing
  generated code. Covered: CommonDataTypes (ScaledNumber, the three address types,
  TimePeriod, PossibleOperations, ElementTag), CommandFrame (Cmd/Filter/CmdControl reaching
  every function through the generated metadata), Datagram (the one-line overview), Result (the
  error numbers, which the XSD declares as a bare `xs:unsignedInt`) and UseCaseInformation.
  <br>The decision which came out of it: generated types serialise **opt-in**
  (`[JsonObject(MemberSerialization.OptIn)]`). Additions are ordinary public properties, and
  without that every one of them would have gone into the next datagram — `ScaledNumberType`
  was serialising `"Value"` next to `"number"` and `"scale"` before it was noticed.
  <br>Left for their own work packages, because they are logic rather than data:
  NodeManagement/NetworkManagement detailed discovery belongs to **WP07b**, subscription and
  binding management to **WP07c**. The names of the actors and use cases stay plain strings
  here — which use cases exist is decided by the use case specifications, so the constants
  belong to **WP08**.
* **6c the update system (M):** ✅ **done** — see `docs/adr/0003-spine-update-system.md`.
  `WWCP_EEBUS_SPINE/Update/` holds one generic engine (`SPINETypeInfo`, `SPINESelectors`,
  `SPINEElements`, `SPINEUpdate`, `SPINERead`) driven by the `[EEBUSKey]`, `[EEBUSWriteCheck]`
  and `[EEBUSFunction]` marks of the generated model — no code per function, and none per list
  type either (spine-go needs about forty hand-written `*_additions.go` files for that).
  <br>What turned out to matter: the **specification decides here, not spine-go** (three
  differences, S4–S6 in `docs/spec-deviations.md`, each held by a test) — the update semantics
  are a statement about what a message *means*, and agreeing with somebody else's misreading is
  not compatibility. A stated element **replaces** rather than merges, which the specification's
  own `W-M-Y_1-1-02.xml` decides: it modifies a value of 105·10⁻¹ by sending nothing but
  `<number>14</number>`, and § 5.3.4.7.1 lets the omitted scale fall back to its default, so the
  answer is 14. And nothing is changed in place, which is what makes § 5.3.4.2 ("a server shall
  only execute a restricted write if it can execute it completely") implementable at all.
  <br>All 29 official `ExampleXMLs/RestrictedFunctionExchange/` datagrams are fixtures: read by
  the model, written back unchanged, put through the EEBUS JSON transformation of SHIP TS
  chapter 11 and back (which also gave WP01's `EEBUSJSON` 29 specification documents to prove
  itself against), and applied to a defined state. `SPINEExampleXML` converts the XML **along
  the model**, because an element which occurs once cannot be told from a list of one entry
  without the schema. Two of the examples close a loop the specification opened itself: the
  answer of `SPINERead` to the read `RD-P-Y_1-2-01` is compared with the reply `RY-P-Y_1-1-01`
  which the specification ships for it.
* **Tests:** a serialisation roundtrip of all golden files from `spine-go/spine/testdata` and
  `integration_tests/testdata`; a completeness check of the field names by reflection against a
  name list generated from the Go tags (a one-off helper script, its result checked in as a
  JSON fixture). In addition: parse **all** `discovery-data.json`/`usecase-data.json` files
  from `libs/devices` without errors (the fixture import copies them into
  `Tests/…/TestData/RealDevices/<brand>_<model>/` with Windows-safe names; extract the two
  Vaillant files via `git show`, see § 1.1).

### WP07 — the SPINE core *(XL → 7a devices/features, 7b node management, 7c managers; needs WP06a)*

A port of the logic from `libs/spine-go/spine/`:

✅ **done** — see `docs/adr/0004-spine-core.md` for what was decided and why.

* **7a:** ✅ `SPINELocalDevice`/`Entity`/`Feature` and their remote counterparts, `SPINEFunctionData`
  on the WP06c update engine, `SPINESender`, `SPINELocalDevice.ProcessDatagram`.
* **7b:** ✅ `SPINENodeManagement` — a feature like any other, deriving from `SPINELocalFeature`
  and overriding the handling of its nine functions.
* **7c:** ✅ the subscription and binding registries (`SPINEFeatureRelations`, the same shape used
  twice), `SPINEEvents` with core/application levels, `SPINEHeartbeat` on a `TimeProvider`.
* **Tests:** 47, over two devices wired to each other through an in-memory `ISPINEWriter` which
  records every datagram — so they assert the exchange (which datagrams, in which order, with
  which message counters and addresses) and not only the result. The message counters are
  injectable and start at 1, so a recorded exchange can be compared datagram by datagram.

Three things turned out to matter more than expected:

1. **Nothing is per function.** The generated registry and the generic update engine mean
   `SPINEFunctionData` is one class for all 142 of them; spine-go needs about forty hand-written
   files and a 321-line factory for the same thing.
2. **The waiting has to be set up before the question leaves.** Over a loopback the reply is
   processed while the send is still on the stack, and on a real link it is a race lost now and
   then. `SPINESender.PrepareRequest` hands out the message counter and the datagram separately
   for exactly this reason.
3. **A command which says two things about itself is rejected** before anything is applied
   (5.3.4.1): a filter without `cmd.function`, or a `cmd.function` which disagrees with the
   payload or with a filter, is how a filter ends up applied to the wrong data type.

Also found and fixed one layer down: every incoming SHIP frame was parsed with the date handling
of the JSON library switched on, so a SPINE timestamp lost its exact text at the outermost layer
before any SPINE type had seen it — the third occurrence of that trap in this stack and the first
on the real receive path.

### WP08 — the use case framework *(M; needs WP07)*

✅ **done** — see `docs/adr/0005-use-case-framework.md`.

* `AUseCase`: the declaration (actor, name, version, scenarios) which goes into
  `nodeManagementUseCaseData`, and the watcher which works out per remote entity which scenarios
  can be played. A scenario counts as playable only when the partner announces it **and** has the
  server features that scenario needs — a device which claims a scenario it has no feature for
  has claimed something it cannot do.
* `UseCaseVersion`: the discovery rules of section **3.1.2** (not 2.4 as the plan assumed - the
  section is "Use Case discovery rules" and sits in chapter 3.1), identical in every use case
  specification, therefore in one place. The rule which is easy to get wrong is the last one: a
  partner which announces only major versions we do not implement is still worth evaluating.
* `UseCaseNames` / `UseCaseActors`: SPINE declares both enumerations as **empty** restrictions of
  a string, which is the specification saying the names come from the use case documents. Taken
  from spine-go and cross-checked against Annex A of the general guideline — whose table does not
  survive text extraction from the PDF (its columns drift), so it was used to check names rather
  than to generate them.
* `UseCaseFeature`: **one** helper rather than nine. eebus-go needs a class per feature type
  because Go needs a typed method per data type; our core reads and writes any function by name.
  What it adds is what is not mechanical: refusing to ask for what the partner never announced,
  dropping the selectors of a partial read the partner cannot answer (finding S8), writing
  partially by default (guideline § 3.1), and answering `IsRedundantPolling` (§ 3.2.3).
* **Tests:** 29, with the two actors of LPC playing against each other over the loopback and
  nothing arranged by hand.

Three bugs one layer down came out of it, all from the use case layer doing what the SPINE tests
had not - reading a function which held no data yet: a reply to such a read carried an empty
command and could not be matched to its read, so the caller waited forever; a message which
arrived with a `msgCounterReference` and could not be handled stranded its caller; and nothing
ever timed out. A partner which never answers must not be able to stop this device, and for a
bench "no answer" is a result which has to be reportable.

### WP09 — the use cases *(L in total; S–M each, highly parallelisable; needs WP08)* ✅ **done**

> **Result:** thirteen use cases on **both** sides — LPC, LPP, MPC, MGCP, OPEV, OSCEV, EVSECC,
> EVCC, EVCEM, EVSOC, CEVC and EVCS — in 175 tests, every one of them over a loopback pair of
> devices which records every datagram. Four ADRs came out of it (0005 to 0008) and the recurring
> lesson behind three of them is one sentence: **nothing in SPINE is exclusive.** Not a feature on
> an entity, not an identifier in a list, not an actor at a partner. Every time a work package put
> a second thing where the code assumed one, it found a defect that would have been an
> interoperability bug on real hardware.
>
> Where a use case is another use case pointed somewhere else, it is a **profile** rather than a
> copy: `LimitationOfPower/` carries LPC and LPP, `Monitoring/` carries MPC, MGCP, EVCEM and EVSOC,
> `ChargingCurrent/` carries OPEV and OSCEV, `Commissioning/` carries EVSECC and EVCC. The
> reference implementation duplicates all four pairs; here the state machines, the joins and the
> identifier arithmetic exist once and are tested once, against every profile.
>
> Still open and deliberately so: the §14a details of the LPC implementation guide V1.1.0, and
> validating any of it against real Go peers, which is WP12.

In order of priority:

1. **LPC** on both sides — ✅ **done**. `LPCEnergyGuard`, `LPCControllableSystem` and
   `LPCStateMachine`, driven by
   `Grid/Technical Specifications/EEBus_UC_TS_LimitationOfPowerConsumption_V1.0.0_public.pdf`.
   <br>The thing worth knowing: **the state machine of section 2.3 is normative and eebus-go does
   not implement it** — it exposes the data points and leaves the states to the application. For a
   test bench that is the wrong way round, because the states and their twelve transitions are
   exactly what a conformance test asks about and the device under test is somebody else's. All
   twelve are implemented and tested, together with Table 1 (which limit applies in which state).
   <br>The write approval of the specification is a synchronous hook
   (`SPINELocalFeature.WriteApproval`) rather than eebus-go's pending/approve mechanism: the
   decisions section 2.2 asks for are local and immediate (is the limit ≥ 0, does it follow a
   heartbeat, can this device apply it). The hook is `async`, so an implementation which needs to
   ask somebody can.
   <br>Still open here: the §14a details of
   `Grid/Implementation Guides/EEBus_UC_IG_LimitationOfPowerConsumption_V1.1.0.pdf` were not read
   yet, and the LPC V1.0.2 high level test specification flows into WP11.
2. **OPEV** — ✅ **done**. `OPEVEnergyGuard`, `OPEVElectricVehicle` and `OverloadProtection`.
   <br>The EV side is the part with no reference implementation: eebus-go has `cem/opev` only, so
   the behaviour a certification actually tests an EV for had to come from chapter 3 of the
   specification alone. It is two rules and they are the point of the use case — no heartbeat for
   more than **four** seconds ([OPEV-005]) or an announced failure ([OPEV-007]) and the EV charges
   with a safe current of its own choosing. The second one is the faster of the two: the energy
   guard is still beating, so the availability check would never notice.
   <br>The actor nuance is handled rather than chosen: the specification says **EnergyGuard**, the
   certified Go implementation announces **CEM**, so our EV accepts both and our energy guard can
   announce either (`AnnounceAsCEM`). An EV which accepts only one would not work with half the
   field.
   <br>Everything here is faster and smaller than LPC: a current per phase instead of a power, four
   seconds instead of 120, and no failsafe value to configure. The reason is section 2.1 — a
   sensitive circuit breaker trips within six seconds at twice its nominal current, and the whole
   chain has to fit inside that.
   <br>Still open: validating against `eebus-go/examples/evse` and `hems` belongs to WP12
   (interoperability), not here.
3. **MPC** — ✅ **done**. `MPCMonitoredUnit`, `MPCMonitoringAppliance` and
   `MonitoringOfPowerConsumption`.
   <br>Nothing is written, nothing has a state, nothing falls back, so all of the difficulty is in
   the descriptions: a measured value arrives as a number under an identifier, the measurement
   description says what kind of quantity it is and in which unit, and the **electrical connection
   parameter description** says which phase it is on. An appliance which reads only one of the two
   is reading numbers it cannot name - which is a test of its own here, because it looks like data.
   <br>Two things a careless client gets wrong and this one does not: a "phase" of `abc` is the sum
   rather than a wire, and a measurement whose `valueType` is a minimum or an average is a
   different statement about the same quantity - taking the first entry found would report the
   minimum of the day as the current power.
   <br>Only scenario 1 is mandatory: a meter which knows nothing but its total active power
   implements this use case completely, and the appliance has to be able to tell that from a meter
   which forgot to announce the rest.
4. **LPP**, **MGCP** — ✅ **done**. Both by generalising rather than copying, because both are a
   use case we already had pointed somewhere else.
   <br>**LPP** is LPC with three words and one sign changed (the sign since 2026-12-29, finding 19 in
   `docs/spec-deviations.md`): `produce` instead of `consume`,
   `failsafeProductionActivePowerLimit` instead of the consumption key, and
   `powerProductionNominalMax` instead of the consumption maximum. The rule numbers match one for
   one — [LPP-919] and [LPC-919] are the same sentence — so the state machine, the controllable
   system and the energy guard moved to `UseCases/LimitationOfPower/` and take a
   `PowerLimitationProfile` which says which of the two they are; the messages then quote the right
   specification by themselves. `LPC/` and `LPP/` are three-line subclasses.
   <br>**MGCP** is MPC pointed at the boundary to the grid, so `UseCases/Monitoring/` now holds the
   measuring side, the watching side and the description join, parameterised by a
   `MonitoringProfile`. Three things genuinely differ and each has a test: the scopes are
   `gridFeedIn`/`gridConsumption` (a grid connection point counts what crosses it, not what a device
   did) and they are two scenarios here where MPC has one; the momentary power is **signed**, so one
   measurement answers both directions and a client which took the absolute value would report an
   exporting house as importing; and **scenario 1 is not a measurement at all** — the PV curtailment
   limit factor is a configuration value in the device configuration feature, which is what a grid
   operator's curtailment order looks like once it reaches the building.
   <br>The interesting part was not either use case. Putting a second use case on an entity is what
   these two make normal — a battery is limited in both directions, a grid meter is regularly the
   monitored unit of MPC as well — and SPINE allows only **one feature per feature type and role per
   entity**. Three places assumed they were alone and were fixed with a test each:
   `SPINELocalFeature.AddFunction` restarted a function which was already offered (emptying it and
   narrowing its `possibleOperations`), and both the power limitation and the monitoring server
   wrote their descriptions over whatever was there, with identifiers starting from one either way.
   None of it was reachable before this item, and all of it would have been a live interoperability
   bug on the first real battery. ADR `docs/adr/0006-one-feature-many-use-cases.md`.
5. **EVSECC**, **EVCC**, **EVCEM**, **EVSOC** — ✅ **done**. Two pairs, and each pair a shared
   layer rather than four copies.
   <br>**EVSECC** and **EVCC** are the same conversation about different devices: something is
   plugged in, it says who made it and how it is doing, and an energy manager writes that down.
   Those two facts are `UseCases/Commissioning/`; EVSECC is nothing else, EVCC is those plus what
   only a car has (what it speaks, whether it charges asymmetrically, who it is, how hard it may
   be charged). The scenario numbering of EVSECC is worth reading twice, because it is the other
   way round from what one would guess: the manufacturer data is **recommended** and the error
   state is **mandatory** — [EVSECC-020] is not a red dot, it says that while the station has
   failed the numbers from the car behind it may no longer be valid either.
   <br>Two of EVCC's eight scenarios have **no features at all**: "EV connected" and "EV
   disconnected" are the EV entity appearing in and disappearing from the detailed discovery, and
   both are mandatory on both sides. The framework already watches for exactly that, so
   `IsConnected` is that watch given a name.
   <br>**EVCEM** and **EVSOC** are two more `MonitoringProfile`s — and EVSOC is where that shape
   stops. Its measurements are a state of charge, a state of health and a travel range: none of
   them is on a phase, and Table 6 lists no electrical connection parameter description at all.
   Publishing one anyway would put a claim on the wire the document does not make, so whether a
   monitoring use case measures an electrical connection is now a fact on the profile. Two of the
   three carry no `commodityType` either, for the same reason: the health of a battery is not a
   measurement *of electricity*. And its scenario 2, the nominal capacity, is not a measurement
   but a characteristic — the same "supported without being measured" door MGCP scenario 1 uses.
   <br>EVCEM has a rule of its own worth keeping: **no scenario is mandatory, but silence is not
   allowed**. "The EV SHALL support at least one of Scenario 1, 2 or 3, as all 3 scenarios measure
   electricity and can be converted into each other."
   <br>The part which mattered most was none of the four. A real car is **one entity playing four
   or five server actors** — EVCC, EVCEM, EVSOC, OPEV, later OSCEV — with three of them writing to
   the same electrical connection feature and two to the same measurement feature. That made the
   subject of ADR 0006 the normal case and found a **defect in OPEV, written in WP09/2**: it
   replaced the whole parameter description list, the whole permitted value set list and the whole
   load control limit list, with identifiers hardcoded from zero, and assigned `WriteApproval`
   instead of chaining it. On a car which also runs EVCC that deleted the minimum charging power
   an energy manager needs in order not to throttle the car into stopping. `UseCaseIds.NextFree`
   is now the one way any use case picks an identifier. ADR
   `docs/adr/0007-monitoring-is-not-always-electrical.md`.
   <br>Three findings, all of them about a use case specification rather than SPINE or SHIP, so
   `docs/spec-deviations.md` gained a section for them: **U1** — the EVCC document spells the
   communication standard key `communicationStandard` in its content tables and
   `communicationsStandard` in its sequence diagram section, and the field has the plural; we send
   the plural and accept both. **U2** — EVSOC names its client `MonitoringAppliance` and eebus-go
   announces `CEM`. **U3** — the Porsche PMCC announces EVSECC as the actor `EV`.
6. **OSCEV**, **CEVC** — ✅ **done**.
   <br>**OSCEV** is the overload protection with two words changed: a `recommendation` instead of an
   `obligation`, with the scope `selfConsumption` instead of `overloadProtection`. Same three
   scenarios with the same numbers, same four second heartbeat — so the state, the phases and the
   writing moved to `UseCases/ChargingCurrent/` and take a `ChargingCurrentProfile`, and `OPEV/` and
   `OSCEV/` are the vocabulary.
   <br>The one difference which is behaviour rather than vocabulary follows from that single word:
   **what a car does when it stops trusting the other side.** Under the overload protection it falls
   back to a safe current, because the fuse does not go away with the energy guard. Under the
   self-consumption optimisation it stops applying the advice and charges as it otherwise would —
   advice from a source which has gone quiet is not advice, and falling back to a low current there
   would slow a charging session down because a photovoltaic forecast stopped arriving.
   <br>[OSCEV-009] is its own mechanism and now the framework's: a car with a full battery "SHALL
   stop to support this **scenario**" — not the use case, which it still implements, and scenarios 2
   and 3 stay true because it is still watching whether the manager is there. `SetScenarioSupported`
   on `AUseCase` does that.
   <br>**CEVC** is the largest use case in the family — 105 pages, **three actors**, and the two most
   demanding data models in SPINE. A car says how much energy it needs and by when (three numbers,
   not one: enough for the hospital, enough for work, and everything the battery could take if the
   energy happens to be free); an energy guard says how much power there will be over time; an energy
   broker says what it will cost over time; and the car answers with a **plan**, a curve of what it
   intends to draw when. That last curve is the point — everybody knows what will happen before it
   happens, which is what the curtailment use cases never provide.
   <br>All three curves live on the car's one TimeSeries feature and `timeSeriesType` tells them
   apart; only the constraints curve is writeable, and our EV enforces that rather than merely
   declaring it. The prices live on its IncentiveTable feature in the `simpleIncentiveTable` shape.
   <br>The mechanism worth knowing is **updateRequired** ([CEVC-015], [CEVC-030]): the car is the
   server of everything here and a SPINE server answers rather than requests, so when it needs a
   fresh power limit curve it raises a flag on the description its clients are subscribed to. The
   flag *is* the request, and it goes down by itself when the write arrives.
   <br>CEVC also broke an assumption the use case framework had held since WP08: **a partner may
   play two actors of one use case**. A home energy manager with a tariff subscription is the energy
   guard *and* the energy broker on one entity, the use case data is grouped by actor, and the
   second entry was overwriting the first — so the car saw half its scenarios, and which half
   depended on the order the partner listed its actors in. Now unioned per entity. ADR
   `docs/adr/0008-one-partner-many-actors.md`.
7. **EVCS** — ✅ **done**, and with it **WP09 is complete**.
   <br>The smallest use case in the family - one scenario, one feature, three functions - and the
   only one with **no Go reference implementation at all**, which is what made it worth doing: it
   is the one item where the specification was the only source and there was nothing proven in
   certification to check against.
   <br>It is also the only e-mobility use case which answers **what just happened** rather than what
   should happen next. Everything else is a limit, a recommendation or a plan; this summarises a
   finished session: how much energy, what it cost, and how much of it came from the roof rather
   than the grid. Section 2.1 is careful about what that is for - "should not be used for billing
   purposes, as it may contain estimated values".
   <br>Two things about it are the opposite of what one expects and both are now tests. **The
   direction is reversed**: the energy broker knows the prices, but the **EVSE** hosts the Bill
   feature and the broker writes into it - because the charging station is where a person is
   standing. And **the positions are percentages, not amounts**: the total is in watt hours and
   money, and the split between grid and self-produced electricity is `valuePercentage` and
   `costPercentage` of that total (Table 8). A reader which took them for absolute values would
   report a 20 kWh session as having drawn 65 watt hours from the grid. The two percentages of a
   pair are also different numbers, and that difference is the entire reason a customer is shown
   this: a third of the kilowatt hours came from the roof and only a fifth of the money did.
   <br>The EVSE asks for the summary the same way a CEVC car asks for a power curve - `updateRequired`
   on the description, because a SPINE server answers rather than requests ([EVCS-009]). It has no
   heartbeat and no error state scenarios of its own; it learns that a session ended from EVCC
   scenario 8 (§ 2.4.1.2).
   <br>**On the pipeline question the item was chosen to answer:** it held. Every type, enumeration
   value and identifier the document names existed already in the generated model - `Bill`,
   `billType: chargingSummary`, `positionType: gridElectricEnergy`/`selfProducedElectricEnergy`,
   `costType: absolutePrice` - because WP06 generated from the 76 official XSDs rather than from the
   Go reference. Nothing had to be invented and nothing was missing. The only thing which needed
   judgement rather than transcription was the percentage-versus-amount reading above, and that is
   a question no amount of code generation answers.
* **Tests per use case:** scenario walkthroughs over an in-memory device pair; data flow
  assertions (e.g. LPC: write a limit → a notify at the energy guard; a heartbeat failure → a
  failsafe event).

### WP10 — the e-mobility simulations *(L; needs WP09/1–3; details in § 5)* ✅ **done**

> **Result:** `EEBUSSimulations/` with a framework and the five simulations of § 5, `eebus sim
> <name>` on the command line, and 15 smoke tests in `Tests/EEBUSSimulations_Tests/` which run all
> of them in about ten seconds.
>
> Every simulation is three things: devices with use cases on them, a script of what happens when,
> and a log of what came out. They talk over the in-memory loopback rather than over SHIP, because
> what is being simulated is the **use case layer** — a real socket would add nothing to a story
> about failsafe values and would take away the determinism which makes these double as integration
> tests. One `FakeTimeProvider` drives everything, so a two-hour failsafe duration and a four-second
> heartbeat timeout cost the same nothing, and `ASimulationRunsTheSameWayTwice` holds that.
>
> The log is deliberately two things: a **story** with a rule number against each line, and a
> **table** of numbers over time. `--out` writes both (`.md` and `.csv`); the tests assert against
> both, and which one they ask depends on the question — "did the failsafe activate" is a story
> question, "what was the power then" is a table question.
>
> The one thing which needed care rather than transcription: **a limit's end time is relative to
> when it was written and does not count itself down**, so a controllable system has to start its
> own timer when a limit arrives. The state machine deliberately does not do this — rule 908 is not
> one of its three time-driven transitions, because the duration lives in the data rather than in
> the state — so a device which forgets would hold a limit for ever. Both LPC simulations do it and
> say so.

### WP11 — the conformance test suite *(L; grows along from WP01 on)* — WP11a ✅ **done**, WP11b ✅ **done**

> **Result of WP11b.** The four use case high level test specifications are in the same catalog
> as the protocol ones: `Catalog/PowerLimitationCatalog.cs` and `Catalog/MonitoringCatalog.cs`
> hold the 203 abstract test cases and 216 requirements, `Parameters/UseCaseParameters.cs` holds
> the four parameter sheets, `TestTool/PowerLimitationScenario.cs` and
> `TestTool/MonitoringScenario.cs` are the two test tools, and `Cases/UseCases/` executes all 203.
>
> Five things are worth writing down:
>
> 1. **The identifiers are `ATC_*`, not `TC_*`.** The plan guessed wrong. These specifications
>    define *abstract* test cases and derive *specific* ones from them by filling in the data
>    sets of section 6.11 — "(all)" means one execution per value — so 203 abstract cases become
>    452 specific ones. Both numbers are in the catalog and both are checked against the official
>    parameter sheets, because the second is the one a certification body counts. The plan's
>    "211 test cases" counted the illustrative identifiers in the naming-convention chapters.
> 2. **LPC and LPP are one specification pointed in two directions**, and so are their tests. The
>    catalog entries, the requirement texts and the case bodies are written once and instantiated
>    twice; only the wording differs, over five tokens. The same is true of the two monitoring
>    specifications' phase and voltage families, which are matrices and are generated as such —
>    twelve hand-written voltage cases is how the eleventh one ends up checking phase B twice.
> 3. **The parameter sheet decides more here than it did in WP11a.** Half of what these
>    specifications mark optional is optional *conditionally*: the "Optional Support" worksheet
>    turns a recommended case into a mandatory one, and a declaration of "no" makes it not
>    applicable. 32 of the 267 entries are not applicable to this stack, and every one of them
>    says which row of which worksheet decided that.
> 4. **One case is not on the wire at all.** `ATC_*_COM_PT_CSUnlAuto_002` compares what a device
>    actually draws against the maximum it published. A software test bench has no wattmeter, so
>    it is reported as not applicable rather than passed — which is what the sheet's
>    "Supplementary optional verifications" M1/N1 exist to record.
> 5. **Two capabilities had to be built before the tests could ask their questions**, and both
>    are real features rather than test hooks: an energy guard which introduces itself with a
>    heartbeat and a following limit when it finds a controllable system (rule 913), and a
>    monitored device which can publish a measurement *together with the state of that
>    measurement*. Without the second, "a value marked out of range SHALL be ignored" cannot be
>    tested from the outside at all.
>
> **The six defects it found** are findings 8–13 in `docs/spec-deviations.md`. Ten official test
> cases failed on one missing rule (037); twenty-six failed because a monitoring appliance read
> values the meter itself had disclaimed.
>
> **2026-12-28 — 249 passed, 14 not applicable.** The stack can measure the voltage between two
> phases now, so its parameter sheet declares it and the eighteen `*ACVoltage` cases about it
> run instead of being not applicable. That came out of findings 14 and 15, neither of which this
> suite had found. `TC_SPINE_RTS_001` really announces an arbitrary client feature type now;
> before, it only added an unknown element next to it.

> **Result.** `EEBUSConformance/` holds the catalog as data (`Catalog/`), the manufacturer
> declarations (`Parameters/ParameterSheet.cs`), the two test tools (`TestTool/`), the runner and
> the report (`Runner/`) and the 64 executable cases (`Cases/`). `eebus conform` runs them;
> `eebus conform list` shows the catalog with a mark against anything not executable.
>
> Four things turned out differently from the plan, and all four are better:
>
> 1. **The test tool is not a "misbehaving mode" of our own state machine.** It builds frames and
>    datagrams by hand and speaks only when a step tells it to, because half the catalog is things
>    a well behaved node would never do. No test hooks were needed in `SHIPConnection` at all,
>    which also means the thing under test is the shipping code and not a variant of it.
> 2. **The LPC/LPP flavoured SPINE cases needed a real conversation.** A third of that catalog
>    checks a protocol rule *inside* a working use case, so `LpcLppScenario` commissions both
>    sides for real and one hook rewrites the test tool's outgoing datagrams — which is exactly
>    how the specification words those preconditions ("internally pre-configured to autonomously
>    append").
> 3. **`TC_OCC_*` was not needed yet.** Every quirk we know about is already a test somewhere
>    else; the prefix stays reserved.
> 4. **A failing case can be a decision rather than a defect.** `TC_SHIP_CONN_001` failed on
>    purpose (finding C1), so the catalog entry carried a `KnownDeviation`: the report says
>    "failed", the self test says "knowingly", and the reason is one click away in either.
>    *Since 2026-12-30 it passes*, as ship-go now follows the specification and so do we. The
>    catalog has no known deviation at the moment.
>
> **The four defects it found** are findings 4–7 in `docs/spec-deviations.md`. The largest was one
> `if`: the SHIP data exchange state accepted data messages and nothing else, so an access methods
> request — legal at any time, and mandatory to answer — closed the connection. Five official test
> cases failed on it, and every one of our own 119 SHIP tests had passed, because they all asked
> in the phase where asking was expected.


* **The catalog is the official test specifications** (§ 1.2, available locally!). Our NUnit
  tests adopt the **official test case identifiers** one to one (e.g.
  `[Property("TC", "TC_SHIP_CMI_003")]`, with the method name
  `TC_SHIP_CMI_003_ApplyCmiTimeout_Server`):
  * `TC_SHIP_*` from `EEBus_SHIP_TestSpecification_V1.0.0` — the groups: MDNS (the TXT record),
    CONN (double connections and the SKI), ROLE (server/client/polymorphism), SEC (spoofed
    certificates), MSG (the message structure, whitespace tolerance), CMI, HELLO (including the
    prolongation cases), PROT, PIN, TERM (close), AM/AMDATA (access methods).
  * `TC_SPINE_*` from `EEBus_SPINE_TestSpecification_V1.0.0` — the groups: COMP (tolerate
    unknown functions and elements, version formats), DATA (msgCounter monotonicity and
    overflow, acknowledgements, `msgCounterReference`), FC (primary node management), DDISC
    (detailed discovery, disconnecting a silent partner), BIND (deny a node management binding,
    reject a write without a binding), SUBS (idempotent deletion), ENTITY (dynamic entities),
    RTS/RTC (the server and client tolerance rules, the RFE merge with `ScaledNumberType`).
  * The use case level (**WP11b, open**): the **high level test specifications V1.0.2** for
    LPC/LPP/MGCP/MPC (`Grid/Test Specifications/`) — 211 test cases, one per state machine
    transition per direction — and for pairing `EEBus_SHIP_Pairing_Service_TestSpec_V1.0.0`
    (WP14).
  * The requirement ↔ test case mapping (chapter 3 of every test specification) is adopted as a
    fixture table — the report then shows the coverage per requirement.
* **The parameter sheets:** the official `*_ParameterSheet_*.xlsx` files define the parameters
  of the device under test (the PAR_ blocks, the variable registry, the address conventions —
  SPINE test specification chapter 2.5). Our conformance runner uses the same parameter
  structure (a JSON configuration with the field names of the sheet; an XLSX import can follow
  later).
* Our own additional cases beyond the official specifications (e.g. the device quirks from § 9,
  ship-go behavioural details, EEBUS JSON robustness) carry the prefix `TC_OCC_*`
  (OpenChargingCloud) — cleanly separated from the official catalog.
* Runnable against: (a) our own stack (a self test), (b) **any external device** (a
  configuration file: the target by mDNS filter or host and port, our own SKI and certificate,
  auto accept, the role client or server) — which is the very purpose of this repository!
* Negative tests need a **scriptable "misbehaving mode"** of our own SHIP state machine (e.g.
  "send a hello pending without waiting", "do not answer the CMI") → provide test hooks in
  `SHIPConnection` (internal + `InternalsVisibleTo` for the test projects).
* Report: the NUnit result plus generated Markdown/HTML (`docs/reports/`) with the catalog
  identifier ↔ result.

### WP12 — the interoperability harness *(L; needs WP05 for the SHIP part, WP09 for the use case part)*

> **Begun 2026-12-28** with the `controlbox` row, `LPC/ControlBoxTests.cs`. We connect to it
> directly, so no mDNS is needed. The control box runs in real time and is really killed and
> restarted; only the clock of our SPINE device is moved, so two minutes of silence and two hours
> of failsafe state cost nothing. The one exception is the test which waits for a real heartbeat,
> up to a minute. LPP followed on 2026-12-29, `LPP/ControlBoxProductionTests.cs`: our station offers
> both use cases on one entity, because the control box sends a production limit only to a device
> which also supports LPC (a slip in the example). The same day the control box of evcc's fork joined
> as a second one, every fixture runs against both; as the fork corrected that slip, a device which
> only knows LPP is tested against it (`LPP/ControlBoxOnlyProductionTests.cs`). On 2026-12-30 the other direction followed, `LPC/ControlBoxConnectsToUsTests.cs`: we announce
> ourselves and listen, the control box finds us by our SKI, connects, and does so again by itself after
> a power failure. It is the one part which needs multicast, so it carries `LocalNetwork` as well: the
> gate leaves it out, the nightly and the drift run have it. With it that row is complete.

* `EEBUSInterop_Tests` and the helper class `GoPeer`: it compiles a Go example once per test run
  (`go build`; `go run` would put a second process between us and the peer), starts it on a free
  port with a certificate it generates itself, waits for log markers, and cleans up reliably
  (killing the process tree, deleting the build). All of them with `[Category("Interop")]`.
* The matrix (both directions client/server wherever possible):

  | Peer | Level | Scenario |
  |---|---|---|
  | `ship-go/examples/quickstart` respectively `client` | SHIP | the handshake up to complete, close, a double connection |
  | `eebus-go/examples/evse` ↔ our CEM | SPINE + use cases | discovery, EVSECC/EVCC, the OPEV limits |
  | `eebus-go/examples/hems` ↔ our EVSE/EV simulation | SPINE + use cases | the same from the other direction |
  | ✅ `eebus-go/examples/controlbox` and the one of `evcc-eebus-go` ↔ our controllable system | use cases LPC, LPP | ✅ limit, refusal, heartbeat, failsafe and return (the §14a chain), the production limit; it connects to us, comes back by itself, and a double connection is resolved; we find it, and connect again by ourselves |
  | `eebus-go/examples/ced` ↔ our energy guard | use case LPC | the same from the other direction |
  | EVCC (a binary via Docker, with an EEBUS configuration) | end to end | our CS-LPC as a "controllable device" attached to the EVCC HEMS |
  | `EEBUS.Net` (dotnet) | SHIP | a foreign C# peer, the SHIP handshake |
  | `libs/devices-app` (`go run .` → web UI :7050, EEBUS :4815) | SHIP + SPINE | GUI pairing against our server; a manual visual check of our discovery and use case data (semi-automatic: start the app headless, pair through REST?) |
  | `openeebus` (C, optional) | SHIP/SPINE | a stretch goal |

* CI: a Linux job with Go; prefer direct connections without mDNS (controlbox supports
  `pairingTargets`/`remoteSKIs`; otherwise use our side as the server and the Go side as the
  client).

### WP13 — documentation, examples, packaging *(M; ongoing)*

* `README.md` (the purpose of the repository, a quickstart, an architecture picture), `docs/`
  (maintain this digest, the ADRs, the test catalog), XML documentation comments in the Hermod
  style, NuGet packaging of the three core projects.

### WP14 — the SHIP pairing service / installation process *(L; optional, after WP05)*

* The QR payload format, the HMAC keyring, the semantics of the `register` TXT key, the
  15 minute AddCu logic. **The normative sources are available locally**
  (`docs/specs/SHIP SPINE/Technical Specifications/`):
  `EEBus_SHIP_Pairing_Service_TS_Specification_V1.0.0.pdf` and
  `EEBUS_TS_ShipRequirementsForInstallationProcess_V1.1.0.pdf` (v1.1.0 — first review the
  deltas against the 1.0.0 implemented by ship-go!), together with the official
  **pairing test specification**
  `docs/specs/SHIP SPINE/Test Specifications/EEBus_SHIP_Pairing_Service_TestSpec_V1.0.0/`
  (PDF + parameter sheet) for the connection to WP11; the implementation reference is
  `libs/ship-go/ARCHITECTURE_SHIPPAIRING.md`, `api/shippairing*.go`, `pairing/`.
  Increasingly relevant for §14a rollouts (a smart meter gateway control box ↔ a device).

---

## 5. The e-mobility simulations (WP10 in detail) — ✅ **done**

> All five are implemented; what follows was the plan and is now the description. Run them with
> `dotnet run --project Apps/EEBUSCLI -- sim <name> [--fault … --speed … --out …]`, or
> `sim list` to see what there is.
>
> Two things came out differently from the plan and better:
>
> * **The scenario is C# rather than a JSON script.** A script file would have needed a language
>   for "write a limit of 4200 W for 30 minutes and then check what the state machine did", which
>   is C# with extra steps. What the plan actually wanted — a time axis, faults, reproducibility —
>   is in `ASimulation` and the scenarios are ordinary code against the real use case API. That
>   also means a simulation cannot drift from the stack without failing to compile.
> * **`device-replay` answers a better question than "can we parse this".** It registers every
>   client actor we have on the energy manager before feeding the recording in, so the report ends
>   with *what our stack could actually do with the device* — matched, or announced-but-unmatched
>   (an actor mismatch, which is a finding about the device), or not implemented. Those are three
>   different problems with different owners and the report says which.

Every simulation is a **library plus a CLI verb**
(`EEBUSCLI sim <name> [--script … --speed …]`), runs either interactively (Styx.CLI) or driven
by a script (a JSON scenario with a time axis), and **entirely on a TimeProvider** (which
enables the time-lapse mode `--speed 60` and deterministic tests).

1. **`sim lpc-chain` (the §14a EnWG chain):** an energy guard / control box (EG-LPC) ↔ a
   wallbox (CS-LPC). The script: pairing → discovery → subscriptions and bindings → configure
   the failsafe values (4.2 kW / 2 h) → heartbeats → a limit of 4.2 kW active for 30 minutes →
   a prolongation → its release → simulate a heartbeat failure (`--fault heartbeat`) → observe
   the failsafe activation. The output: an event log and a power time series (CSV).
2. **`sim mpc-meter`:** a wallbox or meter as a monitored unit (MU-MPC, scenarios 1–5) with a
   configurable load profile (sine, step, CSV replay); a CEM as the monitoring appliance which
   checks the notify cadence and the values.
3. **`sim opev-curtail`:** a CEM ↔ an EVSE and EV (the EV entity appears when "plugging in"):
   EVSECC/EVCC commissioning → EVCEM measurement values → OPEV current limits per phase
   (16 A → 6 A → a pause at 0 A → release), including the limits from the permitted value sets
   and the failure state (`SetOperatingState`).
4. **`sim emobility-day` (integration):** a HEMS/CEM coordinates an EVSE (OPEV/OSCEV) and the
   PV surplus (the OSCEV recommendations follow the PV curve) while at the same time receiving
   a §14a limit as a CS-LPC from a simulated control box — this shows the double actor role of
   the CEM (breaking the guard limit down to the EV charging current). This is exactly the
   EVCC scenario found in practice.
5. **`sim device-replay --device porsche/mobile-charger-connect`:** emulates a real device from
   `libs/devices` — the discovery and use case data are answered one to one from
   `discovery-data.json`/`usecase-data.json`. This allows testing CEM implementations (ours and
   others) against "real" wallboxes and heat pumps without any hardware.
6. **Later:** `sim cevc-plan` (charging planning with TimeSeries and IncentiveTable),
   `sim evsoc`.

Every simulation gets an **NUnit smoke test** (FakeTimeProvider, time lapse, assertions on the
key events) — which makes the simulations integration tests at the same time.

---

## 6. The remaining use cases: their influence on the architecture

| Use case family | Building blocks involved | Architectural consequence (to be considered now) |
|---|---|---|
| CEVC (charging planning) | TimeSeries, IncentiveTable, partial writes | keep the update and selector system generic (WP06/07), the time series semantics centrally on a TimeProvider; model `AbsoluteOrRelativeTime` properly |
| OHPCF, the HVAC/DHW family (`ma/mdt`, the configuration use cases) | HVAC, SmartEnergyManagementPs, Setpoint | keep the feature and function registry open (no hard-coded use case list); the model (6a) and the update system (6c) already cover these classes, because neither of them knows a function by name |
| ControlOfBattery / FlexibleLoad / FlexibleStartForWhiteGoods | PowerSequences, TaskManagement, ActuatorLevel | the most complex choreographies — not for version 1, but the sender and the state machine must not contain any use case assumptions |
| MonitoringOfBattery/Inverter/PVString, VABD/VAPD | Measurement, ElectricalConnection | the same infrastructure as MPC → keep the feature helpers reusable (no use case specific special paths within Measurement) |
| IncentiveTableBasedPowerConsumptionManagement | IncentiveTable at the grid connection point | like CEVC; the tariff data types early in the model (6b) |
| MonitoringAndControlOfSmartGridReadyConditions | SupplyCondition, Threshold | model coverage only |
| **The new grid use cases: PowerDemandForecast, PowerEnvelope, TimeOfUseTariff (each V1.0.0, `Grid/Technical Specifications/`)** | TimeSeries (forecasts), LoadControl/Setpoint envelopes, IncentiveTable (time of use tariffs) | successors and complements to the §14a world — not in eebus-go yet! An architectural check in WP09: the same feature helpers have to be able to carry envelope and forecast time series; candidates for later unique-selling-point work packages, like EVCS |
| NodeIdentification V1.0.0 (`HVAC/Technical Specifications/`) | Identification | a small use case mechanism for node identification; model coverage only |

The specifications of **all** of the families named above are available locally by now (§ 1.2) —
which makes the architectural statements of this table verifiable against the original PDFs.

**The cross-cutting requirements derived from this** (already planned into WP04–WP08): a generic
function data store with partial updates; reusable server helpers for
LoadControl/Measurement/ElectricalConnection/DeviceConfiguration; a shared heartbeat
infrastructure; an event bus with use case neutral events; persistence interfaces (the trust
store, optionally a ring buffer log like the ship-go `RingBufferPersistence`); and clean
handling of multiple entities (an EV appears dynamically below an EVSE and disappears again!).

---

## 7. Test strategy

1. **Unit tests** (per project): the state machine transitions, serialisation, the manager
   logic. NUnit 5 (`Assert.That`; `Assert.ThrowsAsync` returns a `Task` there and is
   awaited), async tests, passing a `CancellationToken` through, no
   sleeping — time exclusively through `FakeTimeProvider.Advance(...)`.
2. **Golden files:** the SHIP messages (from § 2.1 and the ship-go tests) and the SPINE
   datagrams (from the spine-go `testdata/`) byte by byte respectively structurally; our own
   fixtures below `Tests/**/TestData/`.
3. **In-memory integration:** the complete stack against itself (a loopback transport, one
   FakeTimeProvider for both sides) — fast full scenarios including the use cases.
4. **Socket integration:** localhost with real TLS certificates (freshly created per test run).
5. **Conformance** (WP11): the catalog, against our own stack in the CI; against foreign
   devices through a configuration file.
6. **Interoperability** (WP12): `[Category("Interop")]`, a Linux CI job with Go; locally the
   mDNS cases in addition.
7. **Conventions:** test names `Method_State_Expectation`; one fixture per class; `[Category]`
   for `LocalNetwork` (needs multicast, not in the CI), `Loopback` (real sockets on this
   machine, in the CI), `Interop`, `Slow`; test data builders instead of copy and paste.

---

## 8. TimeProvider strategy (an inventory)

A constructor parameter `TimeProvider? TimeProvider = null` (defaulting to
`TimeProvider.System`) for every component with a relation to time; **never** access the clock
statically. Points in time as `DateTimeOffset` through `GetUtcNow()`, timers through
`CreateTimer` (→ `ITimer`), backoff through a timer.

| Component | Use of time |
|---|---|
| SHIP CMI/hello/protocol/PIN/access | all handshake timers (10 s / 60 s / prolongation …) |
| SHIP close | the `maxTime` waiting window |
| WebSocket keepalive | the ping interval, the pong timeout |
| SHIPNode | the reconnect backoff, the pairing timeouts, the mDNS TTL and re-announcement |
| SPINE sender | response timeouts, the age of a request |
| HeartbeatManager | the send interval, `IsHeartbeatWithinDuration(2 min)` |
| LPC/LPP | the limit `Duration`, the failsafe `DurationMinimum`, the failsafe activation after losing the heartbeat |
| CEVC/TimeSeries | the slot time axes, relative times |
| Simulations | the entire scenario time axis, the `--speed` factor |
| Conformance tests | provoking timeouts (a FakeTimeProvider in memory, real short timeouts remotely) |

A note: do **not** use the static `Timestamp.Now` of Styx (with its time travel) in new code;
where Hermod APIs deliver timestamps, we convert at the boundary.

---

## 9. Risks and pitfalls (to be addressed early)

1. **TLS cipher suites on Windows:** `CipherSuitesPolicy` is unsupported under SChannel, and
   the CBC suite may be disabled → GCM is enough against ship-go and eebus-go; devices
   insisting on CBC could fail on Windows (the fallback would be BouncyCastle TLS; see the ADR
   from WP02).
2. **mDNS on Windows and in the CI:** the coexistence on port 5353, no multicast in the CI →
   direct addressing as a first class feature (which is practical for conformance tests in a
   lab as well).
3. **The EEBUS JSON order:** the Newtonsoft `JObject` preserves the order — assert it in a
   test; never use a `Dictionary<string,…>` on the wire path.
4. **Device quirks:** the PMCC `0x00` suffix; the KEO stack uses several identical entities
   (there is an eebus-go workaround in `cs/lpc/usecase.go` — choosing the heartbeat source);
   some devices send a `specificationVersion` of 1.2.x — parse tolerantly.
5. **The specifications:** completely available locally (§ 1.2, do not commit them!) including
   the official test specifications. For the conflict rule see § 1.2 (the wire: the Go
   behaviour; the conformance catalog: the specification; document the deviations).
   **SHIP 1.1.0** is available as well: the implementation target remains 1.0.1 (the
   interoperability reality), but read 9.8 "TLS probing" and its siblings once while designing
   the TLS and reconnect behaviour (WP02/WP05), so that 1.1 capability is not blocked.
6. **The size of the model:** port WP06 in a disciplined way, one file at a time plus golden
   tests, otherwise field name errors creep in which only surface during interoperability runs.
7. **Concurrency:** ship-go documents deadlock and race traps (`CONCURRENCY_GUIDE.md` in
   `ship/` and `hub/`) — in C# use channels and `await` instead of locks, and serialise sending
   per connection through a writer queue.
8. **The WWCP_EEBUS refactoring:** have Achim confirm the A/B decision about the `WWCP_Core`
   dependency (WP-W0) before WP01; push the submodule commits only after approval. Removing
   `CustomData` from the SHIP wire types is a breaking change against the previous skeleton —
   intentionally so.
9. **`libs/devices` on Windows:** one Vaillant path contains a `:` and cannot be checked out
   (the submodule stays permanently "dirty", hence `ignore = dirty` in `.gitmodules`); the
   fixture import uses `git show` instead of the file system (see WP06). Linux CI is not
   affected.

---

## 10. Order and parallelisation

```
WP-W0 ─┬─ WP01 ─┬─ WP04 ─── WP05 ──┬─ WP12(SHIP part)
WP00 ──┤        │                  │
       ├─ WP02 ─┘                  │
       ├─ WP03 ────────────────────┤
       ├─ WP06a ─ WP06b/c ─ WP07 ─ WP08 ─ WP09(LPC→OPEV→MPC→…) ─┬─ WP10 ─ WP12(use case part)
       └─ WP11(the SHIP/SPINE catalog, growing from WP01 on)     └─ WP11(the use case catalog)
WP13 ongoing; WP14 optional, after WP05
```

Recommended batches for parallel agents:

* **Batch 1:** WP-W0 + WP00 (one agent each), then WP01 + WP02 + WP03 + WP06a (four agents in
  parallel).
* **Batch 2:** WP04 (one strong agent, 4a–4d sequentially) ‖ WP06b ‖ the preparation of WP07a.
* **Batch 3:** WP05 ‖ WP07 ‖ the WP11 skeleton.
* **Batch 4:** WP08, then the WP09 use cases fanned out (one agent per use case), the SHIP part
  of WP12.
* **Batch 5:** the WP10 simulations, the use case part of WP12, completing WP11, WP13.

**Definition of done (global):** the build has no warnings on Windows and Linux; all tests are
green; new public APIs carry XML documentation; where applicable, the work package has an
interoperability proof in the `docs/reports/` folder; no raw use of `DateTime.Now` or
`Task.Delay` (an analyzer rule from WP00 on).

---

## Appendix A — SHIP timer values (a quick reference)

| Timer | Value | Source |
|---|---|---|
| `cmiTimeout` | 10 s | SHIP 4.2/13.4.3; `ship/types.go` |
| `cmiCloseTimeout` | 100 ms | ship-go |
| `tHelloInit` / `tHelloInc` | 60 s / 60 s | SHIP 13.4.4.1.3 |
| `tHelloProlongThrInc` | 30 s | SHIP 13.4.4.1.3 |
| `tHelloProlongMin` | 1 s | SHIP 13.4.4.1.3 |
| `tHelloProlongWaitingGap` | 15 s | SHIP 13.4.4.1.3 |
| `tAbortDelay` | 1 s | ship-go |
| WebSocket ping | ~30 s (the usual implementation choice) | ship-go `ws/` |
| Reconnect backoff | 0–3 s / 3–10 s / 10–20 s | ship-go `hub/hub_connections_retry.go`; `SHIPReconnector.DefaultDelays` |
| Heartbeat check window | 2 min | eebus-go `cs/lpc/public.go` |

## Appendix B — Useful starting points per topic

| Topic | File |
|---|---|
| The SHIP messages, complete | `libs/ship-go/model/model.go` |
| The SHIP state machine states (0–39) | `libs/ship-go/model/types.go` |
| The hello state machine including prolongation | `libs/ship-go/ship/hs_hello.go` |
| The EEBUS JSON transformation | `libs/ship-go/ship/helper.go` |
| The double connection rule | `libs/ship-go/hub/hub_connections_registry.go` |
| The structure of the mDNS TXT record | `libs/ship-go/mdns/mdns.go` (around line 700) |
| Certificate/SKI/cipher suites | `libs/ship-go/cert/cert.go` |
| The SPINE datagram | `libs/spine-go/model/datagram.go` |
| The cmd choice + filters | `libs/spine-go/model/commandframe.go` |
| The partial update system | `libs/spine-go/model/UPDATE_SYSTEM_GUIDE.md` |
| Node management discovery | `libs/spine-go/spine/nodemanagement_detaileddiscovery.go` |
| Heartbeat | `libs/spine-go/spine/heartbeat_manager.go` |
| UseCaseBase | `libs/eebus-go/usecases/usecase/usecase.go` |
| LPC server/client | `libs/eebus-go/usecases/cs/lpc/`, `eg/lpc/` |
| OPEV | `libs/eebus-go/usecases/cem/opev/` |
| MPC server | `libs/eebus-go/usecases/mu/mpc/usecase.go` |
| The service assembly | `libs/eebus-go/service/service.go`, `api/configuration.go` |
| The interoperability examples | `libs/eebus-go/examples/{hems,evse,controlbox,ced}` |
| The SHIP specification 1.0.1 (PDF + XSD) | `docs/specs/SHIP SPINE/Technical Specifications/EEBus_SHIP_TS_Specification_v1.0.1-1/EEBus_SHIP_TS_Specification_v1.0.1/` (chapter 11 = EEBUS JSON, chapter 13.4 = the state machines) |
| The SHIP specification 1.1.0 (delta review) | `docs/specs/SHIP SPINE/Technical Specifications/EEBus_SHIP_TS_Specification_v1.1.0_public/EEBus_SHIP_TS_Specification_v1.1.0_public/` |
| The SPINE XSDs (the code generation source) | `docs/specs/SHIP SPINE/Technical Specifications/EEBus_SPINE_V1.3.0/EEBus_SPINE_V1.3.0_Final_hp/XSDs/` (76 files) |
| The SPINE PDFs | `docs/specs/SHIP SPINE/Technical Specifications/EEBus_SPINE_V1.3.0/EEBus_SPINE_V1.3.0_Final_hp/Documentation/` |
| The official partial update examples | `docs/specs/SHIP SPINE/Technical Specifications/EEBus_SPINE_V1.3.0/EEBus_SPINE_V1.3.0_Final_hp/ExampleXMLs/RestrictedFunctionExchange/` |
| The official test specifications (SHIP/SPINE/pairing) | `docs/specs/SHIP SPINE/Test Specifications/` (each a PDF + a parameter sheet XLSX) |
| The use case high level test specifications LPC/LPP/MGCP/MPC | `docs/specs/Grid/Test Specifications/` |
| The use case specifications grid / e-mobility / HVAC / inverter | `docs/specs/{Grid,E-Mobility,HVAC,Inverter}/Technical Specifications/` |
| The existing C# SHIP code | `libs/WWCP_EEBUS/WWCP_EEBUS_SHIP/` (Messages, DataStructures, PredefinedStrings) |
| The C# style template for TryParse/ToJSON + the license header | `libs/WWCP_EEBUS/WWCP_EEBUS_SHIP/Messages/ASHIPMessage.cs`, `…/DataStructures/Complex/ConnectionHello.cs` |
