namespace VoiceStudio.Domain.Cloning;

public sealed record CloneTake(string File, TakeSettings? Settings, TakeRating? Rating = null, bool Ready = false);
