# TDM Generator JSON Design

This folder contains draft internal JSON inputs for the future C# TDM Generator library.

The intended product direction is not a manual JSON authoring workflow. Users should select
the tracking data shape they want, and the library should calculate required fields, valid
options, missing values, and the final TDM output from the internal JSON knowledge base.

## Files

- `config/tdm-standard-keywords.json`
  - CCSDS 503.0-B-2 Cor.1 keyword catalog.
  - This file should be treated as the stable standard reference.

- `config/tdm-data-profiles.json`
  - Data-type profiles that describe which metadata keys are required or optional for each tracking data type.
  - This file can change when KDSA decides a different operational profile or ICD mapping.

- `config/tdm-site-defaults.json`
  - KDSA default header and metadata values.
  - This is site-specific and expected to change more often than the standard catalog.

- `config/tdm-config-template.json`
  - Template for a pass-specific TDM generation config.
  - Runtime UI or server code should copy this shape and fill actual segment values.

## Design Rules

- Standard keyword names live only in `tdm-standard-keywords.json`.
- Data-type-to-metadata relationships live in `tdm-data-profiles.json`.
- Site defaults live in `tdm-site-defaults.json`.
- A generated TDM config should contain selected data types and concrete metadata values, not a duplicated copy of the whole standard.
- All files must remain strict JSON.
- Users should not need to know CCSDS keyword dependencies manually.
- The library should expose selectable data types and context-sensitive optional metadata.
- Required metadata should be computed automatically from the selected data types and profile.
- Optional metadata should be filtered to only those valid for the current selected data types.
- Validation should be part of the library flow, not a separate human review step.

## Expected Library Flow

1. Load standard keyword catalog, data profiles, and site defaults.
2. User selects one or more data types, for example `RANGE` and `DOPPLER_INSTANTANEOUS`.
3. Library returns:
   - required metadata fields;
   - optional metadata fields currently available;
   - default values where available;
   - missing required values;
   - invalid or conflicting selections.
4. User or UI fills only values requested by the library.
5. Library validates the resolved config.
6. Library writes the final KVN TDM.

## UI/API Contract Direction

The C# DLL should eventually provide operations shaped like:

- `GetAvailableDataTypes()`
- `CreateSelection(mode)`
- `SelectDataType(selection, dataType)`
- `UnselectDataType(selection, dataType)`
- `GetRequiredMetadata(selection)`
- `GetOptionalMetadata(selection)`
- `EnableOptionalMetadata(selection, metadataKey)`
- `DisableOptionalMetadata(selection, metadataKey)`
- `SetMetadataValue(selection, metadataKey, value)`
- `Validate(selection)`
- `BuildKvn(selection, records)`

The important point is that the UI asks the library what is valid. The UI should not hard-code
TDM metadata dependency rules.

## Known Validation Targets From Current KDSA Code

- Replace `RANGE_UNIT` with `RANGE_UNITS`.
- Replace `PC_NO` and `PR_NO` with `PC_N0` and `PR_N0` if those observables are supported.
- Replace `REFERENCE_FRAMEDATA_QUALITY` with valid metadata keys, likely `REFERENCE_FRAME` and/or `DATA_QUALITY`.
- Avoid trailing commas in generated config files.
