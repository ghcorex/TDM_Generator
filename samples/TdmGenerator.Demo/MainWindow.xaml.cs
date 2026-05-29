using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using TdmGenerator.Core;

namespace TdmGenerator.Demo;

public partial class MainWindow : Window
{
    private readonly TdmGeneratorService _service;
    private readonly TdmSelection _selection;
    private readonly ObservableCollection<DataTypeRow> _dataTypes = [];
    private readonly ObservableCollection<MetadataRow> _metadata = [];

    public MainWindow()
    {
        InitializeComponent();

        string configDirectory = System.IO.Path.Combine(AppContext.BaseDirectory, "config");
        _service = TdmGeneratorService.LoadFromDirectory(configDirectory);
        _selection = _service.CreateSelection();

        foreach (string dataType in _service.GetAvailableDataTypes())
        {
            _dataTypes.Add(new DataTypeRow(dataType));
        }

        DataTypesList.ItemsSource = _dataTypes;
        MetadataGrid.ItemsSource = _metadata;
        RefreshMetadataRows();
    }

    private void DataTypeChanged(object sender, RoutedEventArgs e)
    {
        foreach (DataTypeRow row in _dataTypes)
        {
            if (row.IsSelected)
            {
                _service.SelectDataType(_selection, row.Name);
            }
            else
            {
                _service.UnselectDataType(_selection, row.Name);
            }
        }

        RefreshMetadataRows();
    }

    private void MetadataGrid_CurrentCellChanged(object? sender, EventArgs e)
    {
        SyncMetadataToSelection();
    }

    private void Validate_Click(object sender, RoutedEventArgs e)
    {
        SyncMetadataToSelection();
        OutputText.Text = FormatValidation(_service.Validate(_selection));
    }

    private void Generate_Click(object sender, RoutedEventArgs e)
    {
        SyncMetadataToSelection();
        TdmValidationResult result = _service.Validate(_selection);
        if (!result.IsValid)
        {
            OutputText.Text = FormatValidation(result);
            return;
        }

        DateTime now = DateTime.UtcNow;
        List<TdmDataRecord> records = _selection.SelectedDataTypes
            .Select((keyword, index) => new TdmDataRecord(keyword, now.AddSeconds(index), "0.0"))
            .ToList();

        OutputText.Text = _service.BuildKvn(_selection, records);
    }

    private void RefreshMetadataRows()
    {
        SyncMetadataToSelection();
        Dictionary<string, MetadataRow> existingRows = _metadata.ToDictionary(x => x.Key, StringComparer.Ordinal);
        List<MetadataRow> rows = [];

        foreach (string key in _service.GetRequiredMetadata(_selection))
        {
            rows.Add(CreateOrReuseRow(existingRows, key, "Required", true));
        }

        foreach (string key in _service.GetOptionalMetadata(_selection))
        {
            rows.Add(CreateOrReuseRow(existingRows, key, "Optional", _selection.EnabledOptionalMetadata.Contains(key)));
        }

        _metadata.Clear();
        foreach (MetadataRow row in rows.OrderByDescending(x => x.Kind).ThenBy(x => x.Key, StringComparer.Ordinal))
        {
            _metadata.Add(row);
        }
    }

    private MetadataRow CreateOrReuseRow(Dictionary<string, MetadataRow> existingRows, string key, string kind, bool enabled)
    {
        if (!existingRows.TryGetValue(key, out MetadataRow? row))
        {
            _selection.MetadataValues.TryGetValue(key, out string? value);
            row = new MetadataRow { Key = key, Value = value ?? string.Empty };
        }

        row.Kind = kind;
        row.Enabled = enabled;
        row.IsRequired = kind == "Required";
        return row;
    }

    private void SyncMetadataToSelection()
    {
        foreach (MetadataRow row in _metadata)
        {
            if (row.IsRequired || row.Enabled)
            {
                _selection.MetadataValues[row.Key] = row.Value ?? string.Empty;
            }

            if (!row.IsRequired)
            {
                if (row.Enabled)
                {
                    _selection.EnabledOptionalMetadata.Add(row.Key);
                }
                else
                {
                    _selection.EnabledOptionalMetadata.Remove(row.Key);
                }
            }
        }
    }

    private static string FormatValidation(TdmValidationResult result)
    {
        if (result.IsValid)
        {
            return "VALID";
        }

        return string.Join(Environment.NewLine, result.Errors.Select(x => $"{x.Code}: {x.Message}"));
    }
}

public sealed class DataTypeRow : INotifyPropertyChanged
{
    private bool _isSelected;

    public DataTypeRow(string name)
    {
        Name = name;
    }

    public string Name { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

public sealed class MetadataRow : INotifyPropertyChanged
{
    private bool _enabled;
    private string _value = string.Empty;

    public string Key { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public bool IsRequired { get; set; }

    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (IsRequired)
            {
                value = true;
            }

            if (_enabled == value) return;
            _enabled = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Enabled)));
        }
    }

    public string Value
    {
        get => _value;
        set
        {
            if (_value == value) return;
            _value = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
