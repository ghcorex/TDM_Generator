# TDM Generator

Temporary workspace for the CCSDS TDM generator library and demo app.

## Structure

- `src/TdmGenerator.Core`
  - Class library that will become the deliverable DLL.
  - Owns TDM keyword loading, selection state, required/optional metadata calculation, validation, and KVN generation.

- `samples/TdmGenerator.Demo`
  - WPF demo app that references `TdmGenerator.Core`.
  - This project should stay display-oriented. TDM rules should remain in the core library.

- `config`
  - Internal JSON knowledge base used by the core library.

- `docs`
  - Design notes for JSON and library behavior.

## Run

```powershell
dotnet run --project .\samples\TdmGenerator.Demo\TdmGenerator.Demo.csproj
```

## Current Demo Behavior

1. Select data types on the left.
2. The core library calculates required and optional metadata.
3. Edit metadata values in the grid.
4. Click `Validate` to see missing required values.
5. Click `Generate TDM` to produce sample KVN TDM text.

The generated data records are dummy `0.0` values for now. Real measurement data injection will be added later through the core DLL API.
