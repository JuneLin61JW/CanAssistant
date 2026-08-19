namespace CanAssistant.Models;

public sealed class AppConfig
{
    public uint DeviceIndex { get; set; }
    public uint CanIndex { get; set; }
    public string BaudRateName { get; set; } = "500 Kbps";
    public byte WorkMode { get; set; }
    public byte SendType { get; set; }
    public bool AutoScroll { get; set; } = true;
    public bool ShowTx { get; set; } = true;
    public bool AutoReplyEnabled { get; set; }
    public string QuickIdHex { get; set; } = "123";
    public string QuickDataHex { get; set; } = "00 01 02 03 04 05 06 07";
    public bool QuickExtended { get; set; }
    public bool QuickRemote { get; set; }
    public int QuickIntervalMs { get; set; } = 100;
    public string DisplayFilterId { get; set; } = string.Empty;
    public List<SendCommandItem> Commands { get; set; } = [];
    public List<AutoReplyRule> AutoReplies { get; set; } = [];
}
