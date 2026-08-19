using System.Runtime.InteropServices;

namespace CanAssistant.Native;

/// <summary>
/// 创芯科技 ControlCAN.dll 声明（兼容 ZLG 接口，设备类型 USBCAN2 = 4）。
/// 结构体按 1 字节对齐，与二次开发说明书 V2.10 一致。
/// </summary>
internal static class ControlCanNative
{
    public const uint VCI_USBCAN2 = 4;
    public const int StatusOk = 1;
    public const int StatusUsbLost = -1;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    public unsafe struct VCI_BOARD_INFO
    {
        public ushort hw_Version;
        public ushort fw_Version;
        public ushort dr_Version;
        public ushort in_Version;
        public ushort irq_Num;
        public byte can_Num;
        public fixed byte str_Serial_Num[20];
        public fixed byte str_hw_Type[40];
        public fixed ushort Reserved[4];

        public string SerialNumber
        {
            get
            {
                fixed (byte* p = str_Serial_Num)
                    return ReadAscii(p, 20);
            }
        }

        public string HardwareType
        {
            get
            {
                fixed (byte* p = str_hw_Type)
                    return ReadAscii(p, 40);
            }
        }

        private static string ReadAscii(byte* p, int len)
        {
            var n = 0;
            while (n < len && p[n] != 0)
                n++;
            return n == 0 ? string.Empty : System.Text.Encoding.ASCII.GetString(p, n);
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public unsafe struct VCI_CAN_OBJ
    {
        public uint ID;
        public uint TimeStamp;
        public byte TimeFlag;
        public byte SendType;
        public byte RemoteFlag;
        public byte ExternFlag;
        public byte DataLen;
        public fixed byte Data[8];
        public fixed byte Reserved[3];
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct VCI_INIT_CONFIG
    {
        public uint AccCode;
        public uint AccMask;
        public uint Reserved;
        public byte Filter;
        public byte Timing0;
        public byte Timing1;
        public byte Mode;
    }

    [DllImport("ControlCAN.dll", CallingConvention = CallingConvention.StdCall)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]
    public static extern int VCI_OpenDevice(uint DevType, uint DevIndex, uint Reserved);

    [DllImport("ControlCAN.dll", CallingConvention = CallingConvention.StdCall)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]
    public static extern int VCI_CloseDevice(uint DevType, uint DevIndex);

    [DllImport("ControlCAN.dll", CallingConvention = CallingConvention.StdCall)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]
    public static extern int VCI_InitCAN(uint DevType, uint DevIndex, uint CANIndex, ref VCI_INIT_CONFIG pInitConfig);

    [DllImport("ControlCAN.dll", CallingConvention = CallingConvention.StdCall)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]
    public static extern int VCI_ReadBoardInfo(uint DevType, uint DevIndex, ref VCI_BOARD_INFO pInfo);

    [DllImport("ControlCAN.dll", CallingConvention = CallingConvention.StdCall)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]
    public static extern int VCI_GetReceiveNum(uint DevType, uint DevIndex, uint CANIndex);

    [DllImport("ControlCAN.dll", CallingConvention = CallingConvention.StdCall)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]
    public static extern int VCI_ClearBuffer(uint DevType, uint DevIndex, uint CANIndex);

    [DllImport("ControlCAN.dll", CallingConvention = CallingConvention.StdCall)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]
    public static extern int VCI_StartCAN(uint DevType, uint DevIndex, uint CANIndex);

    [DllImport("ControlCAN.dll", CallingConvention = CallingConvention.StdCall)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]
    public static extern int VCI_ResetCAN(uint DevType, uint DevIndex, uint CANIndex);

    [DllImport("ControlCAN.dll", CallingConvention = CallingConvention.StdCall)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]
    public static extern int VCI_Transmit(uint DeviceType, uint DeviceInd, uint CANInd,
        [In] VCI_CAN_OBJ[] pSend, uint Length);

    [DllImport("ControlCAN.dll", CallingConvention = CallingConvention.StdCall)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]
    public static extern int VCI_Receive(uint DevType, uint DevIndex, uint CANIndex,
        [Out] VCI_CAN_OBJ[] pReceive, uint Len, int WaitTime);

    [DllImport("ControlCAN.dll", CallingConvention = CallingConvention.StdCall)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]
    public static extern int VCI_UsbDeviceReset(uint DevType, uint DevIndex, uint Reserved);

    [DllImport("ControlCAN.dll", CallingConvention = CallingConvention.StdCall)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]
    public static extern uint VCI_FindUsbDevice2(IntPtr pInfo);
}
