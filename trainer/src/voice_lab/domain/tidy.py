import array
from collections.abc import Sequence

from voice_lab.domain.dataset import FULL_SCALE, SILENCE_DBFS, linear, rms, voiced_windows, window_size

_PAD_SECONDS = 0.1
_TARGET_DBFS = -20.0
_PEAK_DBFS = -1.0


def tidy(samples: Sequence[int], rate: int) -> array.array[int]:
    window = window_size(rate)
    flags = voiced_windows(samples, window, SILENCE_DBFS)
    loud = [index * window for index, voiced in enumerate(flags) if voiced]
    if not loud:
        return array.array("h", samples)

    pad = round(rate * _PAD_SECONDS)
    kept = samples[max(0, loud[0] - pad) : loud[-1] + window + pad]
    level = rms([value for start in loud for value in samples[start : start + window]])
    peak = max(abs(value) for value in kept)
    gain = min(linear(_TARGET_DBFS) / level, linear(_PEAK_DBFS) / peak)
    limit = FULL_SCALE - 1
    return array.array("h", (max(-limit, min(limit, round(value * gain))) for value in kept))
