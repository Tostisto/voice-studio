using VoiceStudio.Domain.Cloning;

namespace VoiceStudio.Lab.Api.Cloning;

internal sealed record TakeView(string File, SettingsView? Settings, TakeRating? Rating, bool Ready);
