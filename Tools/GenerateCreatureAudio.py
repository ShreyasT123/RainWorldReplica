"""Synthesize the short, original creature effects used by the Unity prototype."""

from pathlib import Path

import librosa
import numpy as np
import soundfile as sf
from scipy import signal


SAMPLE_RATE = 48_000
OUTPUT_DIR = Path(__file__).resolve().parents[1] / "Assets" / "Resources" / "CreatureAudio"
RNG = np.random.default_rng(20261217)


def _envelope(length: int, attack: float = 0.02, release: float = 0.08) -> np.ndarray:
    """Return a smooth attack-and-release curve measured in seconds."""
    duration = length / SAMPLE_RATE
    attack_samples = max(1, int(attack * SAMPLE_RATE))
    release_samples = max(1, int(release * SAMPLE_RATE))
    curve = np.ones(length, dtype=np.float64)
    curve[:attack_samples] = np.linspace(0.0, 1.0, min(attack_samples, length))
    curve[-release_samples:] *= np.linspace(1.0, 0.0, min(release_samples, length))
    return curve


def _band_noise(duration: float, low_hz: float, high_hz: float) -> np.ndarray:
    """Make filtered noise with a frequency range suited to the sound texture."""
    count = int(duration * SAMPLE_RATE)
    raw = RNG.standard_normal(count)
    sos = signal.butter(5, [low_hz, high_hz], btype="bandpass", fs=SAMPLE_RATE, output="sos")
    return signal.sosfilt(sos, raw)


def _tone(frequency: np.ndarray, phase_offset: float = 0.0) -> np.ndarray:
    """Integrate a frequency curve into a continuous sine oscillator."""
    phase = phase_offset + 2.0 * np.pi * np.cumsum(frequency) / SAMPLE_RATE
    return np.sin(phase)


def _write(name: str, samples: np.ndarray) -> None:
    """Normalize and save mono PCM audio that Unity imports directly as a clip."""
    OUTPUT_DIR.mkdir(parents=True, exist_ok=True)
    audio = np.asarray(samples, dtype=np.float64)
    audio -= np.mean(audio)
    audio = librosa.util.normalize(audio, norm=np.inf) * 0.82
    sf.write(OUTPUT_DIR / f"{name}.wav", audio, SAMPLE_RATE, subtype="PCM_16")


def make_lizard_hiss() -> np.ndarray:
    """Layer a breathy high hiss over a rough, low reptilian throat vibration."""
    duration = 0.92
    count = int(duration * SAMPLE_RATE)
    hiss = librosa.effects.preemphasis(_band_noise(duration, 450.0, 10_500.0), coef=0.82)
    throat = _tone(np.linspace(118.0, 94.0, count)) * 0.16
    wavering = 0.72 + 0.18 * np.sin(2.0 * np.pi * np.linspace(0.0, 5.2, count))
    return (0.82 * hiss + throat) * _envelope(count, 0.10, 0.18) * wavering


def make_lizard_bite() -> np.ndarray:
    """Create a quick jaw snap with a hard transient and a short crunchy tail."""
    duration = 0.38
    count = int(duration * SAMPLE_RATE)
    noise = _band_noise(duration, 180.0, 9_800.0)
    click = _tone(np.linspace(1_150.0, 320.0, count))
    low_impact = _tone(np.linspace(92.0, 54.0, count))
    onset = np.exp(-np.arange(count) / (0.032 * SAMPLE_RATE))
    crunch = np.exp(-np.arange(count) / (0.11 * SAMPLE_RATE))
    return 0.88 * noise * onset + 0.34 * click * onset + 0.28 * low_impact * crunch


def make_leviathan_jaw_windup() -> np.ndarray:
    """Build a rising mechanical groan that foreshadows the leviathan's jaw strike."""
    duration = 0.78
    count = int(duration * SAMPLE_RATE)
    t = np.arange(count) / SAMPLE_RATE
    rumble = _tone(np.linspace(48.0, 83.0, count))
    metal = _tone(np.linspace(210.0, 510.0, count), 0.4)
    scrape = _band_noise(duration, 240.0, 2_600.0)
    pulse = 0.72 + 0.28 * np.sin(2.0 * np.pi * (3.0 + 5.0 * t) * t)
    return (0.60 * rumble + 0.26 * metal + 0.22 * scrape) * _envelope(count, 0.12, 0.10) * pulse


def make_leviathan_jaw_bite() -> np.ndarray:
    """Combine a deep jaw slam, steel-like resonance, and brief watery turbulence."""
    duration = 1.08
    count = int(duration * SAMPLE_RATE)
    t = np.arange(count) / SAMPLE_RATE
    impact = np.exp(-t / 0.20)
    low_slam = _tone(np.linspace(76.0, 34.0, count)) * impact
    resonance = _tone(np.linspace(720.0, 260.0, count), 0.2) * np.exp(-t / 0.34)
    clang = _band_noise(duration, 650.0, 7_500.0) * np.exp(-t / 0.13)
    water = _band_noise(duration, 180.0, 1_800.0) * np.exp(-np.maximum(0.0, t - 0.08) / 0.46)
    return 0.76 * low_slam + 0.37 * resonance + 0.44 * clang + 0.24 * water


def make_water_splash() -> np.ndarray:
    """Make a broad splash followed by small bubbling tones and a soft watery fade."""
    duration = 0.88
    count = int(duration * SAMPLE_RATE)
    t = np.arange(count) / SAMPLE_RATE
    splash = _band_noise(duration, 260.0, 8_400.0)
    splash_env = np.exp(-t / 0.23) * (1.0 - np.exp(-t / 0.012))
    bubbles = np.zeros(count, dtype=np.float64)
    for start, frequency, length in ((0.12, 440.0, 0.16), (0.29, 295.0, 0.20), (0.51, 510.0, 0.12)):
        first = int(start * SAMPLE_RATE)
        last = min(count, first + int(length * SAMPLE_RATE))
        local_t = np.arange(last - first) / SAMPLE_RATE
        bubble_env = np.exp(-local_t * 18.0)
        bubbles[first:last] += np.sin(2.0 * np.pi * frequency * local_t) * bubble_env
    return 0.78 * splash * splash_env + 0.22 * bubbles * _envelope(count, 0.01, 0.17)


if __name__ == "__main__":
    _write("LizardHiss", make_lizard_hiss())
    _write("LizardBite", make_lizard_bite())
    _write("LeviathanJawWindup", make_leviathan_jaw_windup())
    _write("LeviathanJawBite", make_leviathan_jaw_bite())
    _write("WaterSplash", make_water_splash())
