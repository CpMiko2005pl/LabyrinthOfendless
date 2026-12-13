"""Prepare the six CC0 cues in Logs before importing. Sources and licenses are in ASSETS.md."""
import io
import zipfile
from pathlib import Path
from urllib.request import Request, urlopen

import numpy as np
import soundfile as sf

from measure import ROOT, master


STAGE = ROOT / "Logs" / "audio-cues"
OGA = "https://opengameart.org/sites/default/files/"


def download(url):
    with urlopen(Request(url, headers={"User-Agent": "Mozilla/5.0"}), timeout=30) as response:
        return io.BytesIO(response.read())


def cue(name, source, start=0, end=100):
    x, rate = sf.read(source, always_2d=True)
    x = x[round(rate * start):round(rate * end)].mean(axis=1)
    if start:
        n = round(.01 * rate)
        x[:n] *= np.linspace(0, 1, n)
        x[-n:] *= np.linspace(1, 0, n)
    path = STAGE / (name + ".wav")
    sf.write(path, x, rate, subtype="FLOAT")
    print(master(path, path))


if __name__ == "__main__":
    STAGE.mkdir(exist_ok=True, parents=True)
    whispers = download("https://cdn.freesound.org/previews/656/656439_9616576-hq.mp3")
    cue("whisper_01", whispers, 1.45, 6.45)
    whispers.seek(0)
    cue("whisper_02", whispers, 9, 14)
    cue("bandage_rustle_01", download(OGA + "rustling.ogg"), 2.335, 3.575)
    with zipfile.ZipFile(download(OGA + "lightswitch_1.zip")) as switches:
        cue("flashlight_switch_01", io.BytesIO(switches.read("light_switch_turn_off.mp3")))
    with zipfile.ZipFile(download(OGA + "UI_SFX_Set.zip")) as ui:
        cue("ui_hover_01", io.BytesIO(ui.read("rollover2.wav")))
        cue("ui_click_01", io.BytesIO(ui.read("click1.wav")))
