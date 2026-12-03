using System.Windows.Forms;
using VoiceTyper.Core.Abstractions;
using VoiceTyper.Infrastructure.Interop;

namespace VoiceTyper.Infrastructure.Output;

/// <summary>
/// Pastes text at the cursor of the focused window via clipboard + Ctrl+V, then restores the previous clipboard text.
/// When VoiceTyper itself has focus (dictation started/stopped from its window or tray), the text is only
/// left on the clipboard, since there is no other target to paste into.
/// </summary>
public sealed class ClipboardPasteOutput : ITextOutput
{
    private static readonly TimeSpan ModifierWait = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan RestoreDelay = TimeSpan.FromMilliseconds(250);

    public async Task WriteAsync(string text, CancellationToken cancellationToken = default)
    {
        // Held modifiers would turn Ctrl+V into e.g. Ctrl+Alt+V.
        var deadline = DateTime.UtcNow + ModifierWait;
        while (AnyModifierDown() && DateTime.UtcNow < deadline)
            await Task.Delay(20, cancellationToken);

        await RunOnStaThreadAsync(() => Paste(text));
    }

    private static void Paste(string text)
    {
        User32.GetWindowThreadProcessId(User32.GetForegroundWindow(), out var foregroundProcess);
        if (foregroundProcess == (uint)Environment.ProcessId)
        {
            Clipboard.SetDataObject(text, copy: true, retryTimes: 10, retryDelay: 50);
            return;
        }

        var previous = Clipboard.ContainsText() ? Clipboard.GetText() : null;

        Clipboard.SetDataObject(text, copy: true, retryTimes: 10, retryDelay: 50);
        User32.SendKeys((User32.VkControl, false), (User32.VkV, false), (User32.VkV, true), (User32.VkControl, true));

        if (previous is null)
            return;

        Thread.Sleep(RestoreDelay);
        Clipboard.SetDataObject(previous, copy: true, retryTimes: 10, retryDelay: 50);
    }

    private static bool AnyModifierDown() =>
        User32.IsDown(User32.VkControl) || User32.IsDown(User32.VkMenu) || User32.IsDown(User32.VkShift)
        || User32.IsDown(User32.VkLWin) || User32.IsDown(User32.VkRWin);

    private static Task RunOnStaThreadAsync(Action action)
    {
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                action();
                tcs.SetResult();
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return tcs.Task;
    }
}
