using System.Runtime.InteropServices;

namespace PadDeck;

/// <summary>Win32 declarations used by the app.</summary>
static unsafe class Native
{
    public delegate nint WndProc(nint hwnd, uint msg, nint w, nint l);
    public delegate nint HookProc(int code, nint w, nint l);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct WNDCLASSEX { public int cbSize; public uint style; public WndProc lpfnWndProc; public int cbClsExtra, cbWndExtra; public nint hInstance, hIcon, hCursor, hbrBackground; public string? lpszMenuName; public string lpszClassName; public nint hIconSm; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int W, H; }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; public readonly int Width => Right - Left; public readonly int Height => Bottom - Top; }
    [StructLayout(LayoutKind.Sequential)] public struct MSG { public nint hwnd; public uint message; public nint wParam, lParam; public uint time; public POINT pt; }
    [StructLayout(LayoutKind.Sequential)] public struct KBDLLHOOKSTRUCT { public int vkCode, scanCode, flags, time; public nint dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] public struct MSLLHOOKSTRUCT { public POINT pt; public int mouseData, flags, time; public nint dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] public struct RAWINPUTDEVICE { public ushort usUsagePage, usUsage; public uint dwFlags; public nint hwndTarget; }
    [StructLayout(LayoutKind.Sequential)] public struct RAWINPUTHEADER { public uint dwType, dwSize; public nint hDevice, wParam; }
    [StructLayout(LayoutKind.Sequential)] public struct RAWINPUTDEVICELIST { public nint hDevice; public uint dwType; }
    [StructLayout(LayoutKind.Explicit, Size = 32)] public struct RID_DEVICE_INFO { [FieldOffset(0)] public uint cbSize; [FieldOffset(4)] public uint dwType; [FieldOffset(8)] public uint vendor; [FieldOffset(12)] public uint product; [FieldOffset(16)] public uint version; [FieldOffset(20)] public ushort usagePage; [FieldOffset(22)] public ushort usage; }
    [StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public nint dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] public struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public nint dwExtraInfo; }
    [StructLayout(LayoutKind.Explicit)] public struct INPUTUNION { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
    [StructLayout(LayoutKind.Sequential)] public struct INPUT { public uint type; public INPUTUNION u; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
    [StructLayout(LayoutKind.Sequential)] public struct BITMAPINFOHEADER { public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant; }
    [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }

    // HID parser
    [StructLayout(LayoutKind.Explicit, Size = 64)] public struct HIDP_CAPS { [FieldOffset(0)] public ushort Usage; [FieldOffset(2)] public ushort UsagePage; [FieldOffset(4)] public ushort InputReportByteLength; [FieldOffset(44)] public ushort NumberLinkCollectionNodes; [FieldOffset(46)] public ushort NumberInputButtonCaps; [FieldOffset(48)] public ushort NumberInputValueCaps; }
    [StructLayout(LayoutKind.Explicit, Size = 72)] public struct HIDP_VALUE_CAPS { [FieldOffset(0)] public ushort UsagePage; [FieldOffset(2)] public byte ReportID; [FieldOffset(6)] public ushort LinkCollection; [FieldOffset(12)] public byte IsRange; [FieldOffset(18)] public ushort BitSize; [FieldOffset(36)] public uint Units; [FieldOffset(40)] public int LogicalMin; [FieldOffset(44)] public int LogicalMax; [FieldOffset(48)] public int PhysicalMin; [FieldOffset(52)] public int PhysicalMax; [FieldOffset(56)] public ushort Usage; [FieldOffset(58)] public ushort UsageMax; }
    public const int HIDP_STATUS_SUCCESS = 0x00110000;
    [DllImport("hid.dll")] public static extern int HidP_GetCaps(byte* preparsed, out HIDP_CAPS caps);
    [DllImport("hid.dll")] public static extern int HidP_GetValueCaps(int type, HIDP_VALUE_CAPS* caps, ref ushort n, byte* preparsed);
    [DllImport("hid.dll")] public static extern int HidP_GetUsageValue(int type, ushort page, ushort link, ushort usage, out uint value, byte* preparsed, byte* report, uint len);
    [DllImport("hid.dll")] public static extern int HidP_GetUsages(int type, ushort page, ushort link, ushort* usages, ref uint n, byte* preparsed, byte* report, uint len);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern ushort RegisterClassEx(ref WNDCLASSEX c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern nint CreateWindowEx(uint ex, string cls, string name, uint style, int x, int y, int w, int h, nint parent, nint menu, nint inst, nint param);
    [DllImport("user32.dll")] public static extern bool DestroyWindow(nint h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern nint DefWindowProc(nint h, uint m, nint w, nint l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetMessage(out MSG m, nint h, uint a, uint b);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern nint DispatchMessage(ref MSG m);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool PostMessage(nint h, uint m, nint w, nint l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern nint SendMessageTimeout(nint h, uint m, nint w, nint l, uint flags, uint ms, out nint result);
    [DllImport("user32.dll")] public static extern void PostQuitMessage(int c);
    [DllImport("user32.dll")] public static extern nint SetTimer(nint h, nint id, uint ms, nint fn);
    [DllImport("user32.dll")] public static extern bool KillTimer(nint h, nint id);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern nint GetModuleHandle(string? n);

    [DllImport("user32.dll", SetLastError = true)] public static extern nint SetWindowsHookEx(int id, HookProc fn, nint mod, uint thread);
    [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(nint h);
    [DllImport("user32.dll")] public static extern nint CallNextHookEx(nint h, int code, nint w, nint l);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll", SetLastError = true)] public static extern uint SendInput(uint n, INPUT* p, int size);

    [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterRawInputDevices(RAWINPUTDEVICE* d, uint n, uint size);
    [DllImport("user32.dll")] public static extern uint GetRawInputData(nint h, uint cmd, byte* data, ref uint size, uint header);
    [DllImport("user32.dll", EntryPoint = "GetRawInputDeviceInfoW")] public static extern uint GetRawInputDeviceInfo(nint dev, uint cmd, void* data, ref uint size);
    [DllImport("user32.dll")] public static extern uint GetRawInputDeviceList(RAWINPUTDEVICELIST* list, ref uint n, uint size);

    [DllImport("user32.dll")] public static extern bool ShowWindow(nint h, int cmd);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int hh, uint flags);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool UpdateLayeredWindow(nint h, nint dst, POINT* pos, SIZE* size, nint src, POINT* at, uint key, BLENDFUNCTION* b, uint flags);
    [DllImport("user32.dll")] public static extern nint GetDC(nint h);
    [DllImport("user32.dll")] public static extern int ReleaseDC(nint h, nint dc);
    [DllImport("gdi32.dll")] public static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] public static extern nint SelectObject(nint dc, nint o);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(nint o);
    [DllImport("gdi32.dll")] public static extern nint CreateDIBSection(nint dc, ref BITMAPINFOHEADER i, uint usage, out nint bits, nint sec, uint off);
    [DllImport("gdi32.dll", SetLastError = true)] public static extern bool BitBlt(nint dst, int x, int y, int w, int h, nint src, int sx, int sy, uint op);
    [DllImport("gdi32.dll")] public static extern bool GdiFlush();

    [DllImport("user32.dll")] public static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] public static extern nint MonitorFromPoint(POINT p, uint flags);
    [DllImport("user32.dll")] public static extern nint MonitorFromWindow(nint h, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(nint m, ref MONITORINFO i);
    [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(nint m, int type, out uint x, out uint y);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool LockWorkStation();
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(nint h, int attr, ref int v, int size);

    // External monitors (DDC/CI)
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] public struct PHYSICAL_MONITOR { public nint h; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string name; }
    [DllImport("dxva2.dll")] public static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(nint m, out uint n);
    [DllImport("dxva2.dll", CharSet = CharSet.Unicode)] public static extern bool GetPhysicalMonitorsFromHMONITOR(nint m, uint n, [Out] PHYSICAL_MONITOR[] a);
    [DllImport("dxva2.dll")] public static extern bool DestroyPhysicalMonitor(nint h);
    [DllImport("dxva2.dll")] public static extern bool GetMonitorBrightness(nint h, out uint min, out uint cur, out uint max);
    [DllImport("dxva2.dll")] public static extern bool SetMonitorBrightness(nint h, uint v);

    public static void Must(bool ok, string what) { if (!ok) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), what); }
}
