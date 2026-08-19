using System.Text.Json.Serialization;
using CanAssistant.Helpers;

namespace CanAssistant.Models;

public sealed class SendCommandItem : ObservableObject
{
    private string _name = "新命令";
    private string _idHex = "123";
    private bool _isExtended;
    private bool _isRemote;
    private string _dataHex = "00 01 02 03";
    private int _intervalMs = 100;
    private bool _enabled = true;
    private bool _isCycling;

    public Guid Uid { get; set; } = Guid.NewGuid();

    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    public string IdHex
    {
        get => _idHex;
        set => SetProperty(ref _idHex, value);
    }

    public bool IsExtended
    {
        get => _isExtended;
        set
        {
            if (SetProperty(ref _isExtended, value))
                OnPropertyChanged(nameof(TypeText));
        }
    }

    public bool IsRemote
    {
        get => _isRemote;
        set
        {
            if (SetProperty(ref _isRemote, value))
                OnPropertyChanged(nameof(TypeText));
        }
    }

    public string DataHex
    {
        get => _dataHex;
        set => SetProperty(ref _dataHex, value);
    }

    public int IntervalMs
    {
        get => _intervalMs;
        set => SetProperty(ref _intervalMs, value);
    }

    public bool Enabled
    {
        get => _enabled;
        set => SetProperty(ref _enabled, value);
    }

    [JsonIgnore]
    public bool IsCycling
    {
        get => _isCycling;
        set
        {
            if (SetProperty(ref _isCycling, value))
                OnPropertyChanged(nameof(CycleText));
        }
    }

    [JsonIgnore]
    public string TypeText => $"{(IsExtended ? "扩展" : "标准")}{(IsRemote ? " 远程" : " 数据")}";

    [JsonIgnore]
    public string CycleText => IsCycling ? "停止" : "周期";
}
