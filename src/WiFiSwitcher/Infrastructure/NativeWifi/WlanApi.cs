using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace WiFiSwitcher.Infrastructure.NativeWifi;

internal sealed class WlanClientHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    public WlanClientHandle() : base(true) { }
    protected override bool ReleaseHandle() => WlanApi.WlanCloseHandle(handle, IntPtr.Zero) == 0;
}

internal static class WlanApi
{
    private const string Library = "wlanapi.dll";

    [DllImport(Library, ExactSpelling = true)]
    internal static extern uint WlanOpenHandle(uint version, IntPtr reserved, out uint negotiatedVersion, out WlanClientHandle handle);

    [DllImport(Library, ExactSpelling = true)]
    internal static extern uint WlanCloseHandle(IntPtr handle, IntPtr reserved);

    [DllImport(Library, ExactSpelling = true)]
    internal static extern uint WlanEnumInterfaces(WlanClientHandle handle, IntPtr reserved, out IntPtr list);

    [DllImport(Library, ExactSpelling = true)]
    internal static extern uint WlanGetProfileList(WlanClientHandle handle, in Guid interfaceId, IntPtr reserved, out IntPtr list);

    [DllImport(Library, ExactSpelling = true)]
    internal static extern uint WlanQueryInterface(WlanClientHandle handle, in Guid interfaceId, uint opcode,
        IntPtr reserved, out uint size, out IntPtr data, out uint valueType);

    [DllImport(Library, ExactSpelling = true, CharSet = CharSet.Unicode)]
    internal static extern uint WlanConnect(WlanClientHandle handle, in Guid interfaceId,
        in ConnectionParameters parameters, IntPtr reserved);

    [DllImport(Library, ExactSpelling = true)]
    internal static extern void WlanFreeMemory(IntPtr memory);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct InterfaceInfo
    {
        internal Guid Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] internal string Description;
        internal uint State;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct ProfileInfo
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] internal string Name;
        internal uint Flags;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct ConnectionParameters
    {
        internal uint Mode;
        [MarshalAs(UnmanagedType.LPWStr)] internal string Profile;
        internal IntPtr Ssid;
        internal IntPtr BssidList;
        internal uint BssType;
        internal uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Dot11Ssid
    {
        internal uint Length;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] internal byte[] Bytes;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct AssociationAttributes
    {
        internal Dot11Ssid Ssid;
        internal uint BssType;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)] internal byte[] Bssid;
        internal uint PhyType;
        internal uint PhyIndex;
        internal uint SignalQuality;
        internal uint RxRate;
        internal uint TxRate;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SecurityAttributes
    {
        internal int SecurityEnabled;
        internal int OneXEnabled;
        internal uint AuthenticationAlgorithm;
        internal uint CipherAlgorithm;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct ConnectionAttributes
    {
        internal uint State;
        internal uint Mode;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] internal string ProfileName;
        internal AssociationAttributes Association;
        internal SecurityAttributes Security;
    }
}
