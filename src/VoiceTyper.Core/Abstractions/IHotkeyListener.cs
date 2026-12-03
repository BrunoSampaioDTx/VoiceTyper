namespace VoiceTyper.Core.Abstractions;

/// <summary>
/// Raises push-to-talk events (Pressed when a hold hotkey goes down, Released when it goes up)
/// and Toggled when the hands-free hotkey is pressed.
/// </summary>
public interface IHotkeyListener : IDisposable
{
    event EventHandler<AudioSource>? Pressed;
    event EventHandler<AudioSource>? Released;
    event EventHandler<AudioSource>? Toggled;

    void Start();
}
