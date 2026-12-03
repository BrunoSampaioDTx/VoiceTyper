using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading.Channels;
using Microsoft.Extensions.Options;
using VoiceTyper.Core;
using VoiceTyper.Core.Abstractions;
using VoiceTyper.Core.Hotkeys;
using VoiceTyper.Core.Options;
using VoiceTyper.Infrastructure.Interop;

namespace VoiceTyper.Infrastructure.Input;

/// <summary>
/// Global push-to-talk hotkeys via a low-level keyboard hook (RegisterHotKey has no key-up event).
/// The trigger key is swallowed; events are raised in order on a background thread so the hook returns fast.
/// </summary>
public sealed class LowLevelKeyboardHotkeyListener : IHotkeyListener
{
    private enum Kind { Press, Release, Toggle }

    private sealed record Binding(HotkeyChord Chord, AudioSource Source, bool IsToggle);

    private readonly Binding[] _bindings;
    private readonly Channel<(AudioSource Source, Kind Kind)> _events = Channel.CreateUnbounded<(AudioSource, Kind)>();
    private readonly User32.LowLevelKeyboardProc _proc;
    private Binding? _active; // binding whose trigger key is currently held down
    private IntPtr _hook;

    public LowLevelKeyboardHotkeyListener(IOptions<VoiceTyperOptions> options)
    {
        _bindings =
        [
            new(HotkeyChord.Parse(options.Value.MicrophoneHotkey), AudioSource.Microphone, IsToggle: false),
            new(HotkeyChord.Parse(options.Value.SystemAudioHotkey), AudioSource.SystemAudio, IsToggle: false),
            new(HotkeyChord.Parse(options.Value.HandsFree.Hotkey), options.Value.HandsFree.Source, IsToggle: true),
        ];
        _proc = HookProc; // keep the delegate alive while the hook is installed
    }

    public event EventHandler<AudioSource>? Pressed;
    public event EventHandler<AudioSource>? Released;
    public event EventHandler<AudioSource>? Toggled;

    /// <summary>Installs the hook. The calling thread must run a message loop.</summary>
    public void Start()
    {
        _hook = User32.SetWindowsHookEx(User32.WhKeyboardLl, _proc, User32.GetModuleHandle(null), 0);
        if (_hook == IntPtr.Zero)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to install keyboard hook.");

        _ = Task.Run(DispatchAsync);
    }

    private async Task DispatchAsync()
    {
        await foreach (var (source, kind) in _events.Reader.ReadAllAsync())
        {
            var handler = kind switch { Kind.Press => Pressed, Kind.Release => Released, _ => Toggled };
            handler?.Invoke(this, source);
        }
    }

    private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            var data = Marshal.PtrToStructure<User32.KbdLlHookStruct>(lParam);
            var message = (int)wParam;
            var isDown = message is User32.WmKeyDown or User32.WmSysKeyDown;
            var isUp = message is User32.WmKeyUp or User32.WmSysKeyUp;

            if ((data.Flags & User32.LlkhfInjected) == 0 && (isDown || isUp) && Handle((int)data.VkCode, isDown))
                return 1; // swallow the trigger key
        }

        return User32.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private bool Handle(int vk, bool isDown)
    {
        if (_active is { } active)
        {
            if (vk != active.Chord.VirtualKey)
                return false;

            if (!isDown)
            {
                _active = null;
                if (!active.IsToggle)
                    _events.Writer.TryWrite((active.Source, Kind.Release));
            }

            return true; // key-up, or auto-repeat while held
        }

        if (!isDown)
            return false;

        var modifiers = CurrentModifiers();
        foreach (var binding in _bindings)
        {
            if (binding.Chord.VirtualKey != vk || binding.Chord.Modifiers != modifiers)
                continue;

            if ((modifiers & (HotkeyModifiers.Alt | HotkeyModifiers.Win)) != 0)
                User32.SendKeys((User32.VkMask, false), (User32.VkMask, true));

            _active = binding;
            _events.Writer.TryWrite((binding.Source, binding.IsToggle ? Kind.Toggle : Kind.Press));
            return true;
        }

        return false;
    }

    private static HotkeyModifiers CurrentModifiers()
    {
        var m = HotkeyModifiers.None;
        if (User32.IsDown(User32.VkControl)) m |= HotkeyModifiers.Ctrl;
        if (User32.IsDown(User32.VkMenu)) m |= HotkeyModifiers.Alt;
        if (User32.IsDown(User32.VkShift)) m |= HotkeyModifiers.Shift;
        if (User32.IsDown(User32.VkLWin) || User32.IsDown(User32.VkRWin)) m |= HotkeyModifiers.Win;
        return m;
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero)
        {
            User32.UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }

        _events.Writer.TryComplete();
    }
}
