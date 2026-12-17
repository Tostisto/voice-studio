using VoiceStudio.Domain.Cloning;

namespace VoiceStudio.Lab.Api.Cloning;

internal sealed record RateRequest(string Round, int Sample, TakeRating? Rating);
