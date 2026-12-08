namespace VoiceStudio.Infrastructure.Projects;

internal sealed class ProjectStoreOptions
{
    public const string Section = "Projects";

    public string Directory { get; init; } = "data/projects";
}
