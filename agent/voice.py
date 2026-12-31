"""Offline Telugu/English ASR and interruptible local Telugu speech."""
import base64
import io
import queue
import re
import subprocess
import threading
import time
import wave
from llm_router import RESOURCES


def unpack(line):
    kind, payload = line.strip().split(b" ", 1)
    if kind != b"pcm" or len(payload)>900000:
        raise ValueError("Invalid input")
    data = base64.b64decode(payload, validate=True)
    if not 3200 <= len(data) <= 640000 or len(data)%2:
        raise ValueError("Invalid PCM length")
    return data


class Recognizer:
    model = None

    def decode(self, raw):
        import numpy as np
        from shruti_onnx import Shruti
        audio = np.frombuffer(raw, dtype="<i2").astype(np.float32)/32768
        peak = np.max(np.abs(audio))
        if peak < .006:
            return ""
        if self.model is None:
            self.model = Shruti(str(RESOURCES/"telugu"), threads=2)
        audio *= min(4, .85/peak)
        return self.model.transcribe(audio, language="te", loops="cut")["text"].strip()


def synthesize(text):
    folder = RESOURCES/"speak"
    exe = next(folder.rglob("espeak-ng.exe"))
    data_dir = next(p for p in folder.rglob("espeak-ng-data") if p.is_dir())
    raw = subprocess.run([str(exe), "--path="+str(data_dir.parent), "-v", "te", "-b", "1",
                          "-s", "150", "--stdout", "--stdin"], cwd=exe.parent,
                         input=text[:650].encode(), timeout=12, check=True, capture_output=True,
                         creationflags=getattr(subprocess,"CREATE_NO_WINDOW",0)).stdout
    with wave.open(io.BytesIO(raw)) as src:
        frames = src.readframes(22050*100)
        output = io.BytesIO()
        with wave.open(output,"wb") as dest:
            dest.setparams(src.getparams())
            dest.writeframes(frames)
        return output.getvalue()


def telugu(result):
    if result.startswith("Verified "):
        return "పని పూర్తయింది. ఫైల్‌ను సేవ్ చేసి తనిఖీ చేశాను. " + result[9:]
    if result == "Drive is empty":
        return "ఫోల్డర్‌లో ఫైళ్లు లేవు."
    if re.search("[అ-౿]", result):
        return result
    return "పని ఫలితం ఇలా ఉంది.\n" + result


class Voice:
    def __init__(self, events):
        self.events = events
        self.audio = queue.Queue(3)
        self.rec = Recognizer()
        self.generation = 0
        self.playback = 0
        self.muted_until = 0
        self.active = False
        self.sound = True
        threading.Thread(target=self.loop,daemon=True).start()

    def cancel(self):
        self.generation += 1
        self.playback += 1
        self.muted_until = 0
        try:
            import winsound
            winsound.PlaySound(None,0)
        except (ImportError,RuntimeError):
            pass

    def feed(self, raw):
        if self.active and time.monotonic() >= self.muted_until:
            try:
                self.audio.put_nowait((self.generation,raw))
            except queue.Full:
                self.events.put(("log","మళ్ళీ చెప్పండి. గత వాక్యం ఇంకా పూర్తికాలేదు."))

    def loop(self):
        while True:
            generation, raw = self.audio.get()
            if generation != self.generation:
                continue
            try:
                text = self.rec.decode(raw)
                if text:
                    self.events.put(("voice",(generation,text)))
                else:
                    self.events.put(("log","స్పష్టంగా వినిపించలేదు. మళ్ళీ చెప్పండి."))
            except Exception as exc:
                self.events.put(("log","Mic recognition failed · "+type(exc).__name__))

    def say(self, text):
        if not self.sound:
            return
        self.playback += 1
        ticket = self.playback
        def speak():
            try:
                import winsound
                data = synthesize(text)
                if ticket != self.playback:
                    return
                self.muted_until = float("inf")
                try:
                    winsound.PlaySound(data, winsound.SND_MEMORY)
                finally:
                    if ticket == self.playback:
                        self.muted_until = time.monotonic()+.45
            except Exception:
                self.events.put(("log","తెలుగు ఆడియో అందుబాటులో లేదు. సమాధానం పైన చూడండి."))
        threading.Thread(target=speak,daemon=True).start()
