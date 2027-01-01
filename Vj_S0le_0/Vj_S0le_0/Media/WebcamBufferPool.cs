using System;

namespace Vj_S0le_0.Media;

/// <summary>
/// Pool rotativo de 4 buffers da captura de webcam: frames BGRA inteiros e
/// planos NV12 separados (Y + UV intercalado). Reutiliza memoria entre frames
/// (sem alloc no caminho quente) e realoca so quando a resolucao muda.
/// Nao e thread-safe por si: o chamador serializa BGRA com _frameGate; os
/// planos NV12 sao tocados apenas pela thread do MediaFrameReader.
/// </summary>
public sealed class WebcamBufferPool
{
    private const int FrameBufferCount = 4;
    private byte[][]? _framePool;
    private int _frameFillIdx = -1;
    private byte[][]? _nvYPlanes;
    private byte[][]? _nvUvPlanes;
    private int _nvFillIdx = -1;

    /// <summary>Slot BGRA no rotativo de 4; o frame publicado como latest
    /// so e reescrito depois de 4 publishes (o renderer ainda pode le-lo).</summary>
    public byte[] RentBgra(int w, int h)
    {
        var need = w * h * 4;
        if (_framePool == null || _framePool[0].Length != need)
        {
            _framePool = new byte[FrameBufferCount][];
            for (var i = 0; i < FrameBufferCount; i++) _framePool[i] = new byte[need];
            _frameFillIdx = -1;
        }
        _frameFillIdx = (_frameFillIdx + 1) % FrameBufferCount;
        return _framePool[_frameFillIdx];
    }

    /// <summary>Par Y/UV do rotativo NV12 (Y w*h, UV w*h/2 intercalado).</summary>
    public void RentNv12Planes(int w, int h, out byte[] y, out byte[] uv)
    {
        var yNeed = w * h;
        var uvNeed = yNeed / 2;
        if (_nvYPlanes == null || _nvUvPlanes == null
            || _nvYPlanes[0].Length != yNeed || _nvUvPlanes[0].Length != uvNeed)
        {
            _nvYPlanes = new byte[FrameBufferCount][];
            _nvUvPlanes = new byte[FrameBufferCount][];
            for (var i = 0; i < FrameBufferCount; i++)
            {
                _nvYPlanes[i] = new byte[yNeed];
                _nvUvPlanes[i] = new byte[uvNeed];
            }
            _nvFillIdx = -1;
        }
        _nvFillIdx = (_nvFillIdx + 1) % FrameBufferCount;
        y = _nvYPlanes[_nvFillIdx];
        uv = _nvUvPlanes[_nvFillIdx];
    }
}
