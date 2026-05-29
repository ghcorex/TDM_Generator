using System.Text;
using System.Text.Json;

namespace TdmGenerator.Core;

public sealed class TdmGeneratorService
{
    private readonly TdmStandardCatalog _standard;
    private readonly TdmDataProfiles _profiles;
    private readonly TdmSiteDefaults _defaults;

    private TdmGeneratorService(TdmStandardCatalog standard, TdmDataProfiles profiles, TdmSiteDefaults defaults)
    {
        _standard = standard;
        _profiles = profiles;
        _defaults = defaults;
    }

    public static TdmGeneratorService LoadFromDirectory(string configDirectory)
    {
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var standard = LoadJson<TdmStandardCatalog>(Path.Combine(configDirectory, "tdm-standard-keywords.json"), options);
        var profiles = LoadJson<TdmDataProfiles>(Path.Combine(configDirectory, "tdm-data-profiles.json"), options);
        var defaults = LoadJson<TdmSiteDefaults>(Path.Combine(configDirectory, "tdm-site-defaults.json"), options);

        return new TdmGeneratorService(standard, profiles, defaults);
    }

    public IReadOnlyList<string> GetAvailableDataTypes()
    {
        return _standard.Data.Keys.OrderBy(x => x, StringComparer.Ordinal).ToArray();
    }

    public TdmSelection CreateSelection(string mode = "SEQUENTIAL")
    {
        var selection = new TdmSelection { Mode = mode };
        foreach (var item in _defaults.MetadataDefaults)
        {
            selection.MetadataValues[item.Key] = item.Value;
        }

        return selection;
    }

    public void SelectDataType(TdmSelection selection, string dataType)
    {
        if (!_standard.Data.ContainsKey(dataType))
        {
            throw new ArgumentException($"Unknown TDM data type: {dataType}", nameof(dataType));
        }

        selection.SelectedDataTypes.Add(dataType);
        ApplyDefaults(selection);
    }

    public void UnselectDataType(TdmSelection selection, string dataType)
    {
        selection.SelectedDataTypes.Remove(dataType);
        var stillAvailable = GetRequiredMetadata(selection).Concat(GetOptionalMetadata(selection)).ToHashSet(StringComparer.Ordinal);
        selection.EnabledOptionalMetadata.RemoveWhere(key => !stillAvailable.Contains(key));
    }

    public IReadOnlyList<string> GetRequiredMetadata(TdmSelection selection)
    {
        HashSet<string> required = new(StringComparer.Ordinal);
        foreach (string dataType in selection.SelectedDataTypes)
        {
            if (_profiles.Profiles.TryGetValue(dataType, out TdmDataProfile? profile))
            {
                foreach (string key in profile.RequiredMetadata)
                {
                    required.Add(key);
                }
            }
        }

        required.Add("TIME_SYSTEM");
        required.Add("PARTICIPANT_1");
        return required.OrderBy(x => x, StringComparer.Ordinal).ToArray();
    }

    public IReadOnlyList<string> GetOptionalMetadata(TdmSelection selection)
    {
        HashSet<string> optional = new(StringComparer.Ordinal);
        HashSet<string> required = GetRequiredMetadata(selection).ToHashSet(StringComparer.Ordinal);

        foreach (string dataType in selection.SelectedDataTypes)
        {
            if (_profiles.Profiles.TryGetValue(dataType, out TdmDataProfile? profile))
            {
                foreach (string key in profile.OptionalMetadata)
                {
                    if (!required.Contains(key))
                    {
                        optional.Add(key);
                    }
                }
            }
        }

        return optional.OrderBy(x => x, StringComparer.Ordinal).ToArray();
    }

