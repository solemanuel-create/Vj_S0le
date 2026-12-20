#!/usr/bin/env python3
"""hand_track_osc.py — MediaPipe HandLandmarker -> OSC -> Vj_S0le_0 (hand_osc).

Dois modos de entrada de video:

  --source app (DEFAULT): le frames do MemoryMappedFile
      Local\\VjSoleHandFrames que o APP publica (header 16B:
      magic 'HSF1' + w + h + seq int32, payload BGR 640x480).
      Vantagem: o app continua dono da camera — a layer webcam:*/camera
      pode mostrar a imagem E o tracking funciona ao mesmo tempo.
      Requer o app aberto com tracking fonte "hand: osc".

  --source camera --camera N: abre a camera direto via OpenCV
      (modo standalone — so funciona se o app NAO estiver usando a mesma
      camera; UVC e exclusivo no Windows).

Saida: um datagrama OSC /vj/hand/lm por frame para o listener do app
(default 127.0.0.1:9001).

Layout dos args (87 floats, mesmo contrato de Tracking/HandLandmarkCore.cs):
  [0] nHands          [1] hasL   [2] hasR
  [3..44]   mao ESQUERDA: 21 landmarks x (x,y normalizados 0..1, y p/ baixo)
  [45..86]  mao DIREITA: idem

Modelo: cache em %LOCALAPPDATA%\\VjSole0\\hand_landmarker.task (baixado do
repositorio oficial de modelos se ausente — path ASCII porque o TFLite
nao abre arquivos em pastas com acento).

Uso:
  pip install -r requirements.txt
  python hand_track_osc.py                      # modo app (recomendado)
  python hand_track_osc.py --source camera --camera 0 --mirror
"""

import argparse
import mmap
import os
import struct
import sys
import time
import urllib.request
from pathlib import Path

import cv2
import mediapipe as mp
import numpy as np
from mediapipe.tasks import python as mp_python
from mediapipe.tasks.python import vision
from pythonosc import udp_client

ADDR = "/vj/hand/lm"
N_LM = 21
PER_HAND = N_LM * 2
MODEL_URL = ("https://storage.googleapis.com/mediapipe-models/"
             "hand_landmarker/hand_landmarker/float16/1/hand_landmarker.task")
BUNDLED_MODEL = Path(__file__).resolve().parent / "models" / "hand_landmarker.task"
# MediaPipe/TFLite abre o .task via API ANSI — falha em paths com acento
# ("Projeto Padrão"). Cache ASCII obrigatório fora do repo.
DEFAULT_MODEL = (Path(os.environ.get("LOCALAPPDATA", Path.home()))
                 / "VjSole0" / "hand_landmarker.task")

# Contrato do mmap publicado pelo TrackingModule (TrackingModule.cs).
# Fase 24.6: 640x480 — melhor recall de 2 mãos que 320x240.
# Nome versionado com as dimensoes (ver TrackingModule.HandFwMapName):
# mmap stale de outra resolucao teria tamanho diferente e o Windows
# negaria o open com WinError 5.
MMAP_NAME = r"Local\VjSoleHandFrames_640x480"
MMAP_W, MMAP_H = 640, 480
MMAP_HEADER = 16
MMAP_SIZE = MMAP_HEADER + MMAP_W * MMAP_H * 3
MMAP_MAGIC = 0x31465348  # 'HSF1'


def ensure_model(path: Path) -> Path:
    if path.exists():
        return path
    path.parent.mkdir(parents=True, exist_ok=True)
    if BUNDLED_MODEL.exists():
        import shutil
        shutil.copyfile(BUNDLED_MODEL, path)
        return path
    print(f"[hand_track_osc] baixando modelo -> {path}")
    urllib.request.urlretrieve(MODEL_URL, path)
    return path


def iter_app_frames():
    """Yield (bgr ndarray 480x640x3) whenever the app publishes a new seq."""
    mm = mmap.mmap(-1, MMAP_SIZE, tagname=MMAP_NAME)
    last_seq = -1
    try:
        while True:
            magic, w, h, seq = struct.unpack_from("<iiii", mm, 0)
            if magic != MMAP_MAGIC or w != MMAP_W or h != MMAP_H:
                time.sleep(0.05)
                continue
            if seq == last_seq:
                time.sleep(1.0 / 60.0)
                continue
            last_seq = seq
            arr = np.frombuffer(mm, dtype=np.uint8,
                                count=MMAP_W * MMAP_H * 3,
                                offset=MMAP_HEADER)
            yield arr.reshape(MMAP_H, MMAP_W, 3)
    finally:
        mm.close()


def iter_camera_frames(cap, width, height, fps):
    while True:
        ok, frame = cap.read()
        if not ok:
            time.sleep(0.01)
            continue
        yield cv2.resize(frame, (width, height))


