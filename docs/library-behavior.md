# TDM Generator Library Behavior

## Goal

The C# library should make TDM generation selection-driven.

Users should choose the desired tracking data shape, such as `RANGE`, `DOPPLER_INSTANTANEOUS`,
or `ANGLE_1`. The library should then decide what metadata is required, what optional fields
can be added, what defaults can be applied, and whether the current selection is complete.

## Non-Goal

Users should not manually author full TDM config JSON.

The internal JSON files are library resources. They are not intended to be edited per pass by
operators.

## Core Concepts

### Standard Catalog

`tdm-standard-keywords.json` answers:

- Is this a valid CCSDS header keyword?
- Is this a valid CCSDS metadata keyword?
- Is this a valid CCSDS data keyword?
- What type and unit does the value use?

### Data Profile

`tdm-data-profiles.json` answers:

- If the user selects `RANGE`, which metadata fields become required?
- Which metadata fields may be added as options?
- Which options are not valid for the current selection?

### Site Defaults

`tdm-site-defaults.json` answers:

- Which values can the library prefill for KDSA?
- Which values still require user or schedule input?

### Runtime Selection

A runtime selection is the in-memory state created by the user choices.

Example:

```json
{
  "mode": "SEQUENTIAL",
  "selectedDataTypes": ["RANGE", "DOPPLER_INSTANTANEOUS"],
  "enabledOptionalMetadata": ["CORRECTIONS_APPLIED"],
  "metadataValues": {
    "TIME_SYSTEM": "UTC",
    "PARTICIPANT_1": "KDSA",
    "PARTICIPANT_2": "SAT",
    "PATH": "1,2",
    "RANGE_UNITS": "km",
    "CORRECTIONS_APPLIED": "NO"
  }
}
```

This runtime shape can be serialized if needed, but the primary owner should be the library.

## Required Behavior

### Data Type Selection

When a data type is selected, the library must:

- verify it exists in the standard data catalog;
- add required metadata from its profile;
- merge optional metadata from its profile into the available option list;
- apply site defaults where available;
- report missing required values.

When a data type is removed, the library must:

- remove required metadata that is no longer required by any remaining selected data type;
- remove optional metadata that is no longer valid for any remaining selected data type;
- preserve user-entered values for metadata still valid in the selection.

### Optional Metadata

The library must expose only currently valid optional metadata.

For example, if only `RANGE` is selected, options related only to angle data should not be
offered. If `ANGLE_1` is later selected, angle-related options become available.

### Validation

Validation should return structured results:

```json
{
  "isValid": false,
  "errors": [
    {
      "code": "MissingRequiredMetadata",
      "key": "RANGE_UNITS",
      "message": "RANGE requires RANGE_UNITS."
    }
  ],
  "warnings": []
}
```

Errors should block TDM output. Warnings should allow output but should be visible to the UI.

### Output

The library should generate KVN TDM text only after the selection is valid.

The output writer should be responsible for:

- header order;
- metadata order;
- `META_START` and `META_STOP`;
- `DATA_START` and `DATA_STOP`;
- `keyword = value` formatting;
- `keyword = timetag measurement` formatting.

## Practical Implication

The next implementation step is to make the JSON files support this flow, then create sample
runtime selections that prove the library can compute required and optional fields without
human keyword knowledge.
