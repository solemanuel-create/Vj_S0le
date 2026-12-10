using System;

namespace Vj_S0le_0.Tracking;

/// <summary>Um blob detectado num frame (coordenadas normalizadas 0..1).</summary>
public struct BlobInfo
{
    public int Id;
    public float X;
    public float Y;
    public float Area;
    public float Energy;
}

/// <summary>Resultado do último <see cref="BlobTrackerCore.Update"/> — buffers
/// reutilizados, sem alocação por frame.</summary>
public sealed class BlobFrame
{
    public int BlobCount;
    public int ChangedPixels;
    public long DiffSum;
    public float CentroidX = 0.5f;
    public float CentroidY = 0.5f;
    public long UpperLeftSum;
    public long UpperRightSum;
    public readonly BlobInfo[] Blobs = new BlobInfo[BlobTrackerCore.MaxBlobs];
}

/// <summary>
/// Núcleo puro de blob tracking — adaptação da ideia do BlobTrack
/// (diferença contra fundo aprendido -> BFS em componentes -> IDs por
/// associação de centróide) para a grade 80x60 do webcam_motion.
///
/// Diferenças deliberadas do original:
/// - Fundo = EMA por pixel que aprende rápido onde NÃO há diferença, mais uma
///   deriva global bem mais lenta em todos os pixels (absorve mudança de luz
///   ambiente sem "salvar" o sujeito). Objeto parado continua detectado por
///   um bom tempo — melhor para presença em VJ do que a absorção agressiva
///   de ~8 frames do original.
/// - IDs por associação gulosa de centróide (sem previsão/trilhas completas)
///   — suficiente para efeitos que usam "o blob mais forte"; trilhas
///   completas ficam para um incremento futuro se necessário.
/// - Sem ROI, sem device profile, sem Web Audio — aqui só a visão.
/// </summary>
public sealed class BlobTrackerCore
{
    public const int MaxBlobs = 16;

    private readonly int _w;
    private readonly int _h;
    private readonly int _count;

    private readonly float[] _bg;       // fundo aprendido (luma 0..255)
    private readonly byte[] _mask;       // diff > threshold
    private readonly int[] _queue;       // BFS
    private readonly int[] _labels;      // -1 fundo, -2 mudou s/ label, -3 em processamento
    private readonly BlobInfo[] _prevBlobs;
    private readonly bool[] _prevUsed;
    private bool _bgPrimed;
    private int _prevCount;
    private int _nextId = 1;

    /// <summary>Taxa de aprendizado do fundo em pixels SEM diferença (0..1).</summary>
    public float LearnRate { get; set; } = 0.04f;
    /// <summary>Deriva global dos pixels SEM diferença (absorve luz ambiente).</summary>
    public float DriftRate { get; set; } = 0.008f;
    /// <summary>Deriva ainda mais lenta aplicada a pixels COM diferença.</summary>
    public float ChangedDriftRate { get; set; } = 0.0004f;
    /// <summary>Diff mínimo (/255) para contar como mudança.</summary>
    public int Threshold { get; set; } = 14;
    /// <summary>Área mínima do blob em pixels (BlobTrack: piso 6).</summary>
    public int MinArea { get; set; } = 6;
    /// <summary>Área máxima como fração do quadro (BlobTrack: 0.72).</summary>
    public float MaxAreaRatio { get; set; } = 0.72f;
    /// <summary>Distância máxima de associação de ID (espaço normalizado).</summary>
    public float MaxAssocDist { get; set; } = 0.15f;

    /// <summary>Frame corrente — reutilizado a cada Update.</summary>
    public BlobFrame Frame { get; }

    public BlobTrackerCore(int width = 80, int height = 60)
    {
        _w = Math.Max(8, width);
        _h = Math.Max(8, height);
        _count = _w * _h;
        _bg = new float[_count];
        _mask = new byte[_count];
        _queue = new int[_count];
        _labels = new int[_count];
        _prevBlobs = new BlobInfo[MaxBlobs];
        _prevUsed = new bool[MaxBlobs];
        Frame = new BlobFrame();
    }

