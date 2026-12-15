using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Lighting;

/// <summary>
/// Interoperabilidade com o grandMA2/grandMA3 (dialogo por planilha de
/// fixtures).
///
/// O grandMA importa a "fixture sheet" em CSV/planilha, com colunas de
/// numero do aparelho, universo e endereco DMX. O Vj exporta essa
/// planilha a partir do catalogo de fixtures (1 universe/address base 1,
/// como a tela do grandMA mostra) e sabe ler de volta o que o operador
/// ajustou na mesa - tipicamente o endereco real de um ParLED que ainda
/// estava em brasa no papel.
///
/// Referencias: help.malighting.com (grandMA2 "Adding fixtures to the
/// show"), prepareV2 (colunas Fixture ID/Universe/Address/Model) e
/// paperwork.show (importacao de CSV com mapeamento de colunas).
/// </summary>
public static class GrandMaInterop
{
    /// <summary>Cabecalho gerado (compativel com o mapeamento manual do grandMA).</summary>
    public const string Header =
        "Fixture ID,Fixture Name,Fixture Type,DMX Universe,DMX Address,DMX Channels";

    /// <summary>Exporta a planilha de fixtures no formato grandMA (base 1).</summary>
    public static string BuildFixtureCsv(IReadOnlyList<LightingFixture> fixtures)
    {
        var sb = new StringBuilder();
        sb.AppendLine(Header);
        var id = 1;
        foreach (var fx in fixtures ?? Array.Empty<LightingFixture>())
        {
            if (fx is null || !fx.Enabled) continue;
            var universe = Math.Max(1, fx.Universe + 1);      // grandMA: base 1
            var address = Math.Max(1, fx.StartChannel);       // grandMA: base 1
            var type = $"{QlcInterop.Manufacturer} {QlcInterop.ModelFor(fx.Mode, fx.Channels)}";
            sb.Append(id).Append(',')
              .Append(Csv(fx.Name)).Append(',')
              .Append(Csv(type)).Append(',')
              .Append(universe).Append(',')
              .Append(address).Append(',')
              .Append(Math.Clamp(fx.Channels, 1, 64))
              .AppendLine();
            id++;
        }
        return sb.ToString();
    }

    /// <summary>
    /// Le a planilha do grandMA de volta. Aceita cabecalho (mapeado por
    /// nome, tolerando ingles/portugues) ou a ordem fixa
    /// ID, Nome, Tipo, Universo, Endereco, Canais.
    /// </summary>
    public static List<LightingFixture> ParseFixtureCsv(string text)
    {
        var list = new List<LightingFixture>();
        if (string.IsNullOrWhiteSpace(text)) return list;

        var lines = text.Split('\n')
            .Select(l => l.TrimEnd('\r'))
            .Where(l => l.Trim().Length > 0)
            .ToList();
        if (lines.Count == 0) return list;

        var header = SplitCsv(lines[0]);
        var hasHeader = header.Any(h =>
            h.IndexOf("universe", StringComparison.OrdinalIgnoreCase) >= 0 ||
            h.IndexOf("universo", StringComparison.OrdinalIgnoreCase) >= 0);
        int idxUniverse = 3, idxAddress = 4, idxName = 1, idxType = 2, idxChannels = 5;

        if (hasHeader)
        {
            idxUniverse = IndexOfAny(header, "universe", "universo");
            idxAddress = IndexOfAny(header, "address", "endereco", "endereço", "dmx address");
            idxName = IndexOfAny(header, "fixture name", "name", "nome");
            idxType = IndexOfAny(header, "fixture type", "type", "model", "modelo");
            idxChannels = IndexOfAny(header, "channels", "canais", "footprint");
            if (idxUniverse < 0) idxUniverse = 0;
            if (idxAddress < 0) idxAddress = 1;
        }

        for (var i = hasHeader ? 1 : 0; i < lines.Count; i++)
        {
            var cols = SplitCsv(lines[i]);
            if (cols.Count == 0) continue;
            var universe = GetInt(cols, idxUniverse, 1);
            var address = GetInt(cols, idxAddress, 1);
            if (universe <= 0 || address <= 0) continue;
            var channels = GetInt(cols, idxChannels, 0);
            if (channels <= 0) channels = 3;
            channels = Math.Clamp(channels, 1, 64);
            var name = GetString(cols, idxName, $"Fixture {list.Count + 1}");
            var type = GetString(cols, idxType, "Generic");

            list.Add(new LightingFixture
            {
                Name = name,
                Type = "par_rgb",
                Universe = universe - 1,                 // base 1 -> base 0
                StartChannel = Math.Clamp(address, 1, DmxProtocol.UniverseSize - channels + 1),
                Channels = channels,
                Mode = QlcInterop.ModeFor("RGB", channels),
                Enabled = true,
                Note = $"importado do grandMA ({type})"
            });
        }
        return list;
    }

    // ---------- CSV ----------

    private static string Csv(string? value)
    {
        var v = value ?? "";
        if (v.Contains(',') || v.Contains('"') || v.Contains('\n') || v.Contains('\r'))
            return "\"" + v.Replace("\"", "\"\"") + "\"";
        return v;
    }

    private static List<string> SplitCsv(string line)
    {
        var result = new List<string>();
        var sb = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                    else inQuotes = false;
                }
                else sb.Append(c);
            }
            else if (c == '"') inQuotes = true;
            else if (c == ',') { result.Add(sb.ToString().Trim()); sb.Clear(); }
            else sb.Append(c);
        }
        result.Add(sb.ToString().Trim());
        return result;
    }

    private static int IndexOfAny(List<string> header, params string[] keys)
    {
        for (var i = 0; i < header.Count; i++)
        {
            var h = header[i].Replace(" ", "").Replace("﻿", "").ToLowerInvariant();
            foreach (var k in keys)
                if (h.Contains(k.Replace(" ", ""), StringComparison.Ordinal))
                    return i;
        }
        return -1;
    }

    private static int GetInt(List<string> cols, int index, int fallback)
    {
        if (index < 0 || index >= cols.Count) return fallback;
        return int.TryParse(cols[index], NumberStyles.Integer, CultureInfo.InvariantCulture, out var v)
            ? v : fallback;
    }

    private static string GetString(List<string> cols, int index, string fallback)
    {
        if (index < 0 || index >= cols.Count) return fallback;
        var v = cols[index].Trim();
        return string.IsNullOrEmpty(v) ? fallback : v;
    }
}
