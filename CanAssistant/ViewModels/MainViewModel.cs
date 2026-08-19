using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using CanAssistant.Helpers;
using CanAssistant.Models;
using CanAssistant.Services;
using Microsoft.Win32;

namespace CanAssistant.ViewModels;

public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly CanBusService _bus = new();
    private readonly ConcurrentQueue<CanFrameRecord> _pending = new();
    private readonly DispatcherTimer _flushTimer;
    private readonly Dictionary<Guid, DispatcherTimer> _presetTimers = new();
    private DispatcherTimer? _quickTimer;
    private readonly object _replyLock = new();
    private AppConfig _config;

    private UsbCanDeviceInfo? _selectedDevice;
    private BaudRateOption _selectedBaud;
    private NamedOption<uint> _selectedChannel;
    private NamedOption<byte> _selectedMode;
    private NamedOption<byte> _selectedSendType;
    private bool _isOpen;
    private bool _isPaused;
    private bool _autoScroll = true;
    private bool _showTx = true;
    private bool _autoReplyEnabled;
    private string _statusText = "未连接";
    private string _statusDetail = "请选择设备后打开";
    private long _rxCount;
    private long _txCount;
    private long _errCount;
    private string _quickIdHex = "123";
    private string _quickDataHex = "00 01 02 03 04 05 06 07";
    private bool _quickExtended;
    private bool _quickRemote;
    private int _quickIntervalMs = 100;
    private bool _quickCycling;
    private string _displayFilterId = string.Empty;
    private SendCommandItem? _selectedCommand;
    private AutoReplyRule? _selectedReply;
    private string _editorName = "新命令";
    private string _editorIdHex = "123";
    private string _editorDataHex = "00 01 02 03";
    private bool _editorExtended;
    private bool _editorRemote;
    private int _editorIntervalMs = 100;
    private string _replyName = "新规则";
    private string _replyMatchId = "123";
    private string _replyMatchData = string.Empty;
    private string _replyId = "456";
    private string _replyData = "AA 55";
    private bool _replyMatchExt;
    private bool _replyAnyId;
    private bool _replyExt;
    private bool _replyRemoteFrame;
    private int _replyDelayMs;
    private string _logHint = "等待接收 CAN 帧...";
    private bool _disposed;

    public MainViewModel()
    {
        _config = ConfigService.Load();
        BaudRates = BaudRateOption.Presets;
        Channels =
        [
            new NamedOption<uint> { Name = "CAN1", Value = 0 },
            new NamedOption<uint> { Name = "CAN2", Value = 1 }
        ];
        WorkModes =
        [
            new NamedOption<byte> { Name = "正常模式", Value = 0 },
            new NamedOption<byte> { Name = "只听模式", Value = 1 },
            new NamedOption<byte> { Name = "自发自收", Value = 2 }
        ];
        SendTypes =
        [
            new NamedOption<byte> { Name = "正常发送", Value = 0 },
            new NamedOption<byte> { Name = "单次发送", Value = 1 }
        ];

        _selectedBaud = BaudRates.FirstOrDefault(b => b.Name == _config.BaudRateName) ?? BaudRates.First(b => b.Name == "500 Kbps");
        _selectedChannel = Channels.FirstOrDefault(c => c.Value == _config.CanIndex) ?? Channels[0];
        _selectedMode = WorkModes.FirstOrDefault(m => m.Value == _config.WorkMode) ?? WorkModes[0];
        _selectedSendType = SendTypes.FirstOrDefault(s => s.Value == _config.SendType) ?? SendTypes[0];
        _autoScroll = _config.AutoScroll;
        _showTx = _config.ShowTx;
        _autoReplyEnabled = _config.AutoReplyEnabled;
        _quickIdHex = _config.QuickIdHex;
        _quickDataHex = _config.QuickDataHex;
        _quickExtended = _config.QuickExtended;
        _quickRemote = _config.QuickRemote;
        _quickIntervalMs = Math.Max(1, _config.QuickIntervalMs);
        _displayFilterId = _config.DisplayFilterId;

        foreach (var c in _config.Commands)
        {
            if (c.Uid == Guid.Empty)
                c.Uid = Guid.NewGuid();
            Commands.Add(c);
        }
        foreach (var r in _config.AutoReplies)
        {
            if (r.Uid == Guid.Empty)
                r.Uid = Guid.NewGuid();
            AutoReplies.Add(r);
        }

        RefreshDevicesCommand = new RelayCommand(RefreshDevices);
        OpenCloseCommand = new RelayCommand(ToggleOpen);
        ResetCommand = new RelayCommand(ResetCan, () => IsOpen);
        ClearLogCommand = new RelayCommand(ClearLog);
        ExportLogCommand = new RelayCommand(ExportLog, () => Frames.Count > 0);
        SendQuickCommand = new RelayCommand(SendQuick, CanSend);
        ToggleQuickCycleCommand = new RelayCommand(ToggleQuickCycle, CanSend);
        AddCommandItemCommand = new RelayCommand(AddCommandItem);
        UpdateCommandItemCommand = new RelayCommand(UpdateCommandItem, () => SelectedCommand is not null);
        DeleteCommandItemCommand = new RelayCommand(DeleteCommandItem, () => SelectedCommand is not null);
        SendPresetCommand = new RelayCommand(p => SendPreset(p as SendCommandItem), _ => CanSend());
        TogglePresetCycleCommand = new RelayCommand(p => TogglePresetCycle(p as SendCommandItem), _ => CanSend());
        SendAllPresetsCommand = new RelayCommand(SendAllPresets, CanSend);
        LoadPresetToQuickCommand = new RelayCommand(LoadPresetToQuick);
        AddReplyCommand = new RelayCommand(AddReply);
        UpdateReplyCommand = new RelayCommand(UpdateReply, () => SelectedReply is not null);
        DeleteReplyCommand = new RelayCommand(DeleteReply, () => SelectedReply is not null);
        CopyFrameCommand = new RelayCommand(CopySelectedFrame);
        PauseCommand = new RelayCommand(PauseToggle);

        _bus.FramesReceived += OnFramesReceived;
        _bus.DeviceLost += OnDeviceLost;
        _bus.ErrorOccurred += OnDeviceLost;

        _flushTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        _flushTimer.Tick += (_, _) => FlushPending();

        LoadFallbackDevices();
    }

    public void OnUiLoaded()
    {
        if (!_flushTimer.IsEnabled)
            _flushTimer.Start();
    }

    public ObservableCollection<UsbCanDeviceInfo> Devices { get; } = [];
    public IReadOnlyList<BaudRateOption> BaudRates { get; }
    public IReadOnlyList<NamedOption<uint>> Channels { get; }
    public IReadOnlyList<NamedOption<byte>> WorkModes { get; }
    public IReadOnlyList<NamedOption<byte>> SendTypes { get; }
    public ObservableCollection<CanFrameRecord> Frames { get; } = [];
    public ObservableCollection<SendCommandItem> Commands { get; } = [];
    public ObservableCollection<AutoReplyRule> AutoReplies { get; } = [];

    public ICommand RefreshDevicesCommand { get; }
    public ICommand OpenCloseCommand { get; }
    public ICommand ResetCommand { get; }
    public ICommand ClearLogCommand { get; }
    public ICommand ExportLogCommand { get; }
    public ICommand SendQuickCommand { get; }
    public ICommand ToggleQuickCycleCommand { get; }
    public ICommand AddCommandItemCommand { get; }
    public ICommand UpdateCommandItemCommand { get; }
    public ICommand DeleteCommandItemCommand { get; }
    public ICommand SendPresetCommand { get; }
    public ICommand TogglePresetCycleCommand { get; }
    public ICommand SendAllPresetsCommand { get; }
    public ICommand LoadPresetToQuickCommand { get; }
    public ICommand AddReplyCommand { get; }
    public ICommand UpdateReplyCommand { get; }
    public ICommand DeleteReplyCommand { get; }
    public ICommand CopyFrameCommand { get; }
    public ICommand PauseCommand { get; }

    public UsbCanDeviceInfo? SelectedDevice
    {
        get => _selectedDevice;
        set => SetProperty(ref _selectedDevice, value);
    }

    public BaudRateOption SelectedBaud
    {
        get => _selectedBaud;
        set => SetProperty(ref _selectedBaud, value);
    }

    public NamedOption<uint> SelectedChannel
    {
        get => _selectedChannel;
        set => SetProperty(ref _selectedChannel, value);
    }

    public NamedOption<byte> SelectedMode
    {
        get => _selectedMode;
        set => SetProperty(ref _selectedMode, value);
    }

    public NamedOption<byte> SelectedSendType
    {
        get => _selectedSendType;
        set => SetProperty(ref _selectedSendType, value);
    }

    public bool IsOpen
    {
        get => _isOpen;
        private set
        {
            if (SetProperty(ref _isOpen, value))
            {
                OnPropertyChanged(nameof(OpenCloseText));
                OnPropertyChanged(nameof(IsClosed));
                RelayCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsClosed => !IsOpen;
    public string OpenCloseText => IsOpen ? "关闭设备" : "打开设备";

    public bool IsPaused
    {
        get => _isPaused;
        set
        {
            if (SetProperty(ref _isPaused, value))
                OnPropertyChanged(nameof(PauseText));
        }
    }

    public string PauseText => IsPaused ? "继续显示" : "暂停显示";

    public bool AutoScroll
    {
        get => _autoScroll;
        set => SetProperty(ref _autoScroll, value);
    }

    public bool ShowTx
    {
        get => _showTx;
        set => SetProperty(ref _showTx, value);
    }

    public bool AutoReplyEnabled
    {
        get => _autoReplyEnabled;
        set => SetProperty(ref _autoReplyEnabled, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public string StatusDetail
    {
        get => _statusDetail;
        private set => SetProperty(ref _statusDetail, value);
    }

    public long RxCount
    {
        get => _rxCount;
        private set => SetProperty(ref _rxCount, value);
    }

    public long TxCount
    {
        get => _txCount;
        private set => SetProperty(ref _txCount, value);
    }

    public long ErrCount
    {
        get => _errCount;
        private set => SetProperty(ref _errCount, value);
    }

    public string QuickIdHex
    {
        get => _quickIdHex;
        set => SetProperty(ref _quickIdHex, value);
    }

    public string QuickDataHex
    {
        get => _quickDataHex;
        set => SetProperty(ref _quickDataHex, value);
    }

    public bool QuickExtended
    {
        get => _quickExtended;
        set => SetProperty(ref _quickExtended, value);
    }

    public bool QuickRemote
    {
        get => _quickRemote;
        set => SetProperty(ref _quickRemote, value);
    }

    public int QuickIntervalMs
    {
        get => _quickIntervalMs;
        set => SetProperty(ref _quickIntervalMs, value);
    }

    public bool QuickCycling
    {
        get => _quickCycling;
        private set
        {
            if (SetProperty(ref _quickCycling, value))
                OnPropertyChanged(nameof(QuickCycleText));
        }
    }

    public string QuickCycleText => QuickCycling ? "停止周期" : "周期发送";

    public string DisplayFilterId
    {
        get => _displayFilterId;
        set => SetProperty(ref _displayFilterId, value);
    }

    public SendCommandItem? SelectedCommand
    {
        get => _selectedCommand;
        set
        {
            if (!SetProperty(ref _selectedCommand, value) || value is null)
                return;
            EditorName = value.Name;
            EditorIdHex = value.IdHex;
            EditorDataHex = value.DataHex;
            EditorExtended = value.IsExtended;
            EditorRemote = value.IsRemote;
            EditorIntervalMs = value.IntervalMs;
            RelayCommand.RaiseCanExecuteChanged();
        }
    }

    public AutoReplyRule? SelectedReply
    {
        get => _selectedReply;
        set
        {
            if (!SetProperty(ref _selectedReply, value) || value is null)
                return;
            ReplyName = value.Name;
            ReplyMatchId = value.MatchIdHex;
            ReplyMatchData = value.MatchDataHex;
            ReplyId = value.ReplyIdHex;
            ReplyData = value.ReplyDataHex;
            ReplyMatchExt = value.MatchExtended;
            ReplyAnyId = value.MatchAnyId;
            ReplyExt = value.ReplyExtended;
            ReplyRemoteFrame = value.ReplyRemote;
            ReplyDelayMs = value.DelayMs;
            RelayCommand.RaiseCanExecuteChanged();
        }
    }

    public string EditorName { get => _editorName; set => SetProperty(ref _editorName, value); }
    public string EditorIdHex { get => _editorIdHex; set => SetProperty(ref _editorIdHex, value); }
    public string EditorDataHex { get => _editorDataHex; set => SetProperty(ref _editorDataHex, value); }
    public bool EditorExtended { get => _editorExtended; set => SetProperty(ref _editorExtended, value); }
    public bool EditorRemote { get => _editorRemote; set => SetProperty(ref _editorRemote, value); }
    public int EditorIntervalMs { get => _editorIntervalMs; set => SetProperty(ref _editorIntervalMs, value); }

    public string ReplyName { get => _replyName; set => SetProperty(ref _replyName, value); }
    public string ReplyMatchId { get => _replyMatchId; set => SetProperty(ref _replyMatchId, value); }
    public string ReplyMatchData { get => _replyMatchData; set => SetProperty(ref _replyMatchData, value); }
    public string ReplyId { get => _replyId; set => SetProperty(ref _replyId, value); }
    public string ReplyData { get => _replyData; set => SetProperty(ref _replyData, value); }
    public bool ReplyMatchExt { get => _replyMatchExt; set => SetProperty(ref _replyMatchExt, value); }
    public bool ReplyAnyId { get => _replyAnyId; set => SetProperty(ref _replyAnyId, value); }
    public bool ReplyExt { get => _replyExt; set => SetProperty(ref _replyExt, value); }
    public bool ReplyRemoteFrame { get => _replyRemoteFrame; set => SetProperty(ref _replyRemoteFrame, value); }
    public int ReplyDelayMs { get => _replyDelayMs; set => SetProperty(ref _replyDelayMs, value); }

    public string LogHint
    {
        get => _logHint;
        private set => SetProperty(ref _logHint, value);
    }

    public CanFrameRecord? SelectedFrame { get; set; }

    public void PauseToggle() => IsPaused = !IsPaused;

    public void SaveConfig()
    {
        _config.DeviceIndex = SelectedDevice?.Index ?? 0;
        _config.CanIndex = SelectedChannel.Value;
        _config.BaudRateName = SelectedBaud.Name;
        _config.WorkMode = SelectedMode.Value;
        _config.SendType = SelectedSendType.Value;
        _config.AutoScroll = AutoScroll;
        _config.ShowTx = ShowTx;
        _config.AutoReplyEnabled = AutoReplyEnabled;
        _config.QuickIdHex = QuickIdHex;
        _config.QuickDataHex = QuickDataHex;
        _config.QuickExtended = QuickExtended;
        _config.QuickRemote = QuickRemote;
        _config.QuickIntervalMs = QuickIntervalMs;
        _config.DisplayFilterId = DisplayFilterId;
        _config.Commands = Commands.ToList();
        _config.AutoReplies = AutoReplies.ToList();
        try { ConfigService.Save(_config); } catch { /* ignore */ }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _flushTimer.Stop();
        StopAllCycles();
        _bus.FramesReceived -= OnFramesReceived;
        _bus.DeviceLost -= OnDeviceLost;
        _bus.ErrorOccurred -= OnDeviceLost;
        _bus.Dispose();
    }

    private bool CanSend() => IsOpen && SelectedMode.Value != 1;

    private void RefreshDevices()
    {
        var previous = SelectedDevice?.Index;
        Devices.Clear();
        try
        {
            foreach (var d in global::CanAssistant.DeviceProbe.QueryIsolated())
                Devices.Add(d);
            StatusDetail = Devices.Count == 0
                ? "未检测到 USBCAN 设备，可选择索引 0 后尝试打开。"
                : $"检测到 {Devices.Count} 台设备。";
        }
        catch (DllNotFoundException)
        {
            StatusDetail = "未找到 ControlCAN.dll，请确认已复制到程序目录。";
        }
        catch (BadImageFormatException)
        {
            StatusDetail = "ControlCAN.dll 位数不匹配，请使用 x64 版本。";
        }
        catch (Exception ex)
        {
            StatusDetail = "枚举设备失败: " + ex.Message;
        }

        if (Devices.Count == 0)
            LoadFallbackDevices();

        SelectedDevice = Devices.FirstOrDefault(d => d.Index == previous) ?? Devices[0];
    }

    private void LoadFallbackDevices()
    {
        if (Devices.Count > 0)
            return;
        Devices.Add(new UsbCanDeviceInfo { Index = 0, SerialNumber = "未检测，可尝试索引0", HardwareType = "USBCAN" });
        Devices.Add(new UsbCanDeviceInfo { Index = 1, SerialNumber = "索引1", HardwareType = "USBCAN" });
        SelectedDevice ??= Devices[0];
    }

    private void ToggleOpen()
    {
        if (IsOpen)
        {
            StopAllCycles();
            _bus.Close();
            IsOpen = false;
            StatusText = "未连接";
            StatusDetail = "设备已关闭";
            return;
        }

        if (SelectedDevice is null)
        {
            MessageBox.Show("请先选择设备。", "CAN 调试助手", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            _bus.Open(SelectedDevice.Index, SelectedChannel.Value, SelectedBaud.Timing0, SelectedBaud.Timing1, SelectedMode.Value);
            IsOpen = true;
            StatusText = "已连接";
            var sn = string.IsNullOrWhiteSpace(_bus.SerialNumber) ? "-" : _bus.SerialNumber;
            StatusDetail = $"{_bus.HardwareType}  SN:{sn}  FW:{_bus.FirmwareVersion}  {SelectedBaud.Name}  {SelectedChannel.Name}  {SelectedMode.Name}";
        }
        catch (Exception ex)
        {
            IsOpen = false;
            StatusText = "打开失败";
            StatusDetail = ex.Message;
            MessageBox.Show(ex.Message, "打开设备失败", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ResetCan()
    {
        try
        {
            _bus.Reset();
            StatusDetail = "CAN 通道已复位并重新启动。";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "复位失败", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ClearLog()
    {
        Frames.Clear();
        while (_pending.TryDequeue(out _)) { }
        RxCount = 0;
        TxCount = 0;
        ErrCount = 0;
        LogHint = string.Empty;
        RelayCommand.RaiseCanExecuteChanged();
    }

    private void ExportLog()
    {
        var dlg = new SaveFileDialog
        {
            Filter = "CSV 文件 (*.csv)|*.csv|文本文件 (*.txt)|*.txt",
            FileName = $"CAN_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
        };
        if (dlg.ShowDialog() != true)
            return;

        var sb = new StringBuilder();
        sb.AppendLine("时间,方向,通道,ID,帧类型,DLC,数据");
        foreach (var f in Frames)
            sb.AppendLine($"{f.Time:HH:mm:ss.fff},{f.Direction},{f.ChannelText},{f.IdText},{f.FrameTypeText},{f.Dlc},{f.DataText}");
        File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
    }

    private void SendQuick()
    {
        if (!TryBuildFrame(QuickIdHex, QuickExtended, QuickRemote, QuickDataHex, out var id, out var data, out var err))
        {
            MessageBox.Show(err, "发送参数错误", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        TryTransmit(id, QuickExtended, QuickRemote, data, true);
    }

    private void ToggleQuickCycle()
    {
        if (QuickCycling)
        {
            StopQuickCycle();
            return;
        }
        if (!TryBuildFrame(QuickIdHex, QuickExtended, QuickRemote, QuickDataHex, out _, out _, out var err))
        {
            MessageBox.Show(err, "发送参数错误", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        SendQuick();
        _quickTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Math.Max(1, QuickIntervalMs)) };
        _quickTimer.Tick += (_, _) =>
        {
            if (!IsOpen) { StopQuickCycle(); return; }
            SendQuick();
        };
        _quickTimer.Start();
        QuickCycling = true;
    }

    private void StopQuickCycle()
    {
        _quickTimer?.Stop();
        _quickTimer = null;
        QuickCycling = false;
    }

    private void AddCommandItem()
    {
        if (!ValidateEditor(out var err))
        {
            MessageBox.Show(err, "命令无效", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var item = BuildEditorCommand();
        Commands.Add(item);
        SelectedCommand = item;
        SaveConfig();
    }

    private void UpdateCommandItem()
    {
        if (SelectedCommand is null)
            return;
        if (!ValidateEditor(out var err))
        {
            MessageBox.Show(err, "命令无效", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        SelectedCommand.Name = EditorName.Trim();
        SelectedCommand.IdHex = EditorIdHex.Trim();
        SelectedCommand.DataHex = EditorDataHex.Trim();
        SelectedCommand.IsExtended = EditorExtended;
        SelectedCommand.IsRemote = EditorRemote;
        SelectedCommand.IntervalMs = Math.Max(1, EditorIntervalMs);
        SaveConfig();
    }

    private void DeleteCommandItem()
    {
        if (SelectedCommand is null)
            return;
        StopPresetTimer(SelectedCommand);
        Commands.Remove(SelectedCommand);
        SelectedCommand = Commands.FirstOrDefault();
        SaveConfig();
    }

    private void SendPreset(SendCommandItem? item)
    {
        item ??= SelectedCommand;
        if (item is null)
            return;
        if (!TryBuildFrame(item.IdHex, item.IsExtended, item.IsRemote, item.DataHex, out var id, out var data, out var err))
        {
            MessageBox.Show($"{item.Name}: {err}", "发送参数错误", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        TryTransmit(id, item.IsExtended, item.IsRemote, data, true);
    }

    private void TogglePresetCycle(SendCommandItem? item)
    {
        if (item is null)
            return;
        if (item.IsCycling)
        {
            StopPresetTimer(item);
            return;
        }
        SendPreset(item);
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Math.Max(1, item.IntervalMs)), Tag = item.Uid };
        timer.Tick += (_, _) =>
        {
            if (!IsOpen) { StopPresetTimer(item); return; }
            SendPreset(item);
        };
        _presetTimers[item.Uid] = timer;
        timer.Start();
        item.IsCycling = true;
    }

    private void StopPresetTimer(SendCommandItem item)
    {
        if (_presetTimers.Remove(item.Uid, out var timer))
            timer.Stop();
        item.IsCycling = false;
    }

    private void SendAllPresets()
    {
        foreach (var item in Commands.Where(c => c.Enabled))
            SendPreset(item);
    }

    private void LoadPresetToQuick()
    {
        if (SelectedCommand is null)
            return;
        QuickIdHex = SelectedCommand.IdHex;
        QuickDataHex = SelectedCommand.DataHex;
        QuickExtended = SelectedCommand.IsExtended;
        QuickRemote = SelectedCommand.IsRemote;
        QuickIntervalMs = SelectedCommand.IntervalMs;
    }

    private void AddReply()
    {
        if (!ValidateReply(out var err))
        {
            MessageBox.Show(err, "规则无效", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var rule = BuildEditorReply();
        AutoReplies.Add(rule);
        SelectedReply = rule;
        SaveConfig();
    }

    private void UpdateReply()
    {
        if (SelectedReply is null)
            return;
        if (!ValidateReply(out var err))
        {
            MessageBox.Show(err, "规则无效", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var src = BuildEditorReply();
        SelectedReply.Name = src.Name;
        SelectedReply.MatchIdHex = src.MatchIdHex;
        SelectedReply.MatchDataHex = src.MatchDataHex;
        SelectedReply.ReplyIdHex = src.ReplyIdHex;
        SelectedReply.ReplyDataHex = src.ReplyDataHex;
        SelectedReply.MatchExtended = src.MatchExtended;
        SelectedReply.MatchAnyId = src.MatchAnyId;
        SelectedReply.ReplyExtended = src.ReplyExtended;
        SelectedReply.ReplyRemote = src.ReplyRemote;
        SelectedReply.DelayMs = src.DelayMs;
        SaveConfig();
    }

    private void DeleteReply()
    {
        if (SelectedReply is null)
            return;
        AutoReplies.Remove(SelectedReply);
        SelectedReply = AutoReplies.FirstOrDefault();
        SaveConfig();
    }

    private void CopySelectedFrame()
    {
        if (SelectedFrame is null)
            return;
        var text = $"{SelectedFrame.TimeText} {SelectedFrame.Direction} {SelectedFrame.IdText} {SelectedFrame.FrameTypeText} [{SelectedFrame.Dlc}] {SelectedFrame.DataText}";
        Clipboard.SetText(text);
    }

    private void OnFramesReceived(IReadOnlyList<ReceivedCanFrame> raw)
    {
        var now = DateTime.Now;
        var records = new List<CanFrameRecord>(raw.Count);
        foreach (var f in raw)
        {
            var rec = new CanFrameRecord
            {
                Time = now,
                Direction = "RX",
                Channel = f.Channel,
                Id = f.Id,
                IsExtended = f.IsExtended,
                IsRemote = f.IsRemote,
                Dlc = f.Dlc,
                Data = f.Data,
                DeviceTimeStamp = f.DeviceTimeStamp,
                TimeFlag = f.TimeFlag
            };
            records.Add(rec);
            TryAutoReply(rec);
        }

        Interlocked.Add(ref _rxCount, records.Count);
        if (!IsPaused)
        {
            foreach (var r in records)
                _pending.Enqueue(r);
        }
    }

    private void TryAutoReply(CanFrameRecord frame)
    {
        if (!AutoReplyEnabled || !IsOpen || SelectedMode.Value == 1)
            return;

        List<AutoReplyRule> hits;
        lock (_replyLock)
            hits = AutoReplies.Where(r => r.Matches(frame)).ToList();

        foreach (var rule in hits)
        {
            if (!TryBuildFrame(rule.ReplyIdHex, rule.ReplyExtended, rule.ReplyRemote, rule.ReplyDataHex, out var id, out var data, out _))
                continue;
            var delay = Math.Max(0, rule.DelayMs);
            var ext = rule.ReplyExtended;
            var remote = rule.ReplyRemote;
            if (delay == 0)
            {
                TryTransmit(id, ext, remote, data, false);
            }
            else
            {
                _ = Task.Run(async () =>
                {
                    await Task.Delay(delay).ConfigureAwait(false);
                    TryTransmit(id, ext, remote, data, false);
                });
            }
        }
    }

    private void TryTransmit(uint id, bool extended, bool remote, byte[] data, bool alert)
    {
        try
        {
            TransmitAndLog(id, extended, remote, data);
        }
        catch (Exception ex)
        {
            Interlocked.Increment(ref _errCount);
            if (alert)
            {
                Application.Current?.Dispatcher.BeginInvoke(() =>
                    MessageBox.Show(ex.Message, "发送失败", MessageBoxButton.OK, MessageBoxImage.Warning));
            }
        }
    }

    private void TransmitAndLog(uint id, bool extended, bool remote, byte[] data)
    {
        var sent = _bus.Transmit(id, extended, remote, data, SelectedSendType.Value);
        if (sent < 1)
        {
            Interlocked.Increment(ref _errCount);
            return;
        }
        Interlocked.Add(ref _txCount, sent);
        var rec = new CanFrameRecord
        {
            Time = DateTime.Now,
            Direction = "TX",
            Channel = SelectedChannel.Value,
            Id = id,
            IsExtended = extended,
            IsRemote = remote,
            Dlc = (byte)data.Length,
            Data = data
        };
        if (!IsPaused && ShowTx)
            _pending.Enqueue(rec);
    }

    private void FlushPending()
    {
        RxCount = Interlocked.Read(ref _rxCount);
        TxCount = Interlocked.Read(ref _txCount);
        ErrCount = Interlocked.Read(ref _errCount);

        const int maxBatch = 400;
        var added = 0;
        while (added < maxBatch && _pending.TryDequeue(out var frame))
        {
            if (!PassesDisplayFilter(frame))
                continue;
            if (frame.Direction == "TX" && !ShowTx)
                continue;
            Frames.Add(frame);
            added++;
        }

        const int cap = 8000;
        if (Frames.Count > cap)
        {
            var remove = Frames.Count - cap + 500;
            for (var i = 0; i < remove && Frames.Count > 0; i++)
                Frames.RemoveAt(0);
        }

        LogHint = Frames.Count == 0 ? "等待接收 CAN 帧..." : string.Empty;
    }

    private bool PassesDisplayFilter(CanFrameRecord frame)
    {
        if (string.IsNullOrWhiteSpace(DisplayFilterId))
            return true;
        if (!HexUtil.TryParseId(DisplayFilterId, out var id))
            return true;
        return frame.Id == id;
    }

    private void OnDeviceLost(string message)
    {
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            StopAllCycles();
            IsOpen = false;
            StatusText = "已断开";
            StatusDetail = message;
            MessageBox.Show(message, "设备掉线", MessageBoxButton.OK, MessageBoxImage.Warning);
        });
    }

    private void StopAllCycles()
    {
        StopQuickCycle();
        foreach (var item in Commands.ToList())
            StopPresetTimer(item);
    }

    private SendCommandItem BuildEditorCommand() => new()
    {
        Name = string.IsNullOrWhiteSpace(EditorName) ? "未命名" : EditorName.Trim(),
        IdHex = EditorIdHex.Trim(),
        DataHex = EditorDataHex.Trim(),
        IsExtended = EditorExtended,
        IsRemote = EditorRemote,
        IntervalMs = Math.Max(1, EditorIntervalMs)
    };

    private AutoReplyRule BuildEditorReply() => new()
    {
        Name = string.IsNullOrWhiteSpace(ReplyName) ? "未命名" : ReplyName.Trim(),
        MatchIdHex = ReplyMatchId.Trim(),
        MatchDataHex = ReplyMatchData.Trim(),
        ReplyIdHex = ReplyId.Trim(),
        ReplyDataHex = ReplyData.Trim(),
        MatchExtended = ReplyMatchExt,
        MatchAnyId = ReplyAnyId,
        ReplyExtended = ReplyExt,
        ReplyRemote = ReplyRemoteFrame,
        DelayMs = Math.Max(0, ReplyDelayMs),
        Enabled = true
    };

    private bool ValidateEditor(out string error) =>
        TryBuildFrame(EditorIdHex, EditorExtended, EditorRemote, EditorDataHex, out _, out _, out error);

    private bool ValidateReply(out string error)
    {
        if (!ReplyAnyId && !HexUtil.TryParseId(ReplyMatchId, out _))
        {
            error = "匹配 ID 无效。";
            return false;
        }
        if (!string.IsNullOrWhiteSpace(ReplyMatchData) && !HexUtil.TryParseData(ReplyMatchData, out _, out error))
            return false;
        return TryBuildFrame(ReplyId, ReplyExt, ReplyRemoteFrame, ReplyData, out _, out _, out error);
    }

    private static bool TryBuildFrame(string idHex, bool extended, bool remote, string dataHex,
        out uint id, out byte[] data, out string error)
    {
        data = [];
        error = string.Empty;
        if (!HexUtil.TryParseId(idHex, out id))
        {
            error = "ID 无效，请输入十六进制，例如 123 或 0x18FF50E5。";
            return false;
        }
        if (extended)
        {
            if (id > 0x1FFFFFFF)
            {
                error = "扩展帧 ID 范围为 0 ~ 0x1FFFFFFF。";
                return false;
            }
        }
        else if (id > 0x7FF)
        {
            error = "标准帧 ID 范围为 0 ~ 0x7FF。";
            return false;
        }

        if (remote)
            return true;
        if (!HexUtil.TryParseData(dataHex, out data, out error))
            return false;
        return true;
    }
}
