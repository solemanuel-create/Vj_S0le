using System;

namespace Vj_S0le_0.Lighting;

/// <summary>
/// Pixel mapping p/ ESP32/WLED (Fase 16): converte um frame BGRA
/// bottom-up do program-out em canais DMX no packing "Multi RGB" do
/// WLED — 3 canais/px (R,G,B), 170 px por universo (510ch, sobra 2).
/// Puro/testável: escreve direto nos buffers de universo do módulo.
/// </summary>
public static class PixelMapPacker
{
    public const int PixelsPerUniverse = 170; // WLED "Multi RGB": 170*3=510ch

    /// <summary>
    /// Escreve width*height pixels do frame BGRA (bottom-up) nos universos
    /// de destino a partir de `firstUniverse` (índice de app-universe,
    /// 0..MaxAppUniverses-1). Pixel (x,y) → universo firstUniverse + p/170,
    /// canal 1 + (p%170)*3 + componente. Retorna universos usados ou 0 se
    /// o mapa não couber.
    /// </summary>
    public static int Pack(byte[] bgra, int srcW, int srcH,
        int mapW, int mapH, bool flipV,
        byte[][] universes, int firstUniverse, int maxUniverses)
    {
        if (bgra == null || srcW <= 0 || srcH <= 0 || mapW <= 0 || mapH <= 0
            || universes == null || firstUniverse < 0)
            return 0;

        var needed = (mapW * mapH + PixelsPerUniverse - 1) / PixelsPerUniverse;
        if (firstUniverse + needed > maxUniverses || needed > maxUniverses) return 0;

        // Limpa só a faixa que o mapa ocupa (evita lixo de frame anterior).
        for (var u = 0; u < needed; u++)
            Array.Clear(universes[firstUniverse + u], 0, PixelsPerUniverse * 3);

        var rowBytes = srcW * 4;
        for (var y = 0; y < mapH; y++)
        {
            var sy = flipV ? srcH - 1 - (y * srcH / mapH) : y * srcH / mapH;
            var srcRow = sy * rowBytes;
            for (var x = 0; x < mapW; x++)
            {
                var sx = x * srcW / mapW;
                var i = srcRow + sx * 4;
                var p = y * mapW + x;
                var u = p / PixelsPerUniverse;
                var q = p % PixelsPerUniverse;
                var ch = q * 3;
                var buf = universes[firstUniverse + u];
                buf[ch] = bgra[i + 2];     // R (BGRA)
                buf[ch + 1] = bgra[i + 1]; // G
                buf[ch + 2] = bgra[i];     // B
            }
        }
        return needed;
    }
}
