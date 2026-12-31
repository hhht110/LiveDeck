using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace LiveDeck
{
    public sealed class GlobalHotkeyManager : IDisposable
    {
        private const int WM_HOTKEY = 0x0312;
        private const int WM_INPUT_DEVICE_CHANGE = 0x00FE;
        private const int WM_INPUT = 0x00FF;

        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        private const uint MOD_NOREPEAT = 0x4000;

        public const int IdModeMicOnly = 9201;
        public const int IdModeMicMusic = 9202;
        public const int IdModeMusicOnly = 9203;
        public const int IdModeMasterMute = 9204;
        public const int IdDeckStop = 9210;     // Play / Pause toggle hotkey
        public const int IdDeckHardStop = 9211; // Hard Stop & reset hotkey
        public const int IdSlotBase = 9300;

        private const uint VK_1 = 0x31;
        private const uint VK_2 = 0x32;
        private const uint VK_3 = 0x33;

        public const uint VK_MBUTTON = 0x04;
        public const uint VK_XBUTTON1 = 0x05;
        public const uint VK_XBUTTON2 = 0x06;
        public const uint JOY_VK_BASE = 0x10000;
        public const uint HID_VK_BASE = 0x20000;

        private const int VK_SHIFT = 0x10;
        private const int VK_CONTROL = 0x11;
        private const int VK_MENU = 0x12;

        private const uint RID_INPUT = 0x10000003;
        private const uint RIDEV_INPUTSINK = 0x00000100;
        private const uint RIDEV_DEVNOTIFY = 0x00002000;
        private const uint RIDEV_REMOVE = 0x00000001;
        private const uint RIDI_DEVICENAME = 0x20000007;

        private const uint RIM_TYPEMOUSE = 0;
        private const uint RIM_TYPEKEYBOARD = 1;
        private const uint RIM_TYPEHID = 2;

        private const ushort RI_MOUSE_MIDDLE_BUTTON_DOWN = 0x0010;
        private const ushort RI_MOUSE_BUTTON_4_DOWN      = 0x0040; // XButton1 down
        private const ushort RI_MOUSE_BUTTON_4_UP        = 0x0080; // XButton1 up
        private const ushort RI_MOUSE_BUTTON_5_DOWN      = 0x0100; // XButton2 down
        private const ushort RI_MOUSE_BUTTON_5_UP        = 0x0200; // XButton2 up
        private const ushort MouseTrackedButtonsMask     = RI_MOUSE_MIDDLE_BUTTON_DOWN | RI_MOUSE_BUTTON_4_DOWN | RI_MOUSE_BUTTON_5_DOWN;
        private const int RawInputBufferBytes            = 1024;
        private static readonly uint RawInputHeaderSize  = (uint)Marshal.SizeOf(typeof(RAWINPUTHEADER));
        private static readonly int RawHeaderDeviceOffset = Marshal.OffsetOf(typeof(RAWINPUTHEADER), "hDevice").ToInt32();

        private const ushort RI_KEY_BREAK = 0x01;
        private const uint JOY_RETURNBUTTONS = 0x0080;
        private const uint JOYERR_NOERROR = 0;
        private const int MaxJoysticks = 16;

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTDEVICE
        {
            public ushort usUsagePage;
            public ushort usUsage;
            public uint dwFlags;
            public IntPtr hwndTarget;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTHEADER
        {
            public uint dwType;
            public uint dwSize;
            public IntPtr hDevice;
            public IntPtr wParam;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JOYINFOEX
        {
            public uint dwSize;
            public uint dwFlags;
            public uint dwXpos;
            public uint dwYpos;
            public uint dwZpos;
            public uint dwRpos;
            public uint dwUpos;
            public uint dwVpos;
            public uint dwButtons;
            public uint dwButtonNumber;
            public uint dwPOV;
            public uint dwReserved1;
            public uint dwReserved2;
        }

        private sealed class InputBinding
        {
            public int Id;
            public uint Mods;
            public uint Vk;
            public string DeviceId;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterRawInputDevices([In] RAWINPUTDEVICE[] pRawInputDevices, uint uiNumDevices, uint cbSize);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetRawInputData(IntPtr hRawInput, uint uiCommand, IntPtr pData, ref uint pcbSize, uint cbSizeHeader);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetRawInputDeviceInfo(IntPtr hDevice, uint uiCommand, StringBuilder pData, ref uint pcbSize);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [DllImport("winmm.dll")]
        private static extern uint joyGetPosEx(uint uJoyID, ref JOYINFOEX pji);

        private IntPtr _hwnd = IntPtr.Zero;
        private IntPtr _rawInputBuf = IntPtr.Zero;
        private HwndSource _source;
        private bool _rawInputRegistered;
        private bool _hidKeypadRegistered;
        private bool _hidConsumerRegistered;
        private readonly List<int> _registeredIds = new List<int>();
        private readonly List<InputBinding> _mouseBindings = new List<InputBinding>();
        private readonly List<InputBinding> _rawKeyboardBindings = new List<InputBinding>();
        private readonly List<InputBinding> _joystickBindings = new List<InputBinding>();
        private readonly List<InputBinding> _hidBindings = new List<InputBinding>();
        private readonly HashSet<ulong> _pressedRawKeys = new HashSet<ulong>();
        private readonly Dictionary<IntPtr, string> _deviceNameCache = new Dictionary<IntPtr, string>();
        private readonly Dictionary<ulong, int> _lastMouseDownTick = new Dictionary<ulong, int>();
        private readonly Dictionary<IntPtr, uint> _activeHidCodeByDevice = new Dictionary<IntPtr, uint>();
        private readonly uint[] _prevJoyButtons = new uint[MaxJoysticks];
        private int _lastCaptureEndTick;

        public bool IsCapturing { get; set; }
        public event Action<int, string, uint> HotkeyPressed;
        public event Action<uint, uint, string> RawInputCaptured;

        public static string FormatShortDeviceLabel(string rawDeviceName)
        {
            if (string.IsNullOrWhiteSpace(rawDeviceName)) return "蓝牙/USB外设";
            // Standard USB HID path: VID_XXXX&PID_YYYY
            int vidIdx = rawDeviceName.IndexOf("VID_", StringComparison.OrdinalIgnoreCase);
            if (vidIdx >= 0)
            {
                int hashIdx = rawDeviceName.IndexOf('#', vidIdx);
                string part = (hashIdx > vidIdx) ? rawDeviceName.Substring(vidIdx, hashIdx - vidIdx) : rawDeviceName.Substring(vidIdx);
                int miIdx = part.IndexOf("&MI_", StringComparison.OrdinalIgnoreCase);
                if (miIdx > 0) part = part.Substring(0, miIdx);
                if (part.Length <= 24) return part.ToUpperInvariant();
            }
            // Bluetooth HID path: VID&XXXXXX_PID&YYYY (strip trailing &REV&...)
            int btVidIdx = rawDeviceName.IndexOf("VID&", StringComparison.OrdinalIgnoreCase);
            if (btVidIdx >= 0)
            {
                int hashIdx = rawDeviceName.IndexOf('#', btVidIdx);
                string part = (hashIdx > btVidIdx) ? rawDeviceName.Substring(btVidIdx, hashIdx - btVidIdx) : rawDeviceName.Substring(btVidIdx);
                int revIdx = part.IndexOf("&REV&", StringComparison.OrdinalIgnoreCase);
                if (revIdx > 0) part = part.Substring(0, revIdx);
                if (part.Length <= 28) return part.ToUpperInvariant();
            }
            return "蓝牙/USB外设";
        }

        private string GetRawInputDeviceName(IntPtr hDevice)
        {
            if (hDevice == IntPtr.Zero) return string.Empty;
            string cached;
            if (_deviceNameCache.TryGetValue(hDevice, out cached)) return cached;
            uint charCount = 0;
            GetRawInputDeviceInfo(hDevice, RIDI_DEVICENAME, null, ref charCount);
            if (charCount == 0 || charCount > 1024) return string.Empty;
            var sb = new StringBuilder((int)charCount + 1);
            uint got = GetRawInputDeviceInfo(hDevice, RIDI_DEVICENAME, sb, ref charCount);
            string name = (got != unchecked((uint)-1) && got > 0) ? sb.ToString().TrimEnd('\0').Trim() : string.Empty;
            if (!string.IsNullOrEmpty(name)) _deviceNameCache[hDevice] = name;
            return name;
        }

        public static bool IsMouseVk(uint vk)
        {
            return vk == VK_MBUTTON || vk == VK_XBUTTON1 || vk == VK_XBUTTON2;
        }

        public static bool IsJoystickVk(uint vk)
        {
            return (vk & 0xFFFF0000u) == JOY_VK_BASE;
        }

        public static bool IsHidVk(uint vk)
        {
            return (vk & 0xFFFF0000u) == HID_VK_BASE;
        }

        public static uint MakeHidVkFromReport(byte[] report, int offset, int sizeHid)
        {
            if (report == null || sizeHid <= 0 || offset < 0 || offset + sizeHid > report.Length) return 0;

            // All-zero payload means HID key/button release (when sizeHid >= 2, byte 0 is Report ID)
            int payloadStart = (sizeHid >= 2) ? (offset + 1) : offset;
            int payloadEnd = offset + sizeHid;
            bool allZero = true;
            for (int i = payloadStart; i < payloadEnd; i++)
            {
                if (report[i] != 0) { allZero = false; break; }
            }
            if (allZero) return 0;

            // Standard 3-byte Consumer Control report: [reportId, usageLo, usageHi]
            if (sizeHid == 3)
            {
                ushort u = (ushort)(report[offset + 1] | (report[offset + 2] << 8));
                switch (u)
                {
                    case 0x00E9: // Volume Up
                    case 0x00EA: // Volume Down
                    case 0x00E2: // Mute
                    case 0x00CD: // Play/Pause
                    case 0x00B5: // Next Track
                    case 0x00B6: // Prev Track
                    case 0x00B7: // Stop
                    case 0x0192: // Calculator
                    case 0x018A: // Mail
                    case 0x0223: // Home
                    case 0x0224: // Back
                    case 0x0225: // Forward
                        return HID_VK_BASE | u;
                }
            }

            // Deterministic 15-bit FNV-1a hash (bit 0x8000 marks non-standard/vendor HID reports)
            uint hash = 2166136261u;
            for (int i = offset; i < payloadEnd; i++)
            {
                hash ^= report[i];
                hash *= 16777619u;
            }
            uint code = hash & 0x7FFFu;
            if (code == 0) code = 1;
            return HID_VK_BASE | 0x8000u | code;
        }

        public static uint MakeJoystickVk(int joyId, int buttonIndex)
        {
            return JOY_VK_BASE | ((uint)(joyId & 0xFF) << 8) | (uint)(buttonIndex & 0xFF);
        }

        public static bool IsModifierVk(uint vk)
        {
            // Also ignore VK_NUMLOCK (0x90) so cheap Taobao async-NumLock keypads
            // never hijack capture with NumLock instead of Num1..Num9.
            return vk == 0x10 || vk == 0x11 || vk == 0x12 ||
                   vk == 0x5B || vk == 0x5C || vk == 0x90 ||
                   (vk >= 0xA0 && vk <= 0xA5);
        }

        public void Attach(Window window)
        {
            var helper = new WindowInteropHelper(window);
            _hwnd = helper.Handle;
            if (_hwnd == IntPtr.Zero) return;
            _source = HwndSource.FromHwnd(_hwnd);
            if (_source != null)
            {
                _source.AddHook(WndProc);
            }
            RegisterRawInput();
            SnapshotJoystickState();
        }

        private void RegisterRawInput()
        {
            if (_hwnd == IntPtr.Zero || _rawInputRegistered) return;
            uint cbSize = (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE));
            uint flags = RIDEV_INPUTSINK | RIDEV_DEVNOTIFY;

            // Core Mouse + Keyboard (guaranteed)
            var coreDevices = new[]
            {
                new RAWINPUTDEVICE { usUsagePage = 0x01, usUsage = 0x02, dwFlags = flags, hwndTarget = _hwnd }, // Mouse
                new RAWINPUTDEVICE { usUsagePage = 0x01, usUsage = 0x06, dwFlags = flags, hwndTarget = _hwnd }  // Keyboard / HID macro pads
            };
            _rawInputRegistered = RegisterRawInputDevices(coreDevices, (uint)coreDevices.Length, cbSize);

            // Optional extended HID registrations (never impact core Mouse/Keyboard if rejected)
            if (!_hidKeypadRegistered)
            {
                var keypad = new[]
                {
                    new RAWINPUTDEVICE { usUsagePage = 0x01, usUsage = 0x07, dwFlags = flags, hwndTarget = _hwnd } // Generic Numeric Keypad
                };
                _hidKeypadRegistered = RegisterRawInputDevices(keypad, 1, cbSize);
            }
            if (!_hidConsumerRegistered)
            {
                var consumer = new[]
                {
                    new RAWINPUTDEVICE { usUsagePage = 0x0C, usUsage = 0x01, dwFlags = flags, hwndTarget = _hwnd } // Consumer Control (knobs/remotes)
                };
                _hidConsumerRegistered = RegisterRawInputDevices(consumer, 1, cbSize);
            }
        }

        private void UnregisterRawInput()
        {
            uint cbSize = (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE));
            if (_rawInputRegistered)
            {
                var coreDevices = new[]
                {
                    new RAWINPUTDEVICE { usUsagePage = 0x01, usUsage = 0x02, dwFlags = RIDEV_REMOVE, hwndTarget = IntPtr.Zero },
                    new RAWINPUTDEVICE { usUsagePage = 0x01, usUsage = 0x06, dwFlags = RIDEV_REMOVE, hwndTarget = IntPtr.Zero }
                };
                RegisterRawInputDevices(coreDevices, (uint)coreDevices.Length, cbSize);
                _rawInputRegistered = false;
            }
            if (_hidKeypadRegistered)
            {
                var keypad = new[]
                {
                    new RAWINPUTDEVICE { usUsagePage = 0x01, usUsage = 0x07, dwFlags = RIDEV_REMOVE, hwndTarget = IntPtr.Zero }
                };
                RegisterRawInputDevices(keypad, 1, cbSize);
                _hidKeypadRegistered = false;
            }
            if (_hidConsumerRegistered)
            {
                var consumer = new[]
                {
                    new RAWINPUTDEVICE { usUsagePage = 0x0C, usUsage = 0x01, dwFlags = RIDEV_REMOVE, hwndTarget = IntPtr.Zero }
                };
                RegisterRawInputDevices(consumer, 1, cbSize);
                _hidConsumerRegistered = false;
            }
        }

        public void BeginCapture()
        {
            IsCapturing = true;
            _pressedRawKeys.Clear();
            UnregisterAll(clearPressedKeys: true);
            SnapshotJoystickState();
        }

        public void EndCapture()
        {
            IsCapturing = false;
            _lastCaptureEndTick = Environment.TickCount;
        }

        private void SnapshotJoystickState()
        {
            for (int j = 0; j < MaxJoysticks; j++)
            {
                var info = new JOYINFOEX { dwSize = (uint)Marshal.SizeOf(typeof(JOYINFOEX)), dwFlags = JOY_RETURNBUTTONS };
                if (joyGetPosEx((uint)j, ref info) == JOYERR_NOERROR)
                {
                    _prevJoyButtons[j] = info.dwButtons;
                }
                else
                {
                    _prevJoyButtons[j] = 0;
                }
            }
        }

        public void PollExternalControllers()
        {
            if (!IsCapturing && _joystickBindings.Count == 0) return;

            for (int j = 0; j < MaxJoysticks; j++)
            {
                var info = new JOYINFOEX { dwSize = (uint)Marshal.SizeOf(typeof(JOYINFOEX)), dwFlags = JOY_RETURNBUTTONS };
                if (joyGetPosEx((uint)j, ref info) != JOYERR_NOERROR)
                {
                    _prevJoyButtons[j] = 0;
                    continue;
                }

                uint cur = info.dwButtons;
                uint newlyPressed = cur & ~_prevJoyButtons[j];
                _prevJoyButtons[j] = cur;
                if (newlyPressed == 0) continue;

                for (int b = 0; b < 32; b++)
                {
                    if ((newlyPressed & (1u << b)) == 0) continue;
                    uint vk = MakeJoystickVk(j, b);
                    string joyDevId = string.Format("JOY:{0}", j);
                    if (IsCapturing)
                    {
                        var cap = RawInputCaptured;
                        if (cap != null) cap(0, vk, joyDevId);
                        return;
                    }
                    DispatchBinding(_joystickBindings, joyDevId, 0, vk);
                }
            }
        }

        public static string FormatKeyLabel(uint mods, uint vk)
        {
            if (vk == 0) return "未设置";
            if (IsJoystickVk(vk))
            {
                uint joyId = (vk >> 8) & 0xFF;
                uint btnIdx = vk & 0xFF;
                return string.Format("外设{0}·键{1}", joyId + 1, btnIdx + 1);
            }
            if (IsHidVk(vk))
            {
                uint usage = vk & 0xFFFFu;
                switch (usage)
                {
                    case 0x00E9: return "音量+";
                    case 0x00EA: return "音量-";
                    case 0x00E2: return "静音";
                    case 0x00CD: return "播放/停";
                    case 0x00B5: return "下一曲";
                    case 0x00B6: return "上一曲";
                    case 0x00B7: return "媒体停";
                    case 0x0192: return "计算器";
                    case 0x018A: return "邮件键";
                    case 0x0223: return "主页键";
                    case 0x0224: return "后退键";
                    case 0x0225: return "前进键";
                    default: return string.Format("HID-{0:X4}", usage);
                }
            }

            var sb = new StringBuilder();
            if ((mods & MOD_CONTROL) != 0) sb.Append("Ctrl+");
            if ((mods & MOD_ALT) != 0) sb.Append("Alt+");
            if ((mods & MOD_SHIFT) != 0) sb.Append("Shift+");

            if (vk == VK_MBUTTON) sb.Append("鼠标中键");
            else if (vk == VK_XBUTTON1) sb.Append("鼠标侧键1");
            else if (vk == VK_XBUTTON2) sb.Append("鼠标侧键2");
            else if (vk >= 0x60 && vk <= 0x69) sb.Append("Num").Append(vk - 0x60);
            else if (vk == 0x6A) sb.Append("Num*");
            else if (vk == 0x6B) sb.Append("Num+");
            else if (vk == 0x6D) sb.Append("Num-");
            else if (vk == 0x6E) sb.Append("Num.");
            else if (vk == 0x6F) sb.Append("Num/");
            else if (vk == 0xA6) sb.Append("后退键");
            else if (vk == 0xA7) sb.Append("前进键");
            else if (vk == 0xAD) sb.Append("静音");
            else if (vk == 0xAE) sb.Append("音量-");
            else if (vk == 0xAF) sb.Append("音量+");
            else if (vk == 0xB0) sb.Append("下一曲");
            else if (vk == 0xB1) sb.Append("上一曲");
            else if (vk == 0xB2) sb.Append("媒体停止");
            else if (vk == 0xB3) sb.Append("媒体播放");
            else if (vk >= 0x70 && vk <= 0x87) sb.Append("F").Append(vk - 0x70 + 1);
            else if (vk >= 0x30 && vk <= 0x39) sb.Append((char)vk);
            else if (vk >= 0x41 && vk <= 0x5A) sb.Append((char)vk);
            else if (vk == 0x20) sb.Append("Space");
            else if (vk == 0x25) sb.Append("←");
            else if (vk == 0x26) sb.Append("↑");
            else if (vk == 0x27) sb.Append("→");
            else if (vk == 0x28) sb.Append("↓");
            else if (vk == 0x21) sb.Append("PgUp");
            else if (vk == 0x22) sb.Append("PgDn");
            else if (vk == 0x23) sb.Append("End");
            else if (vk == 0x24) sb.Append("Home");
            else if (vk == 0x2D) sb.Append("Ins");
            else if (vk == 0xC0) sb.Append("`");
            else if (vk == 0xBD) sb.Append("-");
            else if (vk == 0xBB) sb.Append("=");
            else if (vk == 0xDB) sb.Append("[");
            else if (vk == 0xDD) sb.Append("]");
            else if (vk == 0xDC) sb.Append("\\");
            else if (vk == 0xBA) sb.Append(";");
            else if (vk == 0xDE) sb.Append("'");
            else if (vk == 0xBC) sb.Append(",");
            else if (vk == 0xBE) sb.Append(".");
            else if (vk == 0xBF) sb.Append("/");
            else
            {
                Key key = KeyInterop.KeyFromVirtualKey((int)vk);
                sb.Append(key == Key.None ? string.Format("VK{0:X2}", vk) : key.ToString());
            }
            return sb.ToString();
        }

        public static string FormatKeyBadgeLabel(uint mods, uint vk, string deviceTag)
        {
            string baseLabel = FormatKeyLabel(mods, vk);
            if (vk == 0 || string.IsNullOrEmpty(deviceTag)) return baseLabel;
            string shortBase = baseLabel
                .Replace("鼠标侧键1", "侧键1")
                .Replace("鼠标侧键2", "侧键2")
                .Replace("鼠标中键", "中键");
            return deviceTag + "·" + shortBase;
        }

        public void RegisterAll(
            IList<SongSlotConfig> slots,
            uint playPauseMods, uint playPauseVk, string playPauseDeviceId,
            uint hardStopMods, uint hardStopVk, string hardStopDeviceId,
            uint micOnlyMods, uint micOnlyVk, string micOnlyDeviceId,
            uint micMusicMods, uint micMusicVk, string micMusicDeviceId,
            uint musicOnlyMods, uint musicOnlyVk, string musicOnlyDeviceId,
            uint masterMuteMods = 0, uint masterMuteVk = 0, string masterMuteDeviceId = "")
        {
            if (_hwnd == IntPtr.Zero) return;
            UnregisterAll(clearPressedKeys: false);

            // 4-mode global hotkeys (customizable; default Ctrl+Shift+1/2/3/4)
            if (micOnlyVk != 0) RegisterBinding(IdModeMicOnly, micOnlyMods, micOnlyVk, micOnlyDeviceId);
            if (micMusicVk != 0) RegisterBinding(IdModeMicMusic, micMusicMods, micMusicVk, micMusicDeviceId);
            if (musicOnlyVk != 0) RegisterBinding(IdModeMusicOnly, musicOnlyMods, musicOnlyVk, musicOnlyDeviceId);
            if (masterMuteVk != 0) RegisterBinding(IdModeMasterMute, masterMuteMods, masterMuteVk, masterMuteDeviceId);

            // Play/Pause deck hotkey
            if (playPauseVk != 0)
            {
                RegisterBinding(IdDeckStop, playPauseMods, playPauseVk, playPauseDeviceId);
            }

            // Hard Stop deck hotkey
            if (hardStopVk != 0)
            {
                RegisterBinding(IdDeckHardStop, hardStopMods, hardStopVk, hardStopDeviceId);
            }

            // Per-slot custom hotkeys — only bind slots that actually have an existing audio file loaded
            if (slots != null)
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    var s = slots[i];
                    if (s != null && s.HotkeyVk != 0 &&
                        !string.IsNullOrEmpty(s.FilePath) && System.IO.File.Exists(s.FilePath))
                    {
                        RegisterBinding(IdSlotBase + i, s.HotkeyModifiers, s.HotkeyVk, s.HotkeyDeviceId);
                    }
                }
            }
        }

        private void RegisterBinding(int id, uint mods, uint vk, string deviceId)
        {
            string normDev = (deviceId ?? string.Empty).Trim();
            if (IsMouseVk(vk))
            {
                _mouseBindings.Add(new InputBinding { Id = id, Mods = mods, Vk = vk, DeviceId = normDev });
            }
            else if (IsJoystickVk(vk))
            {
                _joystickBindings.Add(new InputBinding { Id = id, Mods = 0, Vk = vk, DeviceId = normDev });
            }
            else if (IsHidVk(vk))
            {
                _hidBindings.Add(new InputBinding { Id = id, Mods = 0, Vk = vk, DeviceId = normDev });
            }
            else
            {
                // ALWAYS route keyboard hotkeys through Raw Input (WM_INPUT / RIDEV_INPUTSINK)
                // so every physical keyboard retains its exact hardware hDevice / DeviceId globally.
                // Win32 RegisterHotKey is device-blind and must never be used.
                _rawKeyboardBindings.Add(new InputBinding { Id = id, Mods = mods, Vk = vk, DeviceId = normDev });
            }
        }

        private void TryRegister(int id, uint mods, uint vk)
        {
            if (RegisterHotKey(_hwnd, id, mods, vk))
            {
                _registeredIds.Add(id);
            }
        }

        public void UnregisterAll(bool clearPressedKeys = true)
        {
            if (_hwnd != IntPtr.Zero)
            {
                for (int i = 0; i < _registeredIds.Count; i++)
                {
                    UnregisterHotKey(_hwnd, _registeredIds[i]);
                }
            }
            _registeredIds.Clear();
            _mouseBindings.Clear();
            _rawKeyboardBindings.Clear();
            _joystickBindings.Clear();
            _hidBindings.Clear();
            if (clearPressedKeys)
            {
                _pressedRawKeys.Clear();
                _lastMouseDownTick.Clear();
                _activeHidCodeByDevice.Clear();
            }
        }

        private static uint GetCurrentModifiers()
        {
            uint mods = 0;
            if ((GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0) mods |= MOD_CONTROL;
            if ((GetAsyncKeyState(VK_MENU) & 0x8000) != 0) mods |= MOD_ALT;
            if ((GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0) mods |= MOD_SHIFT;
            return mods;
        }

        private bool IsWithinPostCaptureGrace()
        {
            if (_lastCaptureEndTick == 0) return false;
            int elapsed = unchecked(Environment.TickCount - _lastCaptureEndTick);
            return elapsed >= 0 && elapsed < 220;
        }

        public void UpdateBindingDeviceId(int id, string deviceId)
        {
            string normDev = (deviceId ?? string.Empty).Trim();
            UpdateBindingDeviceIdInList(_rawKeyboardBindings, id, normDev);
            UpdateBindingDeviceIdInList(_mouseBindings, id, normDev);
            UpdateBindingDeviceIdInList(_joystickBindings, id, normDev);
            UpdateBindingDeviceIdInList(_hidBindings, id, normDev);
        }

        private static void UpdateBindingDeviceIdInList(List<InputBinding> list, int id, string normDev)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Id == id)
                {
                    list[i].DeviceId = normDev;
                }
            }
        }

        private void DispatchBinding(List<InputBinding> list, string deviceId, uint mods, uint vk)
        {
            string incoming = (deviceId ?? string.Empty).Trim();

            // Pass 1: Exact physical hardware DeviceId match (highest priority, zero cross-talk)
            if (!string.IsNullOrEmpty(incoming))
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var b = list[i];
                    if (b.Vk == vk && b.Mods == mods &&
                        !string.IsNullOrEmpty(b.DeviceId) &&
                        string.Equals(b.DeviceId, incoming, StringComparison.OrdinalIgnoreCase))
                    {
                        var handler = HotkeyPressed;
                        if (handler != null) handler(b.Id, incoming, vk);
                        return;
                    }
                }
            }

            // Pass 2: Unbound / factory-default fallback ONLY for bindings with empty DeviceId
            // (On first trigger, MainWindow auto-locks this binding to `incoming` so other devices immediately stop matching!)
            for (int i = 0; i < list.Count; i++)
            {
                var b = list[i];
                if (b.Vk == vk && b.Mods == mods && string.IsNullOrEmpty(b.DeviceId))
                {
                    var handler = HotkeyPressed;
                    if (handler != null) handler(b.Id, incoming, vk);
                    return;
                }
            }
        }

        private void HandleDeviceChange(IntPtr hDevice)
        {
            if (hDevice == IntPtr.Zero) return;
            _deviceNameCache.Remove(hDevice);
            _activeHidCodeByDevice.Remove(hDevice);

            ulong devPrefix = (ulong)(long)hDevice;
            var staleKeys = new List<ulong>();
            foreach (var k in _pressedRawKeys)
            {
                if ((k >> 16) == devPrefix) staleKeys.Add(k);
            }
            for (int i = 0; i < staleKeys.Count; i++) _pressedRawKeys.Remove(staleKeys[i]);

            var staleMouse = new List<ulong>();
            foreach (var kv in _lastMouseDownTick)
            {
                if ((kv.Key >> 16) == devPrefix) staleMouse.Add(kv.Key);
            }
            for (int i = 0; i < staleMouse.Count; i++) _lastMouseDownTick.Remove(staleMouse[i]);
        }

        private void HandleRawHidReport(IntPtr hDevice, string devName, byte[] report, int offset, int sizeHid)
        {
            uint hidVk = MakeHidVkFromReport(report, offset, sizeHid);
            if (hidVk == 0)
            {
                _activeHidCodeByDevice.Remove(hDevice);
                return;
            }
            uint prev;
            if (_activeHidCodeByDevice.TryGetValue(hDevice, out prev) && prev == hidVk)
            {
                return; // suppress repeat while button/knob remains held
            }
            _activeHidCodeByDevice[hDevice] = hidVk;

            if (IsCapturing)
            {
                var cap = RawInputCaptured;
                if (cap != null) cap(0, hidVk, devName);
            }
            else if (_hidBindings.Count > 0)
            {
                if (IsWithinPostCaptureGrace()) return;
                DispatchBinding(_hidBindings, devName, 0, hidVk);
            }
        }

        private void HandleRawMouseButtonDown(uint vk, IntPtr hDevice, string devName)
        {
            if (!IsCapturing)
            {
                if (IsWithinPostCaptureGrace()) return;
                ulong devKey = ((ulong)(long)hDevice << 16) | vk;
                int now = Environment.TickCount;
                int prev;
                if (_lastMouseDownTick.TryGetValue(devKey, out prev) &&
                    unchecked(now - prev) >= 0 && unchecked(now - prev) < 25)
                {
                    return; // Suppress micro-switch bounce chatter per physical mouse
                }
                _lastMouseDownTick[devKey] = now;
            }

            uint mods = GetCurrentModifiers();
            if (IsCapturing)
            {
                var cap = RawInputCaptured;
                if (cap != null) cap(mods, vk, devName);
            }
            else if (_mouseBindings.Count > 0)
            {
                DispatchBinding(_mouseBindings, devName, mods, vk);
            }
        }

        private void HandleRawInput(IntPtr hRawInput)
        {
            if (_rawInputBuf == IntPtr.Zero)
            {
                _rawInputBuf = Marshal.AllocHGlobal(RawInputBufferBytes);
            }

            uint dwSize = RawInputBufferBytes;
            uint got = GetRawInputData(hRawInput, RID_INPUT, _rawInputBuf, ref dwSize, RawInputHeaderSize);
            if (got == unchecked((uint)-1) || got < RawInputHeaderSize) return;

            int dataOffset = (int)RawInputHeaderSize;
            uint dwType = (uint)Marshal.ReadInt32(_rawInputBuf, 0);

            if (dwType == RIM_TYPEMOUSE)
            {
                if (got < RawInputHeaderSize + 8) return;
                ushort buttonFlags = (ushort)Marshal.ReadInt16(_rawInputBuf, dataOffset + 4);
                // Zero-alloc fast exit for 99.9% pure mouse-move packets during window drag/resize
                if ((buttonFlags & MouseTrackedButtonsMask) == 0) return;

                IntPtr hDevice = Marshal.ReadIntPtr(_rawInputBuf, RawHeaderDeviceOffset);
                string devName = GetRawInputDeviceName(hDevice);
                if ((buttonFlags & RI_MOUSE_MIDDLE_BUTTON_DOWN) != 0) HandleRawMouseButtonDown(VK_MBUTTON, hDevice, devName);
                if ((buttonFlags & RI_MOUSE_BUTTON_4_DOWN) != 0) HandleRawMouseButtonDown(VK_XBUTTON1, hDevice, devName);
                if ((buttonFlags & RI_MOUSE_BUTTON_5_DOWN) != 0) HandleRawMouseButtonDown(VK_XBUTTON2, hDevice, devName);
            }
            else if (dwType == RIM_TYPEKEYBOARD)
            {
                if (got < RawInputHeaderSize + 8) return;
                ushort flags = (ushort)Marshal.ReadInt16(_rawInputBuf, dataOffset + 2);
                ushort vkey = (ushort)Marshal.ReadInt16(_rawInputBuf, dataOffset + 6);
                if (vkey == 0 || vkey == 0xFF || IsModifierVk(vkey)) return;

                IntPtr hDevice = Marshal.ReadIntPtr(_rawInputBuf, RawHeaderDeviceOffset);
                ulong devKey = ((ulong)(long)hDevice << 16) | vkey;
                bool isUp = (flags & RI_KEY_BREAK) != 0;
                if (isUp)
                {
                    _pressedRawKeys.Remove(devKey);
                    return;
                }
                if (!_pressedRawKeys.Add(devKey)) return; // suppress key-repeat per physical keyboard

                string devName = GetRawInputDeviceName(hDevice);
                if (IsCapturing)
                {
                    // Leave Esc / Backspace / Delete to WPF PreviewKeyDown for cancel / clear
                    if (vkey == 0x1B || vkey == 0x08 || vkey == 0x2E) return;
                    uint mods = GetCurrentModifiers();
                    var cap = RawInputCaptured;
                    if (cap != null) cap(mods, vkey, devName);
                }
                else if (_rawKeyboardBindings.Count > 0)
                {
                    if (IsWithinPostCaptureGrace()) return;
                    uint mods = GetCurrentModifiers();
                    DispatchBinding(_rawKeyboardBindings, devName, mods, vkey);
                }
            }
            else if (dwType == RIM_TYPEHID)
            {
                if (got < RawInputHeaderSize + 8) return;
                int sizeHid = Marshal.ReadInt32(_rawInputBuf, dataOffset);
                int count = Marshal.ReadInt32(_rawInputBuf, dataOffset + 4);
                if (sizeHid <= 0 || sizeHid > 64 || count <= 0 || count > 16) return;
                long totalPayload = (long)sizeHid * count;
                if (dataOffset + 8 + totalPayload > got) return;

                IntPtr hDevice = Marshal.ReadIntPtr(_rawInputBuf, RawHeaderDeviceOffset);
                byte[] payload = new byte[totalPayload];
                Marshal.Copy(IntPtr.Add(_rawInputBuf, dataOffset + 8), payload, 0, (int)totalPayload);
                string devName = GetRawInputDeviceName(hDevice);
                for (int r = 0; r < count; r++)
                {
                    HandleRawHidReport(hDevice, devName, payload, r * sizeHid, sizeHid);
                }
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY)
            {
                if (!IsCapturing)
                {
                    int id = wParam.ToInt32();
                    var handler = HotkeyPressed;
                    if (handler != null) handler(id, string.Empty, 0);
                }
                handled = true;
            }
            else if (msg == WM_INPUT_DEVICE_CHANGE)
            {
                HandleDeviceChange(lParam);
            }
            else if (msg == WM_INPUT)
            {
                if (IsCapturing || _mouseBindings.Count > 0 || _rawKeyboardBindings.Count > 0 || _hidBindings.Count > 0)
                {
                    HandleRawInput(lParam);
                }
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            UnregisterAll();
            UnregisterRawInput();
            if (_rawInputBuf != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_rawInputBuf);
                _rawInputBuf = IntPtr.Zero;
            }
            if (_source != null)
            {
                _source.RemoveHook(WndProc);
                _source = null;
            }
        }
    }
}
