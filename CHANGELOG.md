# Changelog

## 0.7.0 — specification 1.5 (draft), driver channels

- Spec: the channel vocabulary (section 5) gains a driver group: `driver_heart_rate` (bpm), `driver_rr_interval` (s,
  an explicit channel with one sample per beat), `driver_core_temp` and `driver_skin_temp` (°C), `driver_spo2` (%) and
  `driver_respiration_rate` (1/min); `bpm` joins the practical unit exceptions. Every channel whose id starts with
  `driver_` is personal health data (section 5.2): writers should only include it with the user's consent, and a tool
  that publishes or shares files should remove it unless the user chooses otherwise; `drivers` in the `.runmeta` says
  whose data it is at each moment; a channel computed from a personal channel is personal too and should be declared
  with `"personal": true`. The channel record gains an optional boolean `personal` (section 3.2) that marks a
  custom channel as personal data; `driver_` channels are personal even without it. A reader ignores a `personal` that
  is not a boolean, as it does a malformed `derivedFrom` (section 4 now names both). `expected.json` of `valid` accepts
  `personal`, the list of personal channels (section 9).
- Schema: `personal` in the channel record of `runlog.schema.json`.
- Library: `ChannelDef.Personal` (read and written; written only when true), `ChannelIds` with the six driver ids,
  `DriverPrefix` and `IsPersonal(string)` / `IsPersonal(ChannelDef)`; the writer emits `orf` 1.5.
- Conformance: `driver-channels`, `custom-personal` and `custom-personal-malformed-ignored` in `conformance/valid/`.

## 0.6.1 — specification 1.4 (draft), optional track in conditions

- Spec: in `conditions`, `track` is optional. An entry MUST contain `source` and at least one of `track`, `weather`,
  `light`, `airTemp` and `trackTemp`; an entry with none of them is malformed, so a reader ignores the whole field. The
  specification version stays 1.4 (draft).
- Schema: a `conditions` entry requires `source` and at least one of the five values.
- Library: `ConditionInterval(S, E, Source, Track?, Weather?, Light?, AirTemp?, TrackTemp?)` (`Track` is nullable and
  follows `Source`), `ConditionInterval.HasValues`; `RunMetaFile.Write` throws `ArgumentException` for an interval
  without values.
- Conformance: `conditions-light-only`, `conditions-without-track` and `conditions-source-only-ignored` in
  `conformance/runmeta/valid/`.

## 0.6.0 — specification 1.4 (draft), conditions

- Spec: the companion file `.runmeta` gains `conditions` (section 8): non-overlapping, half-open intervals with the
  state of the track (`dry`, `damp`, `wet`), optional `weather` (`clear`, `cloudy`, `rain`, `snow`, `fog`) and `light`
  (`day`, `dusk`, `night`), optional `airTemp` and `trackTemp` in °C, and the `source` of the values (`declared`,
  `measured`, `estimated`). As with `drivers`, a reader ignores the whole field when an entry is malformed (including an
  unknown value) or intervals overlap; a gap means the conditions were not recorded. Producers should not present
  estimated values as declared. `expected.json` of `runmeta/valid` accepts `conditions` (section 9).
- Schema: `conditions` in `runmeta.schema.json`.
- Library: `ConditionInterval`, `TrackState`, `Weather`, `Light`, `ConditionSource` and `RunMeta.Conditions` (never
  null); the writer emits `conditions` only when there are any, and `orf` 1.4; the reader returns an empty list for a
  malformed field.
- Conformance: `conditions` and five `conditions-*-ignored` files (overlap, end before start, unknown value, malformed
  entries) in `conformance/runmeta/valid/`.

## 0.5.0 — specification 1.3 (draft), setup vocabulary and .runsetup

