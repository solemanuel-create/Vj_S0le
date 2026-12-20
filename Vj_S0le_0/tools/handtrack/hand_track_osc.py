#!/usr/bin/env python3
"""hand_track_osc.py — MediaPipe HandLandmarker -> OSC -> Vj_S0le_0 (hand_osc).

Abre a camera (HD User Facing primeiro; Kinect/outra cam depois via
--camera N), detecta ate 2 maos (21 landmarks cada) e envia um datagrama
OSC /vj/hand/lm por frame para o listener do app (default 127.0.0.1:9001).

Layout dos args (87 floats, mesmo contrato de Tracking/HandLandmarkCore.cs):
  [0] nHands          [1] hasL   [2] hasR
  [3..44]   mao ESQUERDA: 21 landmarks x (x,y normalizados 0..1, y p/ baixo)
  [45..86]  mao DIREITA: idem

Modelo: tools/handtrack/models/hand_landmarker.task (MediaPipe Tasks API;
baixado do repositorio oficial de modelos se ausente).

No app: painel TRACKING -> fonte "hand: osc" -> ligar TRACKING.
O modulo OSC do app e ligado automaticamente ao escolher hand_osc.

Uso:
  pip install -r requirements.txt
  python hand_track_osc.py --camera 0
  python hand_track_osc.py --camera 1 --mirror   # espelha x (preview espelhado)
"""

import argparse
import sys
import time
import urllib.request
from pathlib import Path

import cv2
import mediapipe as mp
from mediapipe.tasks import python as mp_python
from mediapipe.tasks.python import vision
from pythonosc import udp_client

ADDR = "/vj/hand/lm"
N_LM = 21
PER_HAND = N_LM * 2
MODEL_URL = ("https://storage.googleapis.com/mediapipe-models/"
             "hand_landmarker/hand_landmarker/float16/1/hand_landmarker.task")
DEFAULT_MODEL = Path(__file__).resolve().parent / "models" / "hand_landmarker.task"


def ensure_model(path: Path) -> Path:
    if path.exists():
        return path
    path.parent.mkdir(parents=True, exist_ok=True)
    print(f"[hand_track_osc] baixando modelo -> {path}")
    urllib.request.urlretrieve(MODEL_URL, path)
    return path


def main() -> int:
    ap = argparse.ArgumentParser(description="MediaPipe Hands -> OSC /vj/hand/lm")
    ap.add_argument("--camera", type=int, default=0,
                    help="indice da camera (0 = padrao; HD User Facing pode ser outro)")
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
    ap.add_argument("--min-tracking", type=float, default=0.5)
    args = ap.parse_args()

    model_path = ensure_model(Path(args.model))

    cap = cv2.VideoCapture(args.camera, cv2.CAP_DSHOW)
    if not cap.isOpened():
        print(f"[hand_track_osc] FALHA ao abrir camera {args.camera}", file=sys.stderr)
        return 2
    cap.set(cv2.CAP_PROP_FRAME_WIDTH, args.width)
    cap.set(cv2.CAP_PROP_FRAME_HEIGHT, args.height)
    cap.set(cv2.CAP_PROP_FPS, args.fps)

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
    print(f"[hand_track_osc] camera={args.camera} {args.width}x{args.height} "
          f"-> osc {args.host}:{args.port} {ADDR} mirror={args.mirror}")

    buf_l = [0.0] * PER_HAND
    buf_r = [0.0] * PER_HAND
    period = 1.0 / max(1, args.fps)
    t_start = time.perf_counter()
    frame_idx = 0

    def send(msg):
        client.send_message(ADDR, msg)

    try:
        while True:
            t0 = time.perf_counter()
            ok, frame = cap.read()
            if not ok:
                time.sleep(0.01)
                continue
            rgb = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
            mp_image = mp.Image(image_format=mp.ImageFormat.SRGB, data=rgb)
            # timestamp monotonico crescente (exigencia do modo VIDEO)
            ts_ms = int((time.perf_counter() - t_start) * 1000)
            result = landmarker.detect_for_video(mp_image, ts_ms)

            n_hands = 0
            has_l = has_r = 0
            if result.hand_landmarks:
                for hand_lm, handed in zip(
                        result.hand_landmarks, result.handedness or []):
                    label = handed[0].category_name if handed else ""
                    buf = buf_l if label == "Left" else buf_r
                    for i, pt in enumerate(hand_lm.landmark[:N_LM]):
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
            frame_idx += 1

            dt = time.perf_counter() - t0
            if dt < period:
                time.sleep(period - dt)
    except KeyboardInterrupt:
        pass
    finally:
        landmarker.close()
        cap.release()
        # ultimo pacote com zero maos: o app decai os sinais em vez de ficar stale
        try:
            send([0.0, 0.0, 0.0] + [0.0] * (2 * PER_HAND))
        except Exception:
            pass
        print("[hand_track_osc] encerrado")
    return 0


if __name__ == "__main__":
    sys.exit(main())
