# Working on EEBUSConformanceTests

This repository is the test bench for EEBUS (SHIP and SPINE): conformance
catalog, interoperability tests and simulations. The stack it primarily tests
is a repository of its own, the submodule `libs/WWCP_EEBUS`. Use English for
code, comments, documentation and commit messages.

## Find the right place

| Area | Where |
| --- | --- |
| Conformance test cases, catalog, test tool, parameter sheets | `EEBUSConformance/` (`Cases/`, `Catalog/`, `TestTool/`, `Parameters/`) |
| The same cases as NUnit tests | `Tests/EEBUSConformance_Tests` |
| Tests against foreign implementations | `Tests/EEBUSInterop_Tests` (`Peers/` starts them) |
| Simulations | `EEBUSSimulations/`, `Tests/EEBUSSimulations_Tests` |
| Command line runner `eebus` | `Apps/EEBUSCLI` |
| Generator of the SPINE model | `Apps/EEBUSModelGen` |
| SHIP, SPINE and use cases, with their unit tests | `libs/WWCP_EEBUS`: `WWCP_EEBUS_SHIP`, `WWCP_EEBUS_SPINE`, `WWCP_EEBUS_UseCases` |
| Go reference implementations | `libs/ship-go`, `libs/spine-go`, `libs/eebus-go` |
| Fork of eebus-go by evcc, a second peer for the interoperability tests | `libs/evcc-eebus-go` |
| Plan, protocol digest, status of the work packages | [WORKPLAN.md](WORKPLAN.md) |
| Architecture decisions | `docs/adr/` |
| Contradictions and defects found so far | [docs/spec-deviations.md](docs/spec-deviations.md) |

Read the section of WORKPLAN.md about your topic first. It is long: search it,
do not read all of it.

## Rules to keep

- **The specification decides for the conformance tests, the Go implementation
  for what goes over the wire.** Write every contradiction down in
  `docs/spec-deviations.md`, with what we do and why.
- **Never commit `docs/specs/`.** The EEBUS documents are licensed material and
  may be missing on this machine. If you could not check a rule against the
  document, say so. Do not make up a rule number or the wording of a test step.
- **Official test case identifiers stay as they are**: `TC_SHIP_*`,
  `TC_SPINE_*`, `ATC_*`. Our own cases are called `TC_OCC_*`.
- **A test of the stack against itself proves little about the wire.** If both
  sides share a mistake, it passes. Check the values on the wire, and test
  against a Go peer where there is one.
- **Do not edit generated files.** `WWCP_EEBUS_SPINE/Model/` is written by
  `Apps/EEBUSModelGen` from the official XSDs. Change the generator, or add
  behaviour in the partial classes below `WWCP_EEBUS_SPINE/Additions/`. See
  `docs/adr/0002-spine-model-generation.md`.
- **Never read the clock statically.** Everything which depends on time takes a
  `TimeProvider`, and tests advance a `FakeTimeProvider` instead of sleeping.
  Only a foreign peer runs in real time.
- **Do not change the Go submodules.** If a peer has a bug, work around it in
  the test and explain it there. Reporting it upstream is up to the maintainer;
  look first whether it is known, also in the fork of evcc.
- **No secrets in output.** The Go peers print their private key; use
  `GoPeer.WithoutKeys` for everything which may end up in a CI log.

## Build and test

You need the .NET 11 SDK. The submodules have to be checked out, on Windows
without `libs/devices` (see [README.md](README.md)).

```sh
dotnet build EEBUSConformanceTests.sln --configuration Release
dotnet build libs/WWCP_EEBUS/WWCP_EEBUS.sln --configuration Release
dotnet test  EEBUSConformanceTests.sln --no-build --configuration Release --filter "TestCategory!=Interop"
dotnet test  libs/WWCP_EEBUS/WWCP_EEBUS.sln --no-build --configuration Release --filter "TestCategory!=LocalNetwork"
```

- There are **two solutions**, and the first does not build the unit tests of
  the stack. With `--no-build` they would run from an old DLL and still be green.
- Warnings are errors in this repository.
- `Interop` needs Go and runs on Linux or inside WSL. Without Go the tests
  report themselves inconclusive, so a run on Windows says nothing about them:

  ```sh
  dotnet test Tests/EEBUSInterop_Tests --configuration Release --filter "TestCategory=Interop"
  ```

- `Loopback` uses real sockets on this machine and runs in the CI.
  `LocalNetwork` needs multicast and does not, not even where it is `Interop` as
  well: those tests run in the nightly and the drift run.
- Tests which need `docs/specs/` or a submodule that is not there are skipped.
  Look at the number of tests and not only at the colour.

## Submodules

- Change the stack in `libs/WWCP_EEBUS`, commit and push it there first, and
  then move the pin here. A pin to a commit which was not pushed breaks every
  other checkout.
- `ci.yml` and `nightly.yml` build the pins. `upstream-drift.yml` builds the
  upstream branches: `master` for the .NET repositories, `dev` for ship-go,
  spine-go and eebus-go, `rollup` for evcc-eebus-go. Move pins after a green drift run.
- A new dependency of Hermod, Styx or WWCP_Core has to become a submodule here
  and in the checkout steps of all three workflows, and a sibling checkout in
  the workflows of WWCP_EEBUS.
- `libs/devices` is always incomplete on Windows, as one of its paths contains
  a colon. Read it with `git -C libs/devices show HEAD:<path>`.

## Style

Follow the code around you: framework type names (`String`, `UInt32`,
`Boolean`), aligned columns, `#region` blocks, parameters of public members in
PascalCase, XML documentation which explains the why. New files start with the
Apache 2.0 header of the existing ones. Keep the line endings and the byte order
mark of a file you edit.

## Prepare the change

- Add a test that fails without the change, and see it fail.
- Update what the change makes wrong: the status and the test counts in
  WORKPLAN.md, README.md, and `docs/spec-deviations.md` for a finding.
- Stage files by name. Do not commit or push without being asked to.
- State which checks you ran, with the numbers, and which you left out.
