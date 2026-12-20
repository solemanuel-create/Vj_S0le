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
    """Yield (bgr ndarray 240x320x3) whenever the app publishes a new seq."""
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
    ap.add_argument("--min-detection", type=float, default=0.35)
    # 0.3/0.35 (era 0.5/0.5): a segunda mao tem deteccao/presenca menores —
    # thresholds altos a descartavam em silencio e so' uma esfera aparecia.
    # Falsos positivos curtos sao absorvidos pelo decay de 750 ms do app.
    ap.add_argument("--min-tracking", type=float, default=0.3)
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
    last_log = 0.0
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
            labels = []
            if result.hand_landmarks:
                # mediapipe 0.10.x: hand_landmarks = lista de listas de
                # NormalizedLandmark (ja' e' a lista de 21 pontos — sem
                # .landmark). handedness pode vir mais curto: itera por
                # indice para nao descartar mao extra silenciosamente.
                handed_list = result.handedness or []
                detected = []
                for hi, hand_lm in enumerate(result.hand_landmarks):
                    handed = handed_list[hi] if hi < len(handed_list) else []
                    label = handed[0].category_name if handed else "?"
                    labels.append(label)
                    detected.append((label, hand_lm))
                # Bug real: com frames nao-espelhados o MediaPipe rotula as
                # DUAS maos igual (ex.: ['Left','Left']) — atribuir so' pelo
                # label fazia a 2a mao sobrescrever o buffer e só uma
                # esfera aparecia. Pass 1: label unico ocupa seu slot;
                # pass 2: duplicatas/sem-rotulo ocupam o slot livre.
                pending = []
                slot_l = slot_r = True
                for label, hand_lm in detected:
                    want_l = label == "Left"
                    if (want_l and slot_l) or (not want_l and slot_r):
                        buf = buf_l if want_l else buf_r
                    else:
                        pending.append((label, hand_lm))
                        continue
                    if want_l:
                        slot_l = False
                    else:
                        slot_r = False
                    for i, pt in enumerate(hand_lm[:N_LM]):
                        x = 1.0 - pt.x if args.mirror else pt.x
                        buf[i * 2] = x
                        buf[i * 2 + 1] = pt.y
                    n_hands += 1
                for label, hand_lm in pending:
                    if slot_l:
                        buf, want_l, slot_l = buf_l, True, False
                    elif slot_r:
                        buf, want_l, slot_r = buf_r, False, False
                    else:
                        break
                    for i, pt in enumerate(hand_lm[:N_LM]):
                        x = 1.0 - pt.x if args.mirror else pt.x
                        buf[i * 2] = x
                        buf[i * 2 + 1] = pt.y
                    n_hands += 1
                has_l = 0 if slot_l else 1
                has_r = 0 if slot_r else 1
                # maos ausentes no frame: zera o bloco para nao vazar pose velha
                if not has_l:
                    buf_l = [0.0] * PER_HAND
                if not has_r:
                    buf_r = [0.0] * PER_HAND
            # sonda throttled: mostra o que o detector esta vendo de fato
            if t0 - last_log >= 2.0:
                last_log = t0
                print(f"[hand_track_osc] hands={n_hands} {labels}", flush=True)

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
