using VoiceStudio.Domain.Audio;
using VoiceStudio.Domain.Projects;

namespace VoiceStudio.Application.Projects;

public interface IProjectStore
{
    public Task<IReadOnlyList<VoiceoverProject>> ListAsync(CancellationToken cancellationToken);

    public Task<VoiceoverProject?> FindAsync(Guid id, CancellationToken cancellationToken);

    public Task SaveAsync(VoiceoverProject project, CancellationToken cancellationToken);

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken);

    public Task SaveTakeAsync(Guid projectId, Guid segmentId, AudioClip audio, CancellationToken cancellationToken);

    public Task<AudioClip?> FindTakeAsync(Guid projectId, Guid segmentId, CancellationToken cancellationToken);

    public Task DeleteTakeAsync(Guid projectId, Guid segmentId, CancellationToken cancellationToken);
}
