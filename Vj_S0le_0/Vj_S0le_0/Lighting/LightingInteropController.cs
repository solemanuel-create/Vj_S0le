using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Lighting;

/// <summary>
/// Controlador de interop da janela de iluminacao (QLC+ .qxf/.qxw e grandMA
/// CSV). Concentra leitura/escrita de arquivo, parse, validacao e mutacao do
/// catalogo fora do code-behind; a janela so abre o dialogo e exibe a
/// mensagem devolvida. Erros viram mensagem (nunca excecao para a UI).
/// </summary>
public sealed class LightingInteropController
{
    private readonly Func<LightingSettings> _settings;
    private readonly Action _markDirty;

    public LightingInteropController(Func<LightingSettings> settings, Action markDirty)
    {
        _settings = settings;
        _markDirty = markDirty;
    }

    public List<LightingFixture> CatalogFixtures()
        => (_settings().Fixtures ?? new List<LightingFixture>()).Where(f => f != null).ToList();

    public string ExportQxf(LightingFixture fx, string fileName)
    {
        try
        {
            File.WriteAllText(fileName, QlcInterop.BuildFixtureDefinition(fx), new UTF8Encoding(false));
            return $".qxf gravado: {Path.GetFileName(fileName)} ({fx.Name}, {fx.Channels}ch, modo {fx.Mode}). Importe no QLC+ (Fixture Definition Editor) antes de usar o .qxw.";
        }
        catch (Exception ex) { return $"Falha ao gravar .qxf: {ex.Message}"; }
    }

    public string ExportQxw(string fileName)
    {
        try
        {
            var s = _settings();
            var fixtures = CatalogFixtures();
            var outputs = (s.Outputs ?? new List<LightingOutput>())
                .Where(o => o != null && o.Enabled && (o.Protocol == "artnet" || o.Protocol == "sacn"))
                .ToList();
            var xml = QlcInterop.BuildWorkspace(fixtures, s.Outputs ?? new List<LightingOutput>());
            File.WriteAllText(fileName, xml, new UTF8Encoding(false));
            var mapped = outputs.Count == 0
                ? "Nenhuma saida Art-Net/sACN ativa foi mapeada."
                : $"{outputs.Count} saida(s) de rede mapeada(s).";
            return $".qxw gravado com {fixtures.Count} aparelho(s). {mapped} Se o aparelho nao existir no catalogo, importe o .qxf primeiro.";
        }
        catch (Exception ex) { return $"Falha ao gravar .qxw: {ex.Message}"; }
    }

    public string ImportQxw(string fileName, out int importedCount)
    {
        importedCount = 0;
        try
        {
            var parsed = QlcInterop.ParseWorkspace(File.ReadAllText(fileName));
            if (parsed.Count == 0) return "Nenhum aparelho encontrado no .qxw.";
            var list = QlcInterop.ToLightingFixtures(parsed);
            if (list.Count == 0) return "Nenhum aparelho encontrado no .qxw.";
            var s = _settings();
            s.Fixtures ??= new List<LightingFixture>();
            s.Fixtures.AddRange(list);
            _markDirty();
            importedCount = list.Count;
            return $"{list.Count} aparelho(s) importados do QLC+ (nome, universo, endereco, canais). Confira o footprint: o QLC+ manda o do Mode escolhido.";
        }
        catch (Exception ex) { return $"Falha ao ler .qxw: {ex.Message}"; }
    }

    public string ExportMaCsv(string fileName)
    {
        try
        {
            var fixtures = CatalogFixtures();
            File.WriteAllText(fileName, GrandMaInterop.BuildFixtureCsv(fixtures), new UTF8Encoding(false));
            return $"CSV gravado: {Path.GetFileName(fileName)} ({fixtures.Count} aparelho(s), universo/endereco base 1). Importe no grandMA pelo mapeamento de colunas.";
        }
        catch (Exception ex) { return $"Falha ao gravar CSV: {ex.Message}"; }
    }

    public string ImportMaCsv(string fileName, out int importedCount)
    {
        importedCount = 0;
        try
        {
            var parsed = GrandMaInterop.ParseFixtureCsvWithReport(File.ReadAllText(fileName));
            if (parsed.FileError != null) return $"CSV rejeitado: {parsed.FileError}";
            var list = parsed.Fixtures;
            if (list.Count == 0)
            {
                if (parsed.RejectedRows.Count > 0)
                    return $"Nenhum aparelho importado: {parsed.RejectedRows.Count} linha(s) invalida(s). {DescribeRejected(parsed.RejectedRows)}";
                return "Nenhum aparelho encontrado no CSV.";
            }
            var s = _settings();
            s.Fixtures ??= new List<LightingFixture>();
            s.Fixtures.AddRange(list);
            _markDirty();
            importedCount = list.Count;
            var msg = $"{list.Count} aparelho(s) importados do CSV do grandMA. Confira o endereco com a sonda ('Testar endereco').";
            if (parsed.RejectedRows.Count > 0)
                msg += $" ATENCAO: {parsed.RejectedRows.Count} linha(s) invalida(s) ignorada(s): {DescribeRejected(parsed.RejectedRows)}";
            return msg;
        }
        catch (Exception ex) { return $"Falha ao ler CSV: {ex.Message}"; }
    }

    private static string DescribeRejected(List<GrandMaCsvRowError> rows)
    {
        const int max = 3;
        var shown = rows.Take(max).Select(r => $"linha {r.Line}: {r.Reason}");
        var text = string.Join("; ", shown);
        return rows.Count > max ? $"{text} (+{rows.Count - max})" : text;
    }
}
