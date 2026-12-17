using VoiceStudio.Domain.Cloning;

namespace VoiceStudio.Lab.Api.Agents;

internal sealed record TakeLink(Uri? Audio, TakeRating? Rating);
