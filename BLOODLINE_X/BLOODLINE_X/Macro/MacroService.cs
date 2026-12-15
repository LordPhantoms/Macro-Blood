using System.Runtime.InteropServices;
using System.Threading;

namespace BLOODLINE_X.Macro;

public sealed class MacroService : IDisposable
{
    private const int VkRightButton = 0x02;
    private const int VkDelete = 0x2E;
    private const int VkHome = 0x24;
    private const int VkF8 = 0x77;
    private const int VkF9 = 0x78;
    private const uint InputKeyboard = 1;
    private const uint KeyUp = 0x0002;

    private readonly CancellationTokenSource _lifetime = new();
    private CancellationTokenSource? _activeMacro;
    private Task? _pollTask;
    private int _enabled = 1;
    private int _macroRunning;
    private int _holdMs = 30;
    private int _toggleVk = VkDelete;
    private bool _rightWasDown;
    private bool _toggleWasDown;
    private long _sessionCount;
    private int _disposed;

    public event Action<bool>? EnabledChanged;
    public event Action<string, int>? StepChanged;
    public event Action<long>? ComboCountChanged;
    public event Action<string>? StatusChanged;

    public bool IsEnabled => Volatile.Read(ref _enabled) == 1;
    public bool IsRunning => Volatile.Read(ref _macroRunning) == 1;
    public long SessionCount => Interlocked.Read(ref _sessionCount);

    public void Start(int holdMilliseconds, string toggleHotkey, bool enabled)
    {
        if (_pollTask is not null) return;
        _holdMs = Math.Clamp(holdMilliseconds, 5, 1000);
        _toggleVk = HotkeyToVirtualKey(toggleHotkey);
        Volatile.Write(ref _enabled, enabled ? 1 : 0);
        EnabledChanged?.Invoke(enabled);
        _pollTask = Task.Run(() => PollLoopAsync(_lifetime.Token));
        StatusChanged?.Invoke("Global input watcher is running.");
    }

    public void UpdateTiming(int holdMilliseconds) => Volatile.Write(ref _holdMs, Math.Clamp(holdMilliseconds, 5, 1000));
    public void UpdateHotkey(string hotkey) => Volatile.Write(ref _toggleVk, HotkeyToVirtualKey(hotkey));

    public void SetEnabled(bool enabled)
    {
        Volatile.Write(ref _enabled, enabled ? 1 : 0);
        if (!enabled) CancelActiveMacro();
        EnabledChanged?.Invoke(enabled);
        StatusChanged?.Invoke(enabled ? "Macro enabled. Waiting for right-button release." : "Macro disabled.");
    }

    public void Toggle() => SetEnabled(!IsEnabled);

    public void EmergencyStop()
    {
        SetEnabled(false);
        StatusChanged?.Invoke("Emergency stop executed.");
    }

    private async Task PollLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var rightDown = (GetAsyncKeyState(VkRightButton) & 0x8000) != 0;
                var toggleDown = (GetAsyncKeyState(Volatile.Read(ref _toggleVk)) & 0x8000) != 0;

                if (_rightWasDown && !rightDown && IsEnabled) TryStartMacro();
                if (!_toggleWasDown && toggleDown) Toggle();

                _rightWasDown = rightDown;
                _toggleWasDown = toggleDown;
                await Task.Delay(2, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { StatusChanged?.Invoke("Input watcher error: " + ex.Message); }
    }

    private void CancelActiveMacro()
    {
        var active = Interlocked.CompareExchange(ref _activeMacro, null, null);
        try { active?.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    private void TryStartMacro()
    {
        if (Interlocked.CompareExchange(ref _macroRunning, 1, 0) != 0) return;
        _activeMacro?.Dispose();
        var runCancellation = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _activeMacro = runCancellation;
        _ = Task.Run(() => ExecuteMacroAsync(runCancellation.Token));
    }

    private async Task ExecuteMacroAsync(CancellationToken cancellationToken)
    {
        var sequence = new (string Name, ushort Key)[]
        {
            ("Q", 0x51), ("E", 0x45), ("Q", 0x51), ("=", 0xBB)
        };

        var count = Interlocked.Increment(ref _sessionCount);
        ComboCountChanged?.Invoke(count);
        try
        {
            for (var i = 0; i < sequence.Length; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var step = sequence[i];
                StepChanged?.Invoke(step.Name, i);
                SendKey(step.Key, false);
                try { await Task.Delay(Volatile.Read(ref _holdMs), cancellationToken).ConfigureAwait(false); }
                finally { SendKey(step.Key, true); }
            }
            StepChanged?.Invoke(string.Empty, -1);
            StatusChanged?.Invoke("Combo completed.");
        }
        catch (OperationCanceledException)
        {
            StepChanged?.Invoke(string.Empty, -1);
            StatusChanged?.Invoke("Combo canceled; any held key was released.");
        }
        catch (Exception ex)
        {
            StepChanged?.Invoke(string.Empty, -1);
            StatusChanged?.Invoke("Macro input error: " + ex.Message);
        }
        finally
        {
            Interlocked.Exchange(ref _macroRunning, 0);
        }
    }

    private static void SendKey(ushort virtualKey, bool keyUp)
    {
        var input = new INPUT
        {
            Type = InputKeyboard,
            Data = new INPUTUNION { Keyboard = new KEYBDINPUT { VirtualKey = virtualKey, Scan = 0, Flags = keyUp ? KeyUp : 0, Time = 0, ExtraInfo = UIntPtr.Zero } }
        };
        if (SendInput(1, [input], Marshal.SizeOf<INPUT>()) != 1)
            throw new InvalidOperationException("Windows did not accept the simulated key event.");
    }

    private static int HotkeyToVirtualKey(string hotkey) => hotkey switch
    {
        "Home" => VkHome,
        "F8" => VkF8,
        "F9" => VkF9,
        _ => VkDelete
    };

    public async Task StopAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1) return;
        _lifetime.Cancel();
        CancelActiveMacro();
        if (_pollTask is not null)
        {
            try { await _pollTask.ConfigureAwait(false); } catch { }
        }
        // Give a canceled sequence its finally block so a key-down is always paired with key-up.
        for (var i = 0; i < 50 && IsRunning; i++) await Task.Delay(10).ConfigureAwait(false);
        _activeMacro?.Dispose();
        _lifetime.Dispose();
    }

    public void Dispose() => StopAsync().GetAwaiter().GetResult();

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint numberOfInputs, INPUT[] inputs, int sizeOfInput);

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint Type;
        public INPUTUNION Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct INPUTUNION
    {
        [FieldOffset(0)] public MOUSEINPUT Mouse;
        [FieldOffset(0)] public KEYBDINPUT Keyboard;
        [FieldOffset(0)] public HARDWAREINPUT Hardware;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int Dx; public int Dy; public uint MouseData; public uint Flags; public uint Time; public UIntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HARDWAREINPUT
    {
        public uint Message; public ushort ParamL; public ushort ParamH;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort VirtualKey;
        public ushort Scan;
        public uint Flags;
        public uint Time;
        public UIntPtr ExtraInfo;
    }
}
