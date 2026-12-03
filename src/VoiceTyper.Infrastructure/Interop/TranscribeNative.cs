using System.Runtime.InteropServices;

namespace VoiceTyper.Infrastructure.Interop;

/// <summary>P/Invoke surface of transcribe.cpp (include/transcribe.h, v0.5.x). Only what VoiceTyper uses.</summary>
internal static partial class TranscribeNative
{
    private const string Lib = "transcribe";

    public const int Ok = 0;
    public const int AbiRunParams = 2;

    [StructLayout(LayoutKind.Sequential)]
    public struct RunParams
    {
        public ulong StructSize;
        public int Task;
        public int Timestamps;
        public int Pnc;
        public int Itn;
        public int Diarize;
        public IntPtr Language;
        public IntPtr TargetLanguage;
        public byte KeepSpecialTags;
        public IntPtr Family;
        public int SpecKDrafts;
        public IntPtr Vocabulary;
        public int NVocabulary;
        public IntPtr Prompt;
        public IntPtr Prefix;
    }

    [LibraryImport(Lib, EntryPoint = "transcribe_status_string")]
    public static partial IntPtr StatusString(int status);

    [LibraryImport(Lib, EntryPoint = "transcribe_abi_struct_size")]
    public static partial nuint AbiStructSize(int which);

    [LibraryImport(Lib, EntryPoint = "transcribe_init_backends_default")]
    public static partial int InitBackendsDefault();

    [LibraryImport(Lib, EntryPoint = "transcribe_open", StringMarshalling = StringMarshalling.Utf8)]
    public static partial int Open(string path, IntPtr loadParams, IntPtr sessionParams, out IntPtr session);

    [LibraryImport(Lib, EntryPoint = "transcribe_session_free")]
    public static partial void SessionFree(IntPtr session);

    [LibraryImport(Lib, EntryPoint = "transcribe_get_model")]
    public static partial IntPtr GetModel(IntPtr session);

    [LibraryImport(Lib, EntryPoint = "transcribe_model_backend")]
    public static partial IntPtr ModelBackend(IntPtr model);

    [LibraryImport(Lib, EntryPoint = "transcribe_run_params_init")]
    public static partial void RunParamsInit(ref RunParams parameters);

    [LibraryImport(Lib, EntryPoint = "transcribe_run")]
    public static unsafe partial int Run(IntPtr session, float* pcm, int nSamples, ref RunParams parameters);

    [LibraryImport(Lib, EntryPoint = "transcribe_full_text")]
    public static partial IntPtr FullText(IntPtr session);

    public static string? Utf8(IntPtr ptr) => Marshal.PtrToStringUTF8(ptr);

    public static void Check(int status, string operation)
    {
        if (status != Ok)
            throw new TranscriptionException($"{operation} failed: {Utf8(StatusString(status))} ({status})");
    }
}

public sealed class TranscriptionException(string message) : Exception(message);
