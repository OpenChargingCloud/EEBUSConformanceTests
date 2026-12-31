# Findings: where the specification, the XSDs and the reference implementation disagree

This is the running list of contradictions found while building the stack — between the EEBUS
specification documents, the official XSDs, and the Go reference implementation
([enbility](https://github.com/enbility)), which is the stack proven in certification.

The rule of this repository (WORKPLAN.md § 1.2): where a document and the Go behaviour
contradict each other, **the Go behaviour decides for wire compatibility** and **the
specification decides for the conformance tests**. Every such case is written down here, with
what we do and why.

It is modelled after `libs/ship-go/docs/SPEC_COMPLIANCE.md`.

---

## SPINE

### S1 — `SupplyConditionThresholdRelationListDataType` serialises its entries under the type name

*Found: 2026-07-26 (WP06a), spine-go `model/supplyconditions.go`.*

The XSD is unambiguous:

```xml
<xs:complexType name="SupplyConditionThresholdRelationListDataType">
    <xs:sequence>
        <xs:element maxOccurs="unbounded" minOccurs="0" ref="ns_p:supplyConditionThresholdRelationData"/>
    </xs:sequence>
</xs:complexType>
```

so the JSON property is `supplyConditionThresholdRelationData`. spine-go writes

```go
SupplyConditionThresholdRelationData []SupplyConditionThresholdRelationDataType `json:"SupplyConditionThresholdRelationDataType,omitempty"`
```

— the name of the *type*, capitalised, instead of the name of the element. Every other list type
of the same file follows the XSD, so this is a copy and paste slip rather than a decision.

**What we do:** follow the XSD. The generated model uses `supplyConditionThresholdRelationData`.

**Consequence:** a partner built on spine-go cannot read our `supplyConditionThresholdRelationListData`
and we cannot read theirs. No use case we implement uses this function, so nothing is blocked;
should that change, this is where to look first. The deviation is pinned in
`SPINEModelTests.knownDeviations`, which fails once spine-go agrees with the XSD again, so the
entry cannot rot.

### S2 — spine-go accepts `electricalConnectionCharacteristicData` as a payload

*Found: 2026-07-26 (WP06a), spine-go `model/commandframe.go`.*

`CmdType` of spine-go carries a field `electricalConnectionCharacteristicData`. The XSD does not
list that element in `DataChoiceGroup`, and `FunctionEnumType` knows only
`electricalConnectionCharacteristicListData`: the element is the *entry* of that list, not a
payload of its own.

**What we do:** follow the XSD — `CmdType` carries the list only. Reading is unaffected (nobody
sends a payload which is not a function); only a partner deliberately sending the single entry
would be refused, and doing so is not allowed by the specification.

Pinned in `SPINEModelTests.knownGoOnlyProperties`.

### S3 — an empty list arrives as `{}`

*Found: 2026-07-26 (WP06a), spine-go `spine/testdata/nm_detaileddiscovery_emptyarray.json`.*

Not a contradiction but a property of the format, noted here because it looks like a bug in a
datagram dump: SHIP TS 1.0.1, chapter 11 turns every JSON object into an array of objects with
one property each, and the transformation back cannot tell an object which had no properties
from an array which had no entries. An empty list therefore arrives as `{}`.

**What we do:** `SPINEJSON` reads `{}` where a list is expected as the empty list, and writes
the ordinary `[]`. A non-empty object where a list is expected stays an error.

### S4 — a partial filter with selectors reaches one entry and one incoming item in spine-go

*Found: 2026-07-26 (WP06c), spine-go `model/update.go`, `copyToSelectedData`.*

SPINE 1.3.0, Table 6 describes the combination "partial filter with `<SELECTORS>`" as:

> `<SELECTORS>` specify **locations** (specific identifiable list items) […] where `<FUNCTION>`
> data is added or modified. `<FUNCTION>` SHALL NOT use identifiers.

Locations, in the plural — the whole point of the combination is that a selector may name
something which is not an identifier (5.3.4.7.1: "some `<SELECTORS>` also provide other search
criteria") and then selects every entry which matches. spine-go applies the update to the first
matching entry only (`break` after the first `SelectorMatch`) and reads only the first entry of
the incoming list (`&newData[0]`).

**What we do:** apply every stated item to every selected entry, and never append — the
specification adds "`<SELECTORS>` SHALL match with already existing locations. Therefore, it is
not possible to add new list entries to a list with identifiable list items with this
combination."

**Consequence:** where a partner selects several entries at once, spine-go changes one of them
and we change all of them. None of the 29 official examples uses the combination, and no use
case we implement sends it, so this is a difference to know about rather than a blocker. Held by
`SPINEUpdateTests.SelectorsOfAPartialFilter_ChangeEveryEntryTheySelect`.

### S5 — spine-go never adds a list entry on a write from a remote device

*Found: 2026-07-26 (WP06c), spine-go `model/collection_operations.go`, `Merge`.*

The merge of spine-go appends an entry which was not there before only when the update is a
local one:

```go
if !exist && !remoteWrite {
    // only local updates can append data
    result = append(result, s2Item)
}
```

SPINE 1.3.0 devotes an example to exactly the opposite: `EEBus_SPINE_Spec_Example_RFE_W-A-Y_1-1-01.xml`,
listed in Table 21 under *"Classifier: write — List, list entry affected — Adding content"*, with
the rules "identifier must not be present before" and "identifier must be declared in
`<FUNCTION>`". A client adding a load control limit or a setpoint is the ordinary case of the
LPC and OPEV use cases.

**What we do:** follow the specification and add the entry. Whether a client may add anything at
all is a question of the feature's `possibleOperations` and of the use case, one layer above the
data model — this layer answers only what the data itself says (see S6).

Held by `SPINERestrictedFunctionExchangeTests.Write_AddsANewListEntry`.

### S6 — a refused partial write is applied in part by spine-go

*Found: 2026-07-26 (WP06c), spine-go `model/update.go`.*

SPINE 1.3.0, 5.3.4.2 closes the section on write combinations with:

> In general, a write operation with restricted function exchange SHALL ONLY be executed by a
> server if it can execute the received operation completely.

spine-go changes every entry it is allowed to change, skips the ones it is not, and returns
`false` afterwards; the caller in `spine/function_data.go` turns that into an error result, but
the data has already been changed. A client which receives the error and reads the function back
therefore finds a state which is neither the old one nor the one it asked for.

**What we do:** work on a copy and keep it only when every part of the command was allowed. A
refused write answers with the data exactly as it was.

Held by `SPINEUpdateTests.ARefusedWrite_ChangesNothingAtAll`.

### S7 — which property permits a remote write is not in the XSDs

*Found: 2026-07-26 (WP06c).*

Three data types of SPINE carry a boolean which decides whether another device may change
them — `LoadControlLimitDataType.isLimitChangeable`, `DeviceConfigurationKeyValueDataType.isValueChangeable`
and `SetpointDataType.isSetpointChangeable`. In the XSD they look like any other optional
boolean; that they gate writes is stated in the text of the resource specification.

**What we do:** the same as for the identifiers (ADR 0002, decision 9) — take them from the
`eebus:"writecheck"` struct tags of spine-go, where they are curated and proven in
certification, and emit them as `[EEBUSWriteCheck]`. The fixture carries them, so the model
tests hold them in place without spine-go being present
(`SPINEUpdateTests.TheWriteMarks_AreThoseOfTheGoReferenceImplementation`).

### S8 — spine-go drops the selectors of a read when the partner cannot do partial *writes*

*Found: 2026-07-26 (WP08), eebus-go `features/client/feature.go`, `requestData`.*

Before sending a restricted read, the helper of eebus-go removes the selectors and elements when
the partner cannot answer them:

```go
// remove the selectors if the remote does not allow partial reads
// or partial writes, because in that case we need to have all data
if selectors != nil && (!op.ReadPartial() || !op.WritePartial()) {
    selectors = nil
    elements = nil
}
```

The comment says "partial reads or partial writes", and so does the code — but whether a partner
can answer a *read* partially is `possibleOperations.read.partial` alone. A device which offers a
partial read and no partial write is asked for everything, every time.

**What we do:** `UseCaseFeature.RequestData` looks at the read flag only. The reason for dropping
them at all is right and worth keeping: SPINE 1.3.0, 5.3.4.5 lets a server ignore a restriction it
does not support and answer in full, so sending a filter it will ignore is noise.

**Consequence:** where a partner offers a partial read but no partial write, we ask for the part
and spine-go asks for everything. Both get a valid answer; ours is smaller. Held by
`UseCaseFrameworkTests.APartialReadIsNotAskedOfAPartnerWhichCannotAnswerIt`.

---

## Use cases

### U1 — the EVCC specification spells `communicationsStandard` two different ways

*Found: 2026-07-26 (WP09/5),
`EEBus_UC_TS_EVCommissioningAndConfiguration_V1.0.1.pdf`.*

The document contradicts itself about the name of the configuration key which carries the
standard a car speaks to a charging station — the key which decides whether half the e-mobility
family is usable with that car at all:

| Where | Spelling |
|---|---|
| Table 6, "Content of Function `deviceConfigurationKeyValueDescriptionListData` at Actor EV" | `communicationStandard` |
| Table 13, the same content as a specialization at Actor CEM | `communicationStandard` |
| Section 3.4.2.2, the selector a client is told to read the description with | `communicationsStandard` |

The SPINE resource specification has `communicationsStandard`, and so do spine-go
(`model/deviceconfiguration.go`) and eebus-go — so the field, which was built against the
certified stack, has the plural.

**What we do:** we **send** `communicationsStandard`, per the conflict rule. A client of ours
**accepts either** (`EVCommissioningAndConfiguration.CommunicationStandardKeys`), because a car
built literally from the content tables is a car which exists and a manager which did not
recognise its key would conclude that it does not know what the car speaks — and therefore that
no further use case is possible with it.

**Consequence:** a conformance test for this key has to accept both spellings from a device under
test and cannot treat either as a defect. Held by
`EVCCTests.Scenario2_TheKeyIsSpelledTheWayTheResourceSpecificationSpellsIt` and
`EVCCTests.Scenario2_ACarSpellingItTheOtherWayIsStillUnderstood`.

---

### U2 — EVSOC names its client actor `MonitoringAppliance`, eebus-go announces `CEM`

*Found: 2026-07-26 (WP09/5), `EEBus_UC_TS_EVStateOfCharge_V1.0.0_RC1_public.pdf` section 3.2.2
vs. `eebus-go/usecases/cem/evsoc/usecase.go`.*

The specification says the watching side "SHALL be denoted as `MonitoringAppliance`" in the use
case discovery. eebus-go registers it as `model.UseCaseActorTypeCEM`.

This is the same shape as the OPEV actor question (specification `EnergyGuard`, eebus-go `CEM`),
and note that it is *not* general: EVCEM's chapter 2 calls its client the "Energy Guard" but its
section 3.2.2 says the wire says `CEM`, so there the two agree and there is nothing to reconcile.

**What we do:** our EV accepts both actors, and our appliance announces `MonitoringAppliance` by
default or `CEM` on request (`EVSOCMonitoringAppliance(AnnounceAsCEM: true)`). Carried by
`MonitoringProfile.AlsoKnownAsClientActor`.

**Consequence:** the conformance catalog checks the specification's name; the interoperability
suite has to expect the other one. Held by `EVSOCTests.TheWatchingActorGoesByTwoNames`.

---

### U3 — the EVSECC actor of the Porsche PMCC is `EV`

*Found: 2026-07-26 (WP09/5), noted in `eebus-go/usecases/cem/evsecc/usecase.go`
("The Porsche PMCC devices use this actor for this use case incorrectly").*

Not a contradiction between documents but between a document and a shipped product: the
specification's actor for the EVSE commissioning use case is `EVSE`, and the PMCC announces `EV`.

**What we do:** the same as eebus-go — accept it, and say so. `EVSECCEnergyManager` takes
`StrictActor` for the case where a test wants the letter of the specification. Held by
`EVSECCTests.AStationWhichAnnouncesTheWrongActorIsStillAccepted`.

---

### U4 — `incentiveTable` has no primary key, so it cannot be written partially

*Found: 2026-07-26 (WP09/6), `EEBus_UC_TS_CoordinatedEVCharging_V1.0.1.pdf` Table 11 against
SPINE 1.3.0, 5.3.4.1.*

Not a contradiction between documents but a consequence worth writing down, because it changes what
a client may send.

The CEVC content tables mark every element of `incentiveTableData` with `\W` — a client writes all
of it — and the tables are written in the same style as every other list function in the family,
where a partial write addressed by the primary identifier is the norm and the general implementation
guideline § 3.1 actively asks for one ("in cases where not all Elements are writeable by a client
[…] the client SHALL use RFE for the write command").

But `incentiveTable` is not that kind of list. Its identity sits *inside* the entry, in
`tariff.tariffId`, and the entry itself carries no key — so SPINE 1.3.0, 5.3.4.1 allows "only the
exchange of the complete list". Our update engine refuses a partial write of it, correctly, with
exactly that sentence.

**What we do:** `CEVCEnergyBroker.WriteIncentives` writes the incentive table **in full**, and says
why in a comment. Everything else in the use case is written partially as usual.

**Consequence:** a conformance test must not treat a full write of `incentiveTableData` as a
violation of the guideline's "use RFE" rule, and must not expect a device to accept a partial one.
Held by `CEVCTests.Scenario3_TheBrokerWritesPricesIntoTheTariffTheCarDescribed`.

---

### U5 — the Porsche PMCC announces every use case under the actor `EV`

*Found: 2026-07-26 (WP10), by replaying
`libs/devices/porsche/mobile-charger-connect/usecase-data.json` through
`sim device-replay`.*

Finding U3 recorded that the PMCC announces the **EVSE commissioning** use case
as the actor `EV`. Replaying the recording rather than reading about it shows
that this is not one mistake but a policy: the device puts **all eight** of its
use cases under a single `useCaseInformation` entry with `actor: "EV"` —
including `evseCommissioningAndConfiguration` and `evChargingSummary`, both of
which the specifications place at the EVSE.

| Use case | Actor per specification | Actor announced |
|---|---|---|
| `evCommissioningAndConfiguration` | EV | EV |
| `measurementOfElectricityDuringEvCharging` | EV | EV |
| `optimizationOfSelfConsumptionDuringEvCharging` | EV | EV |
| `overloadProtectionByEvChargingCurrentCurtailment` | EV | EV |
| `coordinatedEvCharging` | EV | EV |
| `evStateOfCharge` | EV | EV |
| **`evseCommissioningAndConfiguration`** | **EVSE** | EV |
| **`evChargingSummary`** | **EVSE** | EV |

**What we do:** we tolerate it where there is a precedent to follow and not
otherwise. `EVSECCEnergyManager` accepts `EV` as well as `EVSE`, because
eebus-go does and documents why (U3). `EVCSEnergyBroker` accepts only `EVSE`,
because the EV charging summary has no reference implementation and inventing a
tolerance from one device's recording would be guessing at what the field does.

**Consequence:** an energy manager built strictly to the specification can name
a PMCC and read its charging summary from neither. The replay names that
situation for what it is — "implements *X* but found no partner for it, the
device announced it under an actor this side does not accept" — rather than as
a gap in the implementation, because the two have different owners. Held by
`SimulationTests.DeviceReplay_TheReportNamesAnActorMismatchAsSuch`.

---

## SHIP

### H1 — the cipher suites of chapter 9.1 do not cover TLS 1.3

*Found: 2026-07-25 (WP02), see `docs/adr/0001-tls-cipher-suites.md`.*

SHIP TS 1.0.1 chapter 9.1 predates TLS 1.3 and names two TLS 1.2 cipher suites. TLS 1.3 moved
its suites into a namespace of their own, so pinning exactly those two leaves TLS 1.3 without
any suite at all, and .NET/OpenSSL then refuses every connection rather than simply not
negotiating TLS 1.3.

**What we do:** the cipher suites policy is the union of chapter 9.1 and the TLS 1.3 suites; the
Go reference implementation arrives at the same result because Go applies
`tls.Config.CipherSuites` to TLS 1.2 and below only. `SHIPTLS.CipherSuites` keeps quoting the
specification alone. Details and the platform differences are in the ADR.

---

## Conformance catalog

Findings of WP11, where running the official test specifications against this stack turned up a
disagreement rather than a bug of ours. The bugs it turned up are in the section below.

### C1 — resolved: the double connection rule of SHIP 12.2.2 and the one everybody implemented

*Found: 2026-07-26 (WP11), `TC_SHIP_CONN_001`. Resolved: 2026-12-30.*

SHIP TS 1.0.1 chapter 12.2.2 resolves two simultaneous connections to the same partner by SKI:
the node with the larger value **keeps the most recent connection** and closes the others.

ship-go did something else and kept the connection *initiated by* the higher SKI. We followed it,
as each side would otherwise have kept a different connection, and let `TC_SHIP_CONN_001` fail
on purpose. On 2026-08-02 ship-go changed to the rule of the specification
([#96](https://github.com/enbility/ship-go/pull/96), released with 0.7.0 on 2026-11-30), and so did
the fork of evcc. From then on it was us who made both connections disappear: with the old
rule 12 of 40 runs of `DoubleConnectionTests` failed, and in 7 of them nothing was left.

**What we do:** the rule of the specification. The node with the bigger SKI keeps the most recent
connection. The one with the smaller SKI uses the most recent one as well but closes nothing for
3 seconds; if the partner closes the one in use, it goes back to the other. `TC_SHIP_CONN_001`
passes, and there is no `KnownDeviation` left in the catalog.

**With a ship-go before 0.7**, which is still in the field, one case needs care: we have the bigger
SKI, and its connection arrives after ours. It drops its own one before it has said anything. So we
close the older connection only when the partner has begun the SHIP handshake on the new one, or has
kept it open for a second. The second half is for the fork of evcc: with the smaller SKI it says
nothing on its new connection and waits 3 seconds for us to close the older one. Both are pinned
by `SHIPNodeTests` (`AConnectionThePartnerDropsAtOnce_DoesNotReplaceAnother`,
`AConnectionThePartnerKeepsSilentlyOpen_ReplacesTheOther`); the first was not tested against an old
ship-go.

**What remains:** ship-go, unlike the fork of evcc, does not wait when it has the smaller SKI, but closes the older connection
itself. If two connections cross so closely that each side sees another one as the most recent, both
can still disappear when we have the bigger SKI. ship-go describes this as open in its own code.

**Not verified against the document:** `docs/specs` was not at hand. The rule and the 3 seconds
are taken from the quotations of chapter 12.2.2 in `hub/hub_connections_registry.go` of ship-go.

### C2 — TC_SHIP_HELLO_001/002/004 expect a server to start the protocol handshake

*Found: 2026-07-26 (WP11).*

The three hello cases run with the device as SHIP **server** and end with "the DUT sends an SME
protocol handshake message". A server cannot: the three way handshake of chapter 13.4.4.2 begins
with the *client's* `announceMax`, and `TC_SHIP_PROT_001` — same role, same phase — says so
outright ("the DUT SHALL wait for the client's announceMax message"). ship-go waits here as
well.

**What we do:** the test tool, which is the SHIP client in these cases, sends its own
`announceMax` and then verifies what the step means — that the device left the hello phase and
answers within the protocol handshake. Sending it is the tool's own next step rather than an
automatic reply, so `PRE_SHIP_Manual_Message_Handling` does not forbid it. The reading is
written into `TC_SHIP_HELLO_001.EnteredProtocolHandshake`.

---

## Wire format bugs found in our own earlier code

Not deviations of anybody else's — kept here because the tests which found them are the reason
this repository exists (WORKPLAN.md § 0):

1. `messageProtocolHandshake.formats` was serialised as a flat array instead of the complex type
   `{"formats":{"format":[…]}}` (XSD `MessageProtocolFormatsType`).
2. The access methods **response** used the element `accessMethodsRequest` instead of
   `accessMethods` — which made the handshake loop forever.
3. `connectionClose.reason` was read from the JSON property `"dns"` (copy and paste).

Found by the official test specifications in WP11, all four in the stack (`libs/WWCP_EEBUS`):

4. **A server dropped an invalid CMI message without answering it** (`TC_SHIP_CMI_001`,
   `TC_SHIP_CMI_005`). Chapter 13.4.3 has the server send its own CMI message — "message type 0,
   CmiHead 0 is all I speak" — *and then* close. Closing silently leaves the client unable to
   tell an incompatible partner from a broken network. Fixed in
   `SHIPConnection.RefuseCmiAsync`.
5. **The data exchange state refused every SME control message** (`TC_SHIP_AM_001`,
   `TC_SHIP_MSG_003`, `TC_SHIP_AMDATA_001`/`003`). An access methods request may arrive at any
   time while the connection lives (13.4.6), and answering it is mandatory (`SHIP-TS-ACC-01`) —
   the connection instead treated it as an unexpected message and closed. Five test cases failed
   on the same line.
6. **SPINE data arriving during the access methods exchange was refused as well**
   (`TC_SHIP_AMDATA_002`), against the implementation guideline § 2.1, which says outright that
   incoming SPINE messages are passed to the application immediately even while an access
   methods query is pending. Now they are, and what the application answers is queued until the
   one state in which SHIP data may be sent.
7. **A binding to the primary node management feature was accepted** (`TC_SPINE_BIND_001`).
   SPINE 7.3.1 gives that feature the role "special", which cannot be bound — and a binding to
   it is a licence to write into the very place where the device keeps its topology, its
   bindings and its subscriptions. Fixed in `SPINENodeManagement.HandleRelationCall`.

Found by the four use case high level test specifications in WP11b, all six in the stack:

8. **A limit which was refused did not move the state machine** (`ATC_LPC_COM_PT_CSTransition1_001`,
   `…_CSTransition8_001`, `…_CSTransition11_001`, and the same three under `ATC_LPP_*`). A value
   below zero was rejected *before* `PowerLimitationStateMachine.LimitWritten` ever saw it, so
   the controllable system stayed where it was. Rules 902, 918 and the transitions 1, 8 and 11
   say the opposite, and the reason is worth stating: what ends "init", the failsafe state and
   "unlimited/autonomous" is not a *usable* limit, it is the proof that an energy guard is
   there at all. A device which refuses the value and stays in its failsafe state has taken the
   one message which shows it is not alone and concluded from it that it is. Fixed in
   `APowerLimitationControllableSystem.ApproveLimit`.
9. **…and in the two controlled states it moved the state machine when it should not have**
   (`ATC_*_COM_NT_CSLimited_001`). The mirror image of finding 8, and a separate rule: in
   "limited" and "unlimited/controlled" the energy guard is already known to be there, so
   rejecting a limit changes nothing (rules 907/1 and 907/2). The state machine had folded
   "the guard deactivated the limit" and "the limit could not be applied" into one condition, so
   an inapplicable value silently unlimited a limited device. Fixed in
   `PowerLimitationStateMachine.LimitWritten`.
10. **Rule 037 was not implemented at all** (`ATC_*_COM_PT_CSConnection_002`/`_004`,
    `…_CSFS_001`/`_003`, `…_NT_CSUnlAuto_001` — ten cases across the two use cases). In "init",
    the failsafe state and "unlimited/autonomous", commands on any data point *other* than the
    limit are evaluated only after a heartbeat and a following limit. The failsafe values are
    what a device falls back on when everything else has failed, so letting an unproven partner
    rewrite them hands over the one number which was supposed to be safe. Fixed in
    `APowerLimitationControllableSystem.ApproveConfiguration`.
11. **A rejected failsafe duration left the old value in place** (`ATC_*_COM_PT_CSConnection_005`
    and `…_008`). Rule 022/5: having refused a duration longer than it accepts, the controllable
    system SHALL move to its own maximum. Refusing and changing nothing leaves the energy guard
    believing a number the device never confirmed, and the two of them then disagree about how
    long a failsafe state would last.
12. **The controllable system never sent the heartbeat it declares** (`ATC_*_COM_PT_CSHeartbeat_001`).
    Table 21 lists `deviceDiagnosisHeartbeatData` among its server data and rule 006/032 asks for
    one at least every 60 seconds; the feature and the function existed and nothing ever wrote
    them. An energy guard watching it would have concluded the appliance had died. Fixed by
    giving `APowerLimitationControllableSystem` a `SPINEHeartbeat` of its own.
13. **A value marked "out of range" or "error" was read as if it were good**
    (`ATC_MGCP_SCE*_NT_MA*` and `ATC_MPC_SCE*_NT_MA*` — 26 cases). MPC 2.5.2 and MGCP 2.6.2 both
    say such a value SHALL be ignored by the monitoring appliance; `AMonitoringAppliance.Readings`
    returned a list of numbers without looking at their state. A meter which knows its reading is
    wrong and says so has done its job — an energy manager which takes the number anyway has
    turned a detected fault into an undetected one. Fixed there.

Two more things the use case specifications asked for and this stack did not do at all, now
implemented rather than reported: the energy guard introduces itself with a heartbeat and a
following limit whenever it (re)discovers a controllable system (rule 913, `AnnounceTo`), and a
monitored device can publish a measurement together with the state of that measurement
(`AMonitoredDevice.Set`, `MeasurementValueStateType`) — without which finding 13 could not have
been detected from the outside at all.

Found on 2026-12-28 by reading what eebus-go had fixed on its side between our two pins
(`425d52f6` to `afed325c`), and then asking the same of this stack. Neither was visible to the
conformance suite: the first is a rule no test case checks, and the second sat behind eighteen
cases our own parameter sheet declared not applicable. The specification passages below are
quoted from eebus-go #262 and #263, because `docs/specs` was not at hand.

14. **A feature type occurred twice on one entity.** The SPINE Protocol and Resource Guidelines
    1.0.0, § 3.4, say "each featureType SHALL occur at most once per Entity", with no exception for
    the role. Both actors of LPC and LPP had a `DeviceDiagnosis` client next to a
    `DeviceDiagnosis` server, and so had a car with a sleep mode and an energy manager for a
    charging station; a limited energy manager which also monitors had `DeviceConfiguration` and
    `ElectricalConnection` twice as well. The code knew the rule and read it per role, because
    "the certified Go implementation does the same" - until a certification flagged it there.
    Every use case now acts through one client feature of the type `Generic`
    (`AUseCase.ClientFeature`); the server features are unchanged. Pinned by
    `FeatureTypesPerEntityTests`.
15. **The voltage between two phases was neither written nor read correctly.** MPC and MGCP
    describe it with two elements, `acMeasuredPhases` and `acMeasuredInReferenceTo`: a to b, b to c
    and c to a (MPC-041/4 to /6). `AMonitoredDevice` would have written the pair into the first and
    "neutral" into the second, had any device offered such a voltage; none did.
    `AMonitoringAppliance` ignored the second element, and that half was live: a meter which
    reports 400 volts from c to a had them read as a voltage of phase C. Fixed in both, with
    `PhasePairs` as the one place which knows the two spellings. `MPCMonitoredUnit` and
    `MGCPGridConnectionPoint` take a `VoltageBetweenPhases` now, so the eighteen cases run - and
    pass.

Found on 2026-12-28 by connecting this stack to another implementation for the first time: the
`controlbox` example of eebus-go, over real TLS and SHIP (`ControlBoxTests`). All three had been
invisible because every SPINE test ran over a loopback, where both devices know each other from
the start, an answer is there before the question returns, and no cable can be pulled.

16. **A partner which spoke first stayed "Generic".** A datagram from a feature we do not know yet
    is accepted, and the feature remembered under a placeholder type. The detailed discovery then
    filled in its functions and left the type, the role and the device address as they were.
    eebus-go asks first, so its node management was remembered as `Generic`, our subscription
    named that type, and it was refused: "found feature NodeManagement is not matching required
    type Generic". The discovery now decides all of it, and node management is recognised by its
    address. Pinned by `SPINENodeManagementTests.ADeviceWhichSpeaksFirst_IsKnownForWhatItIsAfterwards`.
17. **The energy guard waited for answers only it could receive.** Rule 913 has it announce itself
    to every controllable system it discovers. It did so from within the handling of a datagram,
    and waited for the answers, which over a real connection are handled by that same thread: every
    discovery of a controllable system stood still until the response timeout of ten seconds was
    over. It is no longer waited for, and limits are written one at a time instead, so that an
    announcement cannot overtake a new one.
18. **A connection which broke was never given up.** `SHIPWebSocketEndpoint` did not tell the SHIP
    connection when its network connection was gone. The node kept it for as long as it ran, and
    a partner which came back was treated as a double connection: depending on which side had the
    larger SKI, it was refused. Pinned by
    `SHIPWebSocketEndpointTests.ABrokenNetworkConnection_IsNoticedByBothSides` and
    `SHIPNodeTests.ALostTransport_MakesRoomForTheNextConnection`.

Found on 2026-12-29 by letting the same `controlbox` limit what our charging station feeds into the
grid (`ControlBoxProductionTests`). The first had been invisible because both of our sides had it
wrong in the same way, and so had the conformance suite, which checked the rule we had made up.

19. **The production limit had the wrong sign on the wire.** In LPP the limit itself is a negative
    number or zero ([LPP-011]), because produced power is; the failsafe limit and the nominal maximum
    are positive ([LPP-010]). This stack sent it as a positive number and refused every correct one:
    no foreign energy guard could have limited our production, and none of our limits would have
    been understood. Limits remain magnitudes everywhere in the API, and
    `PowerLimitationProfile.ToWire`/`FromWire` are the one place which knows the sign. In the
    conformance suite rule 035/1, the test tool and the step texts of LPP were corrected with it.
    Pinned by `LPPTests.TheLimitIsNegativeOnTheWire_AndNothingElseIs` and
    `LPPTests.ALimitWithTheSignOfConsumption_IsRefused`.
    <br>**Not verified against the document:** `docs/specs` was not at hand. The evidence is
    eebus-go, whose control box sends -100 W, and
    [its issue 188](https://github.com/enbility/eebus-go/issues/188); the quotations of [LPP-010] and
    [LPP-011] in [its pull request 394](https://github.com/enbility/eebus-go/pull/394); the
    [EEBus add-on of openHAB](https://www.openhab.org/addons/integrations/eebus/); and the negative
    APPL values of the official parameter sheet, which we had noticed and explained away. The exact
    wording of rule 035/1 and of the test steps should be compared once the documents are back.
20. **Two nominal maxima on one entity, and both use cases took the first.** On a device which is
    limited in both directions, `LPPControllableSystem.ConsumptionNominalMax` read and overwrote the
    value of LPC, and the energy guard of LPP asked for the maximum of consumption. Pinned by
    `LPPTests.BothUseCasesCanRunOnOneDeviceAtOnce`.

Found on 2026-12-30 by letting the `controlbox` connect to us instead of the other way round
(`ControlBoxConnectsToUsTests`). It is told our SKI and nothing else, and finds the rest via mDNS.
Every test before had connected to `localhost`, or had been the one who connects.

21. **Nobody could connect to us.** `SHIPWebSocketEndpoint` did not say which address to listen on, and
    Hermod's `ATCPServer` then takes `localhost`. Our announcement named the right address and port,
    and whoever followed it was refused. It listens on all addresses now, and takes an `IPAddress`
    for whoever wants less. Pinned by
    `SHIPWebSocketEndpointTests.AnEndpoint_IsReachableFromTheNetwork`.
22. **Our announcement asked everybody to forget the other SHIP nodes.** All of our mDNS records had the
    cache flush bit set. The PTR record must not: its name, `_ship._tcp.local`, is shared by all SHIP
    nodes, and RFC 6762, chapter 10.2, reserves the bit for records only one responder can have.
    Noticed while reading the code for finding 21; the mDNS client of ship-go does not look at
    the bit, so no test against it would have shown it. Pinned by
    `SHIPMDNSTests.OnlyRecordsOfOurOwn_AskForACacheFlush`.

Found on 2026-12-30 by having the control box and our station connect to each other
(`DoubleConnectionTests`), next to the outdated rule of C1.

23. **A close for the reason "unspecific" was an error.** `ConnectionCloseReasons.TryParse` only knew
    "removedConnection". ship-go gives the other reason when it closes one of two connections; we
    took its message for a broken one and did not confirm it. Pinned by
    `SHIPMessageRoundtripTests.CloseMessage_Roundtrip`, which now tries every reason.
24. **We told the partner that it was no longer known.** The older of two connections was closed for the
    reason "removedConnection", which according to ship-go means that the partner was removed from
    the known devices. It is "unspecific" now, and `SHIPNode.OnDisconnected` is no longer raised for
    a partner which is still connected.

Found on 2026-12-31 by letting our station find the control box (`WeFindTheControlBoxTests`). The test
passed, but only because the control box ran on the same machine: we had called it by its name.

25. **We forgot the addresses of others right after we had learned them.** Before a responder announces
    a name, it asks whether somebody else is using it (RFC 6762, chapter 8.1). That query has the SRV
    and TXT record in it, but no address, and `SHIPMDNSDiscovery` took it for an announcement. The
    library ship-go uses sends three of them. What was left was a host name ending in ".local", which
    not every machine can resolve. Queries are no announcements any more, and a response without
    addresses leaves those of the same host as they were. Pinned by
    `SHIPMDNSTests.AskingWhetherANameIsFree_IsNoAnnouncement` and
    `AResponseWithoutAddresses_DoesNotForgetThem`.

One more thing, not in this stack: the `controlbox` example sends its production limit only to a
device which also supports LPC. `sendProductionLimit` asks `uclpc` for the available scenarios where
it means `uclpp`. The test works around it by offering both, LPC first. This was known:
[enbility #336](https://github.com/enbility/eebus-go/issues/336) was closed there as not planned and
corrected in the [fork of evcc](https://github.com/evcc-io/eebus-go/issues/90), whose control box limits
a device which only knows LPP (`ControlBoxOnlyProductionTests`).
