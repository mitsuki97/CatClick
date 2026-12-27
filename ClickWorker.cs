using System;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;

internal static class ClickWorker
{
    private const string StopName = @"Local\CatClick.Stop";
    private static readonly Hook KeyboardFilter = FilterKeyboard;
    private static readonly Hook MouseFilter = FilterMouse;
    private static IntPtr keyboardHook, mouseHook;
    private static bool stopped;
    private static long shieldUntil;
    private static readonly Stopwatch Clock = Stopwatch.StartNew();

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public IntPtr Window;
        public uint Id;
        public UIntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public int X, Y;
        public uint Private;
    }

    private delegate IntPtr Hook(int code, IntPtr message, IntPtr data);
    [DllImport("user32.dll")] private static extern IntPtr SetWindowsHookEx(int id, Hook callback, IntPtr module, uint thread);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr window, int id);
    [DllImport("user32.dll")] private static extern bool PeekMessage(out Message message, IntPtr window, uint min, uint max, uint remove);
    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extraInfo);

    private static IntPtr FilterKeyboard(int code, IntPtr message, IntPtr data)
    {
        if (code >= 0 && (Marshal.ReadInt32(data, 8) & 0x10) == 0)
        {
            int key = Marshal.ReadInt32(data);
            if (key == 0x70)
            {
                stopped = true;
                return new IntPtr(1);
            }
            if (Clock.ElapsedMilliseconds < shieldUntil)
                return new IntPtr(1);
        }
        return CallNextHookEx(IntPtr.Zero, code, message, data);
    }

    private static IntPtr FilterMouse(int code, IntPtr message, IntPtr data)
    {
        if (code >= 0 && (Marshal.ReadInt32(data, 12) & 1) == 0
            && Clock.ElapsedMilliseconds < shieldUntil)
            return new IntPtr(1);
        return CallNextHookEx(IntPtr.Zero, code, message, data);
    }

    private static bool WaitForStop(EventWaitHandle signal, int milliseconds)
    {
        long deadline = Clock.ElapsedMilliseconds + milliseconds;
        while (true)
        {
            Message message;
            while (PeekMessage(out message, IntPtr.Zero, 0, 0, 1))
            {
                if (message.Id == 0x0312)
                    return true;
            }
            if (stopped || signal.WaitOne(0))
                return true;

            long remaining = deadline - Clock.ElapsedMilliseconds;
            if (remaining <= 0)
                return false;
            signal.WaitOne((int)Math.Min(8, remaining));
        }
    }

    private static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--stop")
        {
            EventWaitHandle existing;
            if (EventWaitHandle.TryOpenExisting(StopName, out existing))
            {
                using (existing)
                    existing.Set();
            }
            return 0;
        }

        double frequency;
        int count;
        if (args.Length < 2 || args.Length > 4
            || !double.TryParse(args[0], NumberStyles.None, CultureInfo.InvariantCulture, out frequency)
            || frequency < 1 || double.IsInfinity(frequency)
            || !int.TryParse(args[1], out count) || count < 1 || count > 10000)
            return 2;

        bool alternate = false, shield = false;
        for (int arg = 2; arg < args.Length; arg++)
        {
            if (args[arg] == "ad")
                alternate = true;
            else if (args[arg] == "shield")
                shield = true;
            else
                return 2;
        }

        int interval = Math.Max(2, (int)Math.Round(1000.0 / frequency));
        int hold = Math.Min(100, Math.Max(1, interval * 4 / 5));
        using (var signal = new EventWaitHandle(false, EventResetMode.ManualReset, StopName))
        {
            if (!RegisterHotKey(IntPtr.Zero, 1, 0x4006, 0x77))
                return 4;
            try
            {
                if (!RegisterHotKey(IntPtr.Zero, 2, 0x4000, 0x70))
                    return 4;
                if (WaitForStop(signal, 3000))
                    return 3;

                if (shield)
                {
                    IntPtr module = GetModuleHandle(null);
                    keyboardHook = SetWindowsHookEx(13, KeyboardFilter, module, 0);
                    mouseHook = SetWindowsHookEx(14, MouseFilter, module, 0);
                    if (keyboardHook == IntPtr.Zero || mouseHook == IntPtr.Zero)
                        return 5;
                    shieldUntil = Clock.ElapsedMilliseconds + 120000;
                }

                for (int press = 0; press < count; press++)
                {
                    if (WaitForStop(signal, press == 0 ? 0 : interval - hold))
                        return 3;
                    byte key = (byte)(alternate && press % 2 == 1 ? 0x44 : 0x41);
                    bool stop;
                    keybd_event(key, 0, 0, UIntPtr.Zero);
                    try { stop = WaitForStop(signal, hold); }
                    finally { keybd_event(key, 0, 2, UIntPtr.Zero); }
                    if (stop)
                        return 3;
                }
                return 0;
            }
            finally
            {
                if (mouseHook != IntPtr.Zero)
                    UnhookWindowsHookEx(mouseHook);
                if (keyboardHook != IntPtr.Zero)
                    UnhookWindowsHookEx(keyboardHook);
                UnregisterHotKey(IntPtr.Zero, 2);
                UnregisterHotKey(IntPtr.Zero, 1);
            }
        }
    }
}
