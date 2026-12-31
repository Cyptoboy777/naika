"""Select four conversational clips before inference. No model-dependent filtering."""
import io, pathlib, re, json
import numpy as np
import soundfile as sf
import pyarrow.parquet as pq
from scipy.signal import resample_poly

out = pathlib.Path("voices")
out.mkdir(exist_ok=True)
credit = "Sarvam AI, Indic DiarBench, Telugu (CC BY 4.0), cropped and resampled to 16 kHz. https://huggingface.co/datasets/sarvamai/indic-diarbench https://creativecommons.org/licenses/by/4.0/"
(out/"credit.txt").write_text(credit)
n = 0
seen = set()
for batch in pq.ParquetFile("telugu.parquet").iter_batches(batch_size=1):
    row = batch.to_pylist()[0]
    segments = row["annotated_transcript"]
    if isinstance(segments,str): segments = json.loads(segments)
    for item in segments:
        start, end = float(item["start_time"]), float(item["end_time"])
        text = item["transcript"].strip()
        speaker = (row["recording_id"], item["speaker_id"])
        if speaker in seen or not 4 <= end-start <= 10: continue
        if not re.search("[అ-౿]",text) or not re.search("[a-zA-Z]{2}",text): continue
        if any(s is not item and min(end,float(s["end_time"]))-max(start,float(s["start_time"]))>.15 for s in segments): continue
        audio,rate=sf.read(io.BytesIO(row["audio"]["bytes"]),dtype="float32",always_2d=True)
        mono=audio[int(start*rate):int(end*rate)].mean(axis=1)
        if rate!=16000: mono=resample_poly(mono,16000,rate)
        if len(mono)<60000: continue
        seen.add(speaker)
        (out/f"human{n}.pcm").write_bytes((np.clip(mono,-1,1)*32767).astype("<i2").tobytes())
        (out/f"human{n}.txt").write_text(text,encoding="utf8")
        print(row["sample_id"], start,end)
        n+=1
        break
    if n==4: break
assert n==4, n
