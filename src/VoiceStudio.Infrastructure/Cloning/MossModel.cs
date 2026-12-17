namespace VoiceStudio.Infrastructure.Cloning;

internal sealed record MossModel(string Id, string Name, string Python, IReadOnlyList<string> Arguments, string Weights)
{
    public bool Installed => File.Exists(Python) && Path.Exists(Weights);

    public static IReadOnlyList<MossModel> In(string home)
    {
        var large = Path.Combine(home, "models", "moss-tts-local");
        var nano = Path.Combine(home, "models", "moss-tts-nano");
        var nanoWeights = Path.Combine(nano, "weights");
        return
        [
            new(
                "moss-large",
                "MOSS-TTS-Local v1.5 (better, slow)",
                PythonEnvironment.Program(Path.Combine(large, "venv"), "python"),
                [Path.Combine(home, "workers", "moss_local_worker.py"), large],
                Path.Combine(large, "codec", "model-00003-of-00003.safetensors")),
            new(
                "moss-nano",
                "MOSS-TTS-Nano (fast, rough)",
                PythonEnvironment.Program(Path.Combine(nano, "venv"), "python"),
                [Path.Combine(home, "workers", "moss_nano_worker.py"), Path.Combine(nano, "code"), nanoWeights],
                nanoWeights),
        ];
    }
}