    /// <summary>
    /// Processa um frame grey (_w*_h bytes, luma 0..255) e preenche
    /// <see cref="Frame"/>. No primeiro frame só aprende o fundo.
    /// </summary>
    public BlobFrame Update(byte[] grey)
    {
        var f = Frame;
        f.BlobCount = 0;
        f.ChangedPixels = 0;
        f.DiffSum = 0;
        f.CentroidX = 0.5f;
        f.CentroidY = 0.5f;
        f.UpperLeftSum = 0;
        f.UpperRightSum = 0;

        if (grey.Length < _count) return f;

        if (!_bgPrimed)
        {
            for (int i = 0; i < _count; i++) _bg[i] = grey[i];
            _bgPrimed = true;
            Array.Clear(_labels, 0, _labels.Length);
            return f;
        }

        int thr = Math.Clamp(Threshold, 1, 255);
        float learn = Math.Clamp(LearnRate, 0f, 1f);
        float drift = Math.Clamp(DriftRate, 0f, 1f);
        float changedDrift = Math.Clamp(ChangedDriftRate, 0f, 1f);
        int midY = _h / 2;
        int midX = _w / 2;
        long sumD = 0, wsumX = 0, wsumY = 0;
        int changed = 0;

        for (int y = 0; y < _h; y++)
        {
            int row = y * _w;
            bool top = y < midY;
            for (int x = 0; x < _w; x++)
            {
                int i = row + x;
                int g = grey[i];
                float bg = _bg[i];
                int df = g - (int)bg;
                if (df < 0) df = -df;
                if (df > thr)
                {
                    _mask[i] = 1;
                    _labels[i] = -2;
                    sumD += df;
                    wsumX += (long)df * x;
                    wsumY += (long)df * y;
                    changed++;
                    if (top)
                    {
                        if (x < midX) f.UpperLeftSum += df; else f.UpperRightSum += df;
                    }
                    // mudou: fundo NÃO aprende (senão o sujeito vira cenário);
                    // só uma deriva mínima evita dif crônico em cenas dinâmicas
                    _bg[i] = bg + (g - bg) * changedDrift;
                }
                else
                {
                    _mask[i] = 0;
                    _labels[i] = -1;
                    _bg[i] = bg + (g - bg) * (learn + drift);
                }
            }
        }

        f.DiffSum = sumD;
        f.ChangedPixels = changed;
        if (sumD > 0)
        {
            f.CentroidX = Math.Clamp((float)wsumX / (float)sumD / _w, 0f, 1f);
            f.CentroidY = Math.Clamp((float)wsumY / (float)sumD / _h, 0f, 1f);
        }

        // Componentes conexos (BFS 4-vizinhança) sobre a máscara
        int blobCount = 0;
        int maxArea = Math.Max(MinArea, (int)(_count * Math.Clamp(MaxAreaRatio, 0.05f, 0.95f)));
        for (int start = 0; start < _count && blobCount < MaxBlobs; start++)
        {
            if (_labels[start] != -2) continue;

            int head = 0, tail = 0;
            _queue[tail++] = start;
            _labels[start] = -3;
            long area = 0, energy = 0, cx = 0, cy = 0;
            while (head < tail)
            {
                int p = _queue[head++];
                int px = p % _w, py = p / _w;
                int d = grey[p] - (int)_bg[p];
                if (d < 0) d = -d;
                area++;
                energy += d;
                cx += px;
                cy += py;
                if (px > 0 && _labels[p - 1] == -2) { _labels[p - 1] = -3; _queue[tail++] = p - 1; }
                if (px < _w - 1 && _labels[p + 1] == -2) { _labels[p + 1] = -3; _queue[tail++] = p + 1; }
                if (py > 0 && _labels[p - _w] == -2) { _labels[p - _w] = -3; _queue[tail++] = p - _w; }
                if (py < _h - 1 && _labels[p + _w] == -2) { _labels[p + _w] = -3; _queue[tail++] = p + _w; }
            }

            if (area < MinArea || area > maxArea) continue;

            f.Blobs[blobCount++] = new BlobInfo
            {
                X = (float)cx / area / _w,
                Y = (float)cy / area / _h,
                Area = area,
                Energy = energy
            };
        }

        // Ordena por energia desc (top blobs) — insertion sort, n<=16
        for (int i = 1; i < blobCount; i++)
        {
            var key = f.Blobs[i];
            int j = i - 1;
            while (j >= 0 && f.Blobs[j].Energy < key.Energy) { f.Blobs[j + 1] = f.Blobs[j]; j--; }
            f.Blobs[j + 1] = key;
        }

        AssignIds(f, blobCount);
        f.BlobCount = blobCount;
        return f;
    }

    /// <summary>Associação gulosa de IDs: cada blob atual herda o Id do blob
    /// anterior mais próximo dentro de <see cref="MaxAssocDist"/>; sem match
    /// ganha Id novo. Um blob anterior só pode ser "reivindicado" uma vez.</summary>
    private void AssignIds(BlobFrame f, int blobCount)
    {
        Array.Clear(_prevUsed, 0, _prevUsed.Length);
        for (int i = 0; i < blobCount; i++)
        {
            var b = f.Blobs[i];
            float bestD = MaxAssocDist;
            int bestIdx = -1;
            for (int p = 0; p < _prevCount; p++)
            {
                if (_prevUsed[p]) continue;
                var pb = _prevBlobs[p];
                float dx = b.X - pb.X, dy = b.Y - pb.Y;
                float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                if (dist < bestD) { bestD = dist; bestIdx = p; }
            }
            if (bestIdx >= 0)
            {
                b.Id = _prevBlobs[bestIdx].Id;
                _prevUsed[bestIdx] = true;
            }
            else
            {
                b.Id = _nextId++;
                if (_nextId > 1_000_000) _nextId = 1;
            }
            f.Blobs[i] = b;
        }

        Array.Clear(_prevBlobs, 0, _prevBlobs.Length);
        Array.Copy(f.Blobs, _prevBlobs, blobCount);
        _prevCount = blobCount;
    }

    /// <summary>Reaprende o fundo do zero (ex.: troca de câmera/cena).</summary>
    public void Reset()
    {
        _bgPrimed = false;
        _prevCount = 0;
        Array.Clear(_labels, 0, _labels.Length);
        Array.Clear(_prevBlobs, 0, _prevBlobs.Length);
    }
}
