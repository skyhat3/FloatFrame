"""Decode only the synthetic test media created by Checks.exe."""
from pathlib import Path
import sys
import subprocess
import re
import cv2
import numpy as np
import imageio_ffmpeg

folder = Path(__file__).resolve().parents[1] / "artifacts" / "checks"
ffmpeg = imageio_ffmpeg.get_ffmpeg_exe()
passed = 0


def check(valid, label):
    global passed
    if not valid:
        raise ValueError(label)
    print("PASS:", label)
    passed += 1


def decode(name):
    movie = folder / name
    stream = cv2.VideoCapture(str(movie))
    check(stream.isOpened(), f"{name}: opens in independent decoder")
    fps = stream.get(cv2.CAP_PROP_FPS)
    code = int(stream.get(cv2.CAP_PROP_FOURCC)).to_bytes(4, "little")
    check(code.lower() in (b"avc1", b"h264"), f"{name}: AVC / H.264")
    frames = []
    while True:
        ok, frame = stream.read()
        if not ok:
            break
        frames.append(frame)
    stream.release()
    print(f"{name}: {len(frames)} frames, {fps:.3f} fps, {len(frames)/fps:.3f} s")
    check(len(frames) > 1, f"{name}: multiple decoded frames")
    probe = subprocess.run([ffmpeg, "-nostdin", "-hide_banner", "-i", str(movie), "-f", "null", "-"],
                           stdout=subprocess.DEVNULL, stderr=subprocess.PIPE, check=True)
    return frames, fps, probe.stderr.decode("utf-8", errors="replace")


frames, fps, info = decode("synthetic.mp4")
check(len(frames) == 48 and abs(fps - 24) < .01, "Synthetic source: exactly 48 frames at 24 fps")
check(frames[0].shape == (360, 640, 3) and frames[0][12, 12, 0] > 230 and frames[0][-10, 12, 2] > 230,
      "Synthetic source: correct size, vertical orientation and color order")
check("Audio: aac" in info and "48000 Hz, stereo" in info, "AAC stream: 48 kHz stereo")
pcm = subprocess.check_output([ffmpeg, "-v", "error", "-nostdin", "-i", str(folder / "synthetic.mp4"),
                               "-map", "0:a:0", "-f", "s16le", "-ac", "1", "-ar", "48000", "-"])
wave = np.frombuffer(pcm, dtype="<i2").astype(float)
check(1.96 < len(wave) / 48000 < 2.07 and 1500 < np.mean(wave**2)**.5 < 6200,
      "Synthetic non-silent test signal and AAC duration")
del frames

if "--live" in sys.argv:
    frames, fps, info = decode("live-recording.mp4")
    check("Audio:" not in info, "Default recording has no audio stream")
    check(frames[0].shape == (540, 960, 3), "Only the selected 960 x 540 test board was recorded")
    check(all(f[194, 810, 2] > 230 and f[390, 810, 2] < 80 and f[390, 810, 0] > 60 for f in frames),
          "Sun and mountain pixels verify color and orientation throughout the clip")
    activity = [np.abs(f[470:492].astype(np.float32) - frames[0][470:492]).mean() for f in frames]
    check(max(activity) > 4, "Animated progress indicator changes in the video")
    timed = re.search(r"Duration: 00:00:([\d.]+)", info)
    check(timed and 1.9 < float(timed[1]) < 2.55, "Paused half-second was excluded from MP4 duration")
    dark = max((f[26:78, 350:606] < 100).all(axis=2).sum() for f in frames)
    check(dark < 25, f"Recording HUD excluded from all {len(frames)} frames (dark pixels max={dark})")
    print("Live duration from FFmpeg:", timed[1], "seconds")

print(f"Decoder assertions: {passed}")
