namespace VoiceStudio.Application.Speech;

public enum SpeechError
{
    None,
    EmptyText,
    TextTooLong,
    SpeedOutOfRange,
    UnknownVoice,
    TooManyPronunciations,
    MissingRespelling,
    EngineUnavailable,
    Unexpected,
}