def main() -> int:
    ap = argparse.ArgumentParser(description="MediaPipe Hands -> OSC /vj/hand/lm")
    ap.add_argument("--source", choices=["app", "camera"], default="app",
                    help="app = frames do MemoryMappedFile do Vj_S0le (default); "
                         "camera = abre a webcam direto (conflita se o app usar)")
    ap.add_argument("--camera", type=int, default=0,
                    help="indice da camera (so --source camera)")
    ap.add_argument("--width", type=int, default=640)
    ap.add_argument("--height", type=int, default=480)
    ap.add_argument("--fps", type=int, default=30)
    ap.add_argument("--host", default="127.0.0.1")
    ap.add_argument("--port", type=int, default=9001,
                    help="porta OSC in do app (OscSettings.InPort)")
    ap.add_argument("--mirror", action="store_true",
                    help="espelha x (quando a preview e' espelhada)")
    ap.add_argument("--model", default=str(DEFAULT_MODEL))
    ap.add_argument("--min-detection", type=float, default=0.5)
    # Fase 24.7: min-tracking 0.5 -> 0.4 — o threshold de presenca/tracking
    # derrubava a 2a mao quando ela estava menor/distante ("so reconhece
    # uma"). 0.4 e' o valor que o ecossistema MediaPipe usa p/ recall de
    # multi-mao; custo = um pouco mais de jitter em maos limítrofes.
    ap.add_argument("--min-tracking", type=float, default=0.4)
    args = ap.parse_args()

    model_path = ensure_model(Path(args.model))

    cap = None
    if args.source == "camera":
        cap = cv2.VideoCapture(args.camera, cv2.CAP_DSHOW)
        if not cap.isOpened():
            print(f"[hand_track_osc] FALHA ao abrir camera {args.camera}",
                  file=sys.stderr)
            return 2
        cap.set(cv2.CAP_PROP_FRAME_WIDTH, args.width)
        cap.set(cv2.CAP_PROP_FRAME_HEIGHT, args.height)
        cap.set(cv2.CAP_PROP_FPS, args.fps)
        frames = iter_camera_frames(cap, args.width, args.height, args.fps)
        src_desc = f"camera={args.camera} {args.width}x{args.height}"
    else:
        frames = iter_app_frames()
        src_desc = f"mmap {MMAP_NAME} {MMAP_W}x{MMAP_H}"

    options = vision.HandLandmarkerOptions(
        base_options=mp_python.BaseOptions(model_asset_path=str(model_path)),
        running_mode=vision.RunningMode.VIDEO,
        num_hands=2,
        min_hand_detection_confidence=args.min_detection,
        min_hand_presence_confidence=args.min_tracking,
        min_tracking_confidence=args.min_tracking,
    )
    landmarker = vision.HandLandmarker.create_from_options(options)
    client = udp_client.SimpleUDPClient(args.host, args.port)
    print(f"[hand_track_osc] {src_desc} -> osc {args.host}:{args.port} "
          f"{ADDR} mirror={args.mirror}", flush=True)

    buf_l = [0.0] * PER_HAND
    buf_r = [0.0] * PER_HAND
    period = 1.0 / max(1, args.fps)
    t_start = time.perf_counter()

    def send(msg):
        client.send_message(ADDR, msg)

    try:
        for frame in frames:
            t0 = time.perf_counter()
            rgb = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
            mp_image = mp.Image(image_format=mp.ImageFormat.SRGB, data=rgb)
            # timestamp monotonico crescente (exigencia do modo VIDEO)
            ts_ms = int((time.perf_counter() - t_start) * 1000)
            result = landmarker.detect_for_video(mp_image, ts_ms)

            n_hands = 0
            has_l = has_r = 0
            if result.hand_landmarks:
                # zip() pararia na lista mais curta: se handedness vier
                # incompleta, a mao extra sumia ("so reconhece uma"). Itera
                # por indice e tolera handedness ausente (label="" -> Right,
                # mesmo fallback de antes).
                handed_list = result.handedness or []
                for hi, hand_lm in enumerate(result.hand_landmarks):
                    handed = handed_list[hi] if hi < len(handed_list) else []
                    label = handed[0].category_name if handed else ""
                    buf = buf_l if label == "Left" else buf_r
                    # NormalizedLandmarkList (.landmark) ou list[NormalizedLandmark]
                    # direto, conforme a versao do mediapipe.
                    pts = getattr(hand_lm, "landmark", hand_lm)
                    for i, pt in enumerate(pts[:N_LM]):
                        x = 1.0 - pt.x if args.mirror else pt.x
                        buf[i * 2] = x
                        buf[i * 2 + 1] = pt.y
                    if label == "Left":
                        has_l = 1
                    else:
                        has_r = 1
                    n_hands += 1
                # maos ausentes no frame: zera o bloco para nao vazar pose velha
                if not has_l:
                    buf_l = [0.0] * PER_HAND
                if not has_r:
                    buf_r = [0.0] * PER_HAND

            send(([float(n_hands), float(has_l), float(has_r)]
                  + buf_l + buf_r))

            dt = time.perf_counter() - t0
            if dt < period:
                time.sleep(period - dt)
    except KeyboardInterrupt:
        pass
    finally:
        landmarker.close()
        if cap is not None:
            cap.release()
        # ultimo pacote com zero maos: o app decai os sinais em vez de ficar stale
        try:
            send([0.0, 0.0, 0.0] + [0.0] * (2 * PER_HAND))
        except Exception:
            pass
        print("[hand_track_osc] encerrado", flush=True)
    return 0


if __name__ == "__main__":
    sys.exit(main())
