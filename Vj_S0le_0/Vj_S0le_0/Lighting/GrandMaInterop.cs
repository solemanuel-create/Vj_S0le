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
/// Validacao estrita por linha (relatorio de linhas rejeitadas com numero
/// e motivo) segue o padrao de importacoes de patch DMX (MADRIX reporta
/// "Invalid Line Count (Skipped)"; CsvHelper valida celula a celula e
/// reporta a linha).
/// </summary>
public static class GrandMaInterop
{
    /// <summary>Cabecalho gerado (compativel com o mapeamento manual do grandMA).</summary>
    public const string Header =
        "Fixture ID,Fixture Name,Fixture Type,DMX Universe,DMX Address,DMX Channels";

    /// <summary>Limite de canais por aparelho no catalogo (footprint).</summary>
    public const int MaxChannels = 64;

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
              .Append(Math.Clamp(fx.Channels, 1, MaxChannels))
              .AppendLine();
            id++;
        }
        return sb.ToString();
    }

    /// <summary>
    /// Le a planilha do grandMA de volta, devolvendo apenas as linhas validas.
    /// Para diagnostico linha a linha use <see cref="ParseFixtureCsvWithReport"/>.
    /// </summary>
    public static List<LightingFixture> ParseFixtureCsv(string text)
        => ParseFixtureCsvWithReport(text).Fixtures;

    /// <summary>
    /// Le a planilha do grandMA com validacao rigorosa por linha. Aceita
    /// cabecalho (mapeado por nome, tolerando ingles/portugues) ou a ordem
    /// fixa ID, Nome, Tipo, Universo, Endereco, Canais.
    ///
    /// Regras: universo base 1 em 1..MaxAppUniverses; endereco base 1 em
    /// 1..UniverseSize; canais inteiros em 1..MaxChannels; footprint
    /// (endereco + canais - 1) <= UniverseSize; sem sobreposicao de canais
    /// DMX dentro do arquivo; celulas numericas obrigatorias (nada de
    /// fallback silencioso); aspas balanceadas. Linhas invalidas sao
    /// rejeitadas com numero da linha e motivo em
    /// <see cref="GrandMaCsvParseResult.RejectedRows"/>; erro estrutural do
    /// arquivo (cabecalho sem coluna obrigatoria) em FileError.
    /// </summary>
    public static GrandMaCsvParseResult ParseFixtureCsvWithReport(string text)
    {
        var result = new GrandMaCsvParseResult();
        if (string.IsNullOrWhiteSpace(text)) return result;

        var lines = new List<(int Line, string Text)>();
        var rawLines = text.Split('\n');
        for (var i = 0; i < rawLines.Length; i++)
        {
            var line = rawLines[i].TrimEnd('\r');
            if (line.Trim().Length == 0) continue;
            lines.Add((i + 1, line));
        }
        if (lines.Count == 0) return result;

        var header = SplitCsv(lines[0].Text, out var headerBalanced);
        if (!headerBalanced)
        {
            result.FileError = $"Cabecalho com aspas nao fechadas (linha {lines[0].Line}).";
            return result;
        }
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
            if (idxUniverse < 0)
            {
                result.FileError = "Cabecalho sem coluna de universo (DMX Universe).";
                return result;
            }
            if (idxAddress < 0)
            {
                result.FileError = "Cabecalho sem coluna de endereco (DMX Address).";
                return result;
            }
            if (idxChannels < 0)
            {
                result.FileError = "Cabecalho sem coluna de canais (DMX Channels).";
                return result;
            }
        }

        var requiredColumns = Math.Max(idxUniverse, Math.Max(idxAddress, idxChannels)) + 1;
        var occupied = new int[DmxProtocol.MaxAppUniverses * DmxProtocol.UniverseSize];
        Array.Fill(occupied, -1); // -1 = livre; senao guarda a linha dona do canal

        for (var li = hasHeader ? 1 : 0; li < lines.Count; li++)
        {
            var (lineNo, lineText) = lines[li];
            result.DataRowCount++;
            var cols = SplitCsv(lineText, out var balanced);
            if (!balanced)
            {
                Reject(result, lineNo, lineText, "aspas nao fechadas");
                continue;
            }
            if (cols.Count < requiredColumns)
            {
                Reject(result, lineNo, lineText,
                    $"colunas insuficientes (esperado {requiredColumns}, encontrado {cols.Count})");
                continue;
            }

            if (!TryParseCellInt(cols, idxUniverse, out var universe) ||
                universe < 1 || universe > DmxProtocol.MaxAppUniverses)
            {
                Reject(result, lineNo, lineText,
                    $"universo invalido '{CellText(cols, idxUniverse)}' (esperado inteiro 1..{DmxProtocol.MaxAppUniverses})");
                continue;
            }

            if (!TryParseCellInt(cols, idxAddress, out var address) ||
                address < 1 || address > DmxProtocol.UniverseSize)
            {
                Reject(result, lineNo, lineText,
                    $"endereco invalido '{CellText(cols, idxAddress)}' (esperado inteiro 1..{DmxProtocol.UniverseSize})");
                continue;
            }

            if (!TryParseCellInt(cols, idxChannels, out var channels) ||
                channels < 1 || channels > MaxChannels)
            {
                Reject(result, lineNo, lineText,
                    $"canais invalidos '{CellText(cols, idxChannels)}' (esperado inteiro 1..{MaxChannels})");
                continue;
            }

            var endChannel = address + channels - 1;
            if (endChannel > DmxProtocol.UniverseSize)
            {
                Reject(result, lineNo, lineText,
                    $"footprint de {channels} canal(is) a partir do endereco {address} ultrapassa {DmxProtocol.UniverseSize}");
                continue;
            }

            var baseSlot = (universe - 1) * DmxProtocol.UniverseSize + (address - 1);
            var conflictLine = -1;
            for (var ch = 0; ch < channels; ch++)
            {
                if (occupied[baseSlot + ch] >= 0) { conflictLine = occupied[baseSlot + ch]; break; }
            }
            if (conflictLine >= 0)
            {
                Reject(result, lineNo, lineText,
                    $"conflito de DMX: universo {universe} endereco {address} ({channels}ch) sobrepoe a linha {conflictLine}");
                continue;
            }
            for (var ch = 0; ch < channels; ch++) occupied[baseSlot + ch] = lineNo;

            var name = GetString(cols, idxName, $"Fixture {result.Fixtures.Count + 1}");
            var type = GetString(cols, idxType, "Generic");

            result.Fixtures.Add(new LightingFixture
            {
                Name = name,
                Type = "par_rgb",
                Universe = universe - 1,                 // base 1 -> base 0
                StartChannel = address,
                Channels = channels,
                Mode = QlcInterop.ModeFor("RGB", channels),
                Enabled = true,
                Note = $"importado do grandMA ({type})"
            });
        }
        return result;
    }

    private static void Reject(GrandMaCsvParseResult result, int line, string raw, string reason)
        => result.RejectedRows.Add(new GrandMaCsvRowError { Line = line, Raw = raw, Reason = reason });

    private static string CellText(List<string> cols, int index)
        => index >= 0 && index < cols.Count ? cols[index] : "";

    private static bool TryParseCellInt(List<string> cols, int index, out int value)
    {
        value = 0;
        if (index < 0 || index >= cols.Count) return false;
        return int.TryParse(cols[index], NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    // ---------- CSV ----------

    private static string Csv(string? value)
    {
        var v = value ?? "";
        if (v.Contains(',') || v.Contains('"') || v.Contains('\n') || v.Contains('\r'))
            return "\"" + v.Replace("\"", "\"\"") + "\"";
        return v;
    }

    private static List<string> SplitCsv(string line, out bool balanced)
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
        balanced = !inQuotes;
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

    private static string GetString(List<string> cols, int index, string fallback)
    {
        if (index < 0 || index >= cols.Count) return fallback;
        var v = cols[index].Trim();
        return string.IsNullOrEmpty(v) ? fallback : v;
    }
}

/// <summary>Resultado do parse estrito do CSV do grandMA.</summary>
public sealed class GrandMaCsvParseResult
{
    /// <summary>Aparelhos validos na ordem do arquivo.</summary>
    public List<LightingFixture> Fixtures { get; } = new();

    /// <summary>Linhas de dados rejeitadas (numero da linha, motivo, conteudo).</summary>
    public List<GrandMaCsvRowError> RejectedRows { get; } = new();

    /// <summary>Erro estrutural do arquivo que impede qualquer importacao.</summary>
    public string? FileError { get; internal set; }

    /// <summary>Total de linhas de dados examinadas (exclui cabecalho e linhas vazias).</summary>
    public int DataRowCount { get; internal set; }

    /// <summary>Indica se houve erro estrutural ou linha rejeitada.</summary>
    public bool HasErrors => FileError != null || RejectedRows.Count > 0;
}

/// <summary>Diagnostico de uma linha rejeitada do CSV do grandMA.</summary>
public sealed class GrandMaCsvRowError
{
    /// <summary>Numero da linha no arquivo original (base 1, contando cabecalho e vazias).</summary>
    public int Line { get; init; }

    /// <summary>Motivo da rejeicao, legivel para o operador.</summary>
    public string Reason { get; init; } = "";

    /// <summary>Conteudo original da linha.</summary>
    public string Raw { get; init; } = "";
}
