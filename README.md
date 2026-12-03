# VoiceTyper

Push-to-talk dictation for Windows. Hold a hotkey, speak, release: the text is pasted at the cursor.
Works for the microphone and for whatever the PC is playing (e.g. a colleague in a meeting).
Transcription runs locally with [transcribe.cpp](https://github.com/handy-computer/transcribe.cpp) and the
Parakeet Ultra model (GPU via Vulkan, CPU fallback). Optional cleanup with Claude.

![VoiceTyper main window](docs/images/general-dark.png)

## Features

- **Push-to-talk, anywhere.** Works in any app that accepts paste: terminals, VS Code, Claude Code, browsers, chat.
- **Hands-free mode.** For long dictations or meetings: press a shortcut once to start, again to stop. No key to hold.
- **Two sources.** Your microphone, or the PC's own audio, so you can grab what a colleague just said in a meeting.
- **Local and private.** Speech is transcribed on your machine. Nothing leaves the PC unless you turn on cleanup.
- **Fast.** About 0.2-1.5 s per sentence on an integrated GPU after warm-up.
- **Optional Claude cleanup.** Fixes punctuation, European Portuguese spelling and technical terms
  ("cloud code" becomes "Claude Code"), using your Claude Code login or the Anthropic API.
- **Single executable.** One self-contained `VoiceTyper.exe`; the model downloads on first run.

## Screenshots

| Recording | Transcribing |
|---|---|
| ![Recording overlay](docs/images/overlay-recording.png) | ![Transcribing overlay](docs/images/overlay-transcribing.png) |

The overlay sits at the bottom of the screen while a shortcut is held. It never takes focus, so the text lands where your cursor is.

| Hands-free | Models |
|---|---|
| ![Hands-free](docs/images/handsfree-dark.png) | ![Models](docs/images/models-dark.png) |

| Cleanup | Light theme |
|---|---|
| ![Cleanup](docs/images/cleanup-dark.png) | ![Light theme](docs/images/general-light.png) |

## Usage

| Shortcut | Records | Result |
|---|---|---|
| Hold `Ctrl+Alt+Space` | Microphone | Pasted at the cursor on release |
| Hold `Ctrl+Alt+S` | PC audio (WASAPI loopback) | Pasted at the cursor on release |
| Press `Ctrl+Alt+D`, speak, press again | Hands-free source (microphone or PC audio) | Pasted at the cursor on the second press |

Hands-free dictation can also be started from the **Hands-free** tab or the tray menu; started there, the text goes to
the clipboard and to "Last transcription", since VoiceTyper itself has the focus.

While recording, a small overlay at the bottom of the screen shows the input level and elapsed time,
then "Transcribing..." until the text is pasted. The main window shows the
status and last transcription and holds all settings (tabs: General, Hands-free, Models, Cleanup, About);
shortcuts are recorded by pressing them.
Closing the window keeps VoiceTyper in the tray (gray = loading, green = ready, red = recording, orange = transcribing).

## Distribution: single executable

```powershell
dotnet publish src/VoiceTyper.App -p:PublishProfile=SingleFile
```

Produces `artifacts\publish\VoiceTyper.exe` (~70 MB, self-contained: no .NET install needed). Copy it anywhere and run.
On first run it extracts the native engine to `%TEMP%\.net\VoiceTyper` and downloads the selected model
(~700 MB) into `%LOCALAPPDATA%\VoiceTyper\models`; the window shows the download progress.

## Development

```powershell
dotnet build
dotnet test
```

The first build downloads the transcribe.cpp native runtime (~54 MB) into `src/VoiceTyper.Infrastructure/obj/native`.
Debug with the `VoiceTyper` launch profile (`src/VoiceTyper.App/Properties/launchSettings.json`).

## Settings

Change settings in the main window and click **Save & restart** to apply them.
Settings are stored in `%APPDATA%\VoiceTyper\settings.json`.

| Setting | Default | Meaning |
|---|---|---|
| Model | Parakeet Ultra Q8_0 | Parakeet Ultra / TDT v3 or Whisper large-v3 (turbo), downloaded on first use |
| Language | `pt` | Language hint for the model (empty = auto-detect) |
| Microphone / PC audio hotkey | see above | `Ctrl`, `Alt`, `Shift`, `Win` + a letter, digit, `F1`-`F24` or `Space` |
| Hands-free shortcut / source | `Ctrl+Alt+D` / microphone | Press once to start, again to stop |
| Ignore recordings under | 300 ms | Accidental taps are ignored |
| Vocabulary | developer terms | Spellings the Claude post-processor should respect |
| Clean up text with Claude | off | Fix punctuation, pt-PT spelling and technical terms |
| Connection | Claude Code login | **Claude Code login**: runs the installed `claude` CLI (`claude -p`) with its own login, e.g. a Pro/Max subscription, no API credits. **Anthropic API**: uses API credits |
| Claude model | `claude-opus-5-5` | Model used for cleanup |
| Anthropic API key | empty | API connection only. Encrypted with Windows DPAPI (current user); empty falls back to `ANTHROPIC_API_KEY`, then to the `ant auth login` profile |

Post-processing sends the transcript text (not audio) to Claude; on any failure (CLI missing, timeout, no credits)
the raw transcript is pasted. Each cleanup adds about 2-4 s.

## Structure

- `VoiceTyper.Core` - contracts (`IAudioRecorder`, `ITranscriber`, `ITextPostProcessor`, `ITextOutput`, `IHotkeyListener`) and `DictationService`.
- `VoiceTyper.Infrastructure` - WASAPI capture (NAudio), transcribe.cpp interop, low-level keyboard hook, clipboard paste, Claude.
- `VoiceTyper.App` - tray icon, recording overlay, main window (HTML UI in `wwwroot`, hosted in WebView2), DI host.
- `tests/VoiceTyper.Tests` - xUnit tests.

## License

MIT, see [LICENSE](LICENSE). Third-party components keep their own licenses: transcribe.cpp (MIT),
NAudio (MIT), Parakeet models (CC-BY-4.0), Whisper models (MIT).
App icon based on "speech" by Edward Boatman from the Noun Project (public domain).