    public TdmValidationResult Validate(TdmSelection selection)
    {
        TdmValidationResult result = new();

        if (selection.SelectedDataTypes.Count == 0)
        {
            result.Errors.Add(new TdmValidationIssue("NoDataTypesSelected", null, "Select at least one data type."));
        }

        foreach (string dataType in selection.SelectedDataTypes)
        {
            if (!_standard.Data.ContainsKey(dataType))
            {
                result.Errors.Add(new TdmValidationIssue("UnknownDataType", dataType, $"{dataType} is not a standard TDM data keyword."));
            }
        }

        foreach (string key in selection.MetadataValues.Keys)
        {
            if (!_standard.Metadata.ContainsKey(key))
            {
                result.Errors.Add(new TdmValidationIssue("UnknownMetadata", key, $"{key} is not a standard TDM metadata keyword."));
            }
        }

        foreach (string key in GetRequiredMetadata(selection))
        {
            if (!selection.MetadataValues.TryGetValue(key, out string? value) || string.IsNullOrWhiteSpace(value))
            {
                result.Errors.Add(new TdmValidationIssue("MissingRequiredMetadata", key, $"{key} is required by the current data selection."));
            }
        }

        return result;
    }

    public string BuildKvn(TdmSelection selection, IEnumerable<TdmDataRecord> records)
    {
        TdmValidationResult validation = Validate(selection);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException("Cannot build TDM because the selection is invalid.");
        }

        StringBuilder builder = new();
        builder.AppendLine($"CCSDS_TDM_VERS = {_defaults.HeaderDefaults.GetValueOrDefault("CCSDS_TDM_VERS", "2.0")}");
        builder.AppendLine($"CREATION_DATE = {DateTime.UtcNow:yyyy-MM-ddTHH:mm:ss}");
        builder.AppendLine($"ORIGINATOR = {_defaults.HeaderDefaults.GetValueOrDefault("ORIGINATOR", "KDSA")}");
        builder.AppendLine();
        builder.AppendLine("META_START");
        builder.AppendLine($"DATA_TYPES = {string.Join(",", selection.SelectedDataTypes)}");

        foreach (string key in GetRequiredMetadata(selection).Concat(selection.EnabledOptionalMetadata).Distinct().OrderBy(x => x, StringComparer.Ordinal))
        {
            if (selection.MetadataValues.TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value))
            {
                builder.AppendLine($"{key} = {value}");
            }
        }

        builder.AppendLine("META_STOP");
        builder.AppendLine();
        builder.AppendLine("DATA_START");
        foreach (TdmDataRecord record in records)
        {
            builder.AppendLine($"{record.Keyword} = {record.TimeTag:yyyy-MM-ddTHH:mm:ss} {record.Measurement}");
        }

        builder.AppendLine("DATA_STOP");
        return builder.ToString();
    }

    private void ApplyDefaults(TdmSelection selection)
    {
        foreach (string key in GetRequiredMetadata(selection).Concat(GetOptionalMetadata(selection)))
        {
            if (!selection.MetadataValues.ContainsKey(key) && _defaults.MetadataDefaults.TryGetValue(key, out string? value))
            {
                selection.MetadataValues[key] = value;
            }
        }
    }

    private static T LoadJson<T>(string path, JsonSerializerOptions options)
    {
        using FileStream stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<T>(stream, options)
            ?? throw new InvalidOperationException($"Failed to load JSON: {path}");
    }
}

public sealed class TdmSelection
{
    public string Mode { get; set; } = "SEQUENTIAL";
    public HashSet<string> SelectedDataTypes { get; } = new(StringComparer.Ordinal);
    public HashSet<string> EnabledOptionalMetadata { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> MetadataValues { get; } = new(StringComparer.Ordinal);
}

public sealed record TdmDataRecord(string Keyword, DateTime TimeTag, string Measurement);

public sealed class TdmValidationResult
{
    public bool IsValid => Errors.Count == 0;
    public List<TdmValidationIssue> Errors { get; } = [];
    public List<TdmValidationIssue> Warnings { get; } = [];
}

public sealed record TdmValidationIssue(string Code, string? Key, string Message);

public sealed class TdmStandardCatalog
{
    public Dictionary<string, object> Header { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, object> Metadata { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, object> Data { get; set; } = new(StringComparer.Ordinal);
}

public sealed class TdmDataProfiles
{
    public Dictionary<string, TdmDataProfile> Profiles { get; set; } = new(StringComparer.Ordinal);
}

public sealed class TdmDataProfile
{
    public List<string> RequiredMetadata { get; set; } = [];
    public List<string> OptionalMetadata { get; set; } = [];
}

public sealed class TdmSiteDefaults
{
    public Dictionary<string, string> HeaderDefaults { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> MetadataDefaults { get; set; } = new(StringComparer.Ordinal);
}