- Spec: standard vocabulary of 21 setup keys (section 8.1), with position suffixes `.fl .fr .rl .rr` and `.f .r`, a
  `<key>.ref` link to a public catalog, `x-` for non-standard keys and values in SI; it governs only files with `orf`
  1.3 or later, so keys of 1.0–1.2 files stay free text; rewriting such a file as 1.3 converts known keys and renames
  every other key whose base key does not start with `x-` to `x-legacy-<key>`, and a rewrite never lowers `orf`. `driver_mass` and parameters marked `personal` are personal data. The
  `.runmeta` gains `parameters` (section 8.2), descriptions of setup parameters with an open list of groups; a reader
  ignores a malformed entry on its own, and a description of a standard key keeps the vocabulary's type, unit,
  scope and choices (its positions can only restrict the vocabulary's; it may only name the standard choices). New section 11: setup files `.runsetup` (template, modification, setup), their
  operations and the composition rule; damper keys derive only from the final damper ways; a base key without `x-` that a reader does not know, with `{}`/`null`
  or without description in an operation, is kept as single-valued text (forward compatibility). The example moves to
  section 12. `expected.json` of `runmeta/valid` accepts `parameters` and `setupKeys`, and `conformance/runsetup/` is
  new (section 9).
- Schema: `parameters` in `runmeta.schema.json`; new `runsetup.schema.json`. In both, a description (`$defs/description`)
  of type `choice` needs at least one choice and `precision` is only allowed on a `decimal`.
- Library: `OpenRunFormat.Setup` with `SetupKeys` and `SetupVocabulary` (`Applies`, `BaseKeyOf`, `PositionOf`,
  `KeysFor`, `DamperKeys`; `StandardParameter.Choices` holds the options of `damper_click_reference`), `ParameterDescription`, `RunMeta.Parameters`, `RunSetup` and `RunSetupFile` (atomic write; `Write`/`Serialize` throw `ArgumentException` for an object its reader
  would reject)
  and `RunSetupComposer` (positions of standard keys without description come from the vocabulary); the writers emit `orf` 1.3, or the object's `orf` when it is a later 1.y. When the object is older than 1.3, `RunMetaFile.Write` and
  `RunSetupFile.Write`/`Serialize` rename every setup and parameter key whose base key does not start with `x-` to
  `x-legacy-<key>` (suffixes kept) and never convert values.
- Conformance: `setup-1-3` and `parameters-malformed-entry-ignored` in `conformance/runmeta/valid/`, checked against the
  schema; `conformance/runsetup/valid/` and `conformance/runsetup/invalid/` (bad version, id, name, values and appliesTo
  among others); `conformance/compose/`, cases of the composition rule with their expected parameters, positions,
  damper ways and warnings.

## 0.4.0 — specification 1.2 (draft), derivedFrom

- Spec: the header gains the optional `derivedFrom` (`{id, s, e}`, section 3.1): the file is an excerpt of run `id`,
  interval `[s, e)` in nanoseconds relative to time 0 of that run. A reader ignores a malformed value without rejecting
  the file. `expected.json` accepts `derivedFrom` (section 9).
- Schema: `derivedFrom` in `runlog.schema.json`.
- Library: `DerivedFrom` and `RunHeader.DerivedFrom` (optional last parameter, null when absent or malformed); the writer
  emits it after `precision` and rejects an empty `id` or `e <= s`; the writer emits `orf` 1.2.
- Conformance: `derived-from` and `derived-from-malformed-ignored` in `conformance/valid/`.

## 0.3.0 — specification 1.1 (draft), drivers

- Spec: the companion file `.runmeta` gains `drivers` (section 8): non-overlapping, half-open intervals with `id`,
  `name` and optional `initials`; a reader ignores the whole field when an entry is malformed or intervals overlap.
  `id` is opaque and not derived from personal data; `name` is personal data (include it only with consent).
- Schema: `drivers` in `runmeta.schema.json`.
- Library: `DriverInterval` and `RunMeta.Drivers` (never null); the writer emits `drivers` and `orf` 1.1; the reader
  returns an empty list for a malformed field, including empty `id` or `name`.
- Conformance: `conformance/runmeta/valid/` with `drivers` and `drivers-overlap-ignored`.

## 0.2.0 — specification 1.0 (draft), circuit identifiers

- Spec: new section 10, circuit identifiers (grammar, variants and versions, stable UUIDs, aliases, provisional
  `local-<uuid>` ids, `orf:circuit/` URIs); `course` gains `circuitUid`, `variantUid` and `gates`; readers accept
  `circuit`, `variant` and `gates` values that do not follow the grammar, and reject a `circuitUid` or `variantUid`
  that is not a UUID. The example moves to section 11.
- Library: `CircuitId` (parse, URI form, provisional ids, `TryFromCourse`); `CourseGates`; `Course.CircuitUid`,
  `Course.VariantUid` and `Course.Gates`; the writer validates circuit and variant ids.
- Conformance: `circuit-ids.json`; course files with registry and provisional ids, free-text circuit and a bad UID;
  `expected.json` accepts a `course` object.

## 0.1.1

- Library: reproducible builds; no local machine paths are embedded in the package.
- Includes the changes listed under Unreleased below.

## 0.1.0 — specification 1.0 (draft)

First public draft.

- Specification 1.0 (draft): JSONL records (`h`, `ch`, `d`, `course`, `seg`, `ev`, `end`), integer nanosecond time,
  optional concatenated zstd frames, interrupted-recording rules, initial channel vocabulary, companion file `.runmeta`.
- JSON schemas for records and companion file, and conformance files.
- .NET reference library `OpenRunFormat` 0.1.0 (reader, incremental writer, `.runmeta` support).

### Changes after 0.1.0 (released in 0.1.1)

- Spec: non-normative rationale for the block overlap rule, with a worked example; readers SHOULD warn when content
  follows `end`; axis and sign conventions for the vocabulary (ISO 8855) with converter guidance; new channel `odometer`
  (distinct from `distance`); atomic-write guidance for writers.
- Library: `RunDocument.HasTrailingContent`; `Runlog.Write(path, ...)` and `RunMetaFile.Write(path, ...)` write atomically
  (temporary file, flush to disk, move over the target).
- Conformance: `valid/trailing-after-end.runlog.jsonl`; `expected.json` accepts `"trailingContent"` (default false).

- Specification clarifications: `time` and `dur` are durations; `.runmeta` instants vs. `userSegments.time`; regular-time
  arithmetic; empty blocks; a single course; wrong-type optional fields are rejected; the first damaged zstd frame ends
  the file; writer guidance on flushing; the prose is authoritative over the schemas.
- Library: `Runlog.Write` keeps gaps and off-grid times of regular channels; the writer rejects null required strings;
  the reader checks the major version before decoding the rest of the header.
- Conformance: expected files carry times, values and `end`; truncated-line and truncated-frame files; one invalid file per rule.
