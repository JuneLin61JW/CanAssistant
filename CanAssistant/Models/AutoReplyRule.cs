using CanAssistant.Helpers;

namespace CanAssistant.Models;

public sealed class AutoReplyRule : ObservableObject
{
    private string _name = "新规则";
    private bool _enabled = true;
    private string _matchIdHex = "123";
    private bool _matchExtended;
    private bool _matchAnyId;
    private string _matchDataHex = string.Empty;
    private string _replyIdHex = "456";
    private bool _replyExtended;
    private bool _replyRemote;
    private string _replyDataHex = "00";
    private int _delayMs;

    public Guid Uid { get; set; } = Guid.NewGuid();

    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    public bool Enabled
    {
        get => _enabled;
        set => SetProperty(ref _enabled, value);
    }

    public string MatchIdHex
    {
        get => _matchIdHex;
        set => SetProperty(ref _matchIdHex, value);
    }

    public bool MatchExtended
    {
        get => _matchExtended;
        set => SetProperty(ref _matchExtended, value);
    }

    public bool MatchAnyId
    {
        get => _matchAnyId;
        set => SetProperty(ref _matchAnyId, value);
    }

    /// <summary>为空表示不比较数据；填写则按前缀匹配（忽略空格）。</summary>
    public string MatchDataHex
    {
        get => _matchDataHex;
        set => SetProperty(ref _matchDataHex, value);
    }

    public string ReplyIdHex
    {
        get => _replyIdHex;
        set => SetProperty(ref _replyIdHex, value);
    }

    public bool ReplyExtended
    {
        get => _replyExtended;
        set => SetProperty(ref _replyExtended, value);
    }

    public bool ReplyRemote
    {
        get => _replyRemote;
        set => SetProperty(ref _replyRemote, value);
    }

    public string ReplyDataHex
    {
        get => _replyDataHex;
        set => SetProperty(ref _replyDataHex, value);
    }

    public int DelayMs
    {
        get => _delayMs;
        set => SetProperty(ref _delayMs, value);
    }

    public bool Matches(CanFrameRecord frame)
    {
        if (!Enabled)
            return false;
        if (frame.Direction != "RX")
            return false;
        if (frame.IsExtended != MatchExtended)
            return false;
        if (!MatchAnyId)
        {
            if (!HexUtil.TryParseId(MatchIdHex, out var mid) || mid != frame.Id)
                return false;
        }

        if (string.IsNullOrWhiteSpace(MatchDataHex))
            return true;
        if (frame.IsRemote)
            return false;
        if (!HexUtil.TryParseData(MatchDataHex, out var expected, out _))
            return false;
        if (expected.Length == 0)
            return true;
        if (frame.Dlc < expected.Length)
            return false;
        for (var i = 0; i < expected.Length; i++)
        {
            if (frame.Data[i] != expected[i])
                return false;
        }
        return true;
    }
}
