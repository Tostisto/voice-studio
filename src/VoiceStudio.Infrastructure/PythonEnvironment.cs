namespace VoiceStudio.Infrastructure;

internal static class PythonEnvironment
{
    public static string Program(string environment, string name) =>
        OperatingSystem.IsWindows()
            ? Path.Combine(environment, "Scripts", $"{name}.exe")
            : Path.Combine(environment, "bin", name);
}
