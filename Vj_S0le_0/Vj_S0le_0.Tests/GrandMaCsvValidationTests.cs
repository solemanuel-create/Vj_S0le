using System;
using System.Collections.Generic;
using System.IO;
using Xunit;
using Vj_S0le_0.Lighting;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Validacao rigorosa do parser CSV do grandMA (pendencia #15): cada linha
/// invalida e' rejeitada com numero e motivo, sem fallback silencioso, e o
/// controller repassa o diagnostico para a janela de iluminacao.
/// </summary>
public class GrandMaCsvValidationTests
{
    private const string Header = GrandMaInterop.Header;

    private static GrandMaCsvParseResult Parse(string text) => GrandMaInterop.ParseFixtureCsvWithReport(text);

    [Fact]
    public void ValidHeaderCsv_ImportsAllRows_NoDiagnostics()
    {
        var csv = Header + "\n" +
                  "1,\"Par LED 1\",Generic RGB,1,1,7\n" +
                  "2,\"Par LED 2\",Generic RGB,4,506,7\n"; // endChannel = 512

        var r = Parse(csv);

        Assert.Null(r.FileError);
        Assert.Empty(r.RejectedRows);
        Assert.False(r.HasErrors);
        Assert.Equal(2, r.DataRowCount);
        Assert.Equal(2, r.Fixtures.Count);
        Assert.Equal(0, r.Fixtures[0].Universe);
        Assert.Equal(1, r.Fixtures[0].StartChannel);
        Assert.Equal(7, r.Fixtures[0].Channels);
        Assert.Equal(3, r.Fixtures[1].Universe);
        Assert.Equal(506, r.Fixtures[1].StartChannel);
    }

    [Fact]
    public void HeaderlessValidRows_ImportInFixedOrder()
    {
        var csv = "1,Par LED 1,Generic RGB,1,17,7\n2,Par LED 2,Generic RGB,2,33,7\n";

        var r = Parse(csv);

        Assert.Empty(r.RejectedRows);
        Assert.Equal(2, r.Fixtures.Count);
        Assert.Equal(0, r.Fixtures[0].Universe); // universo 1 -> base 0
        Assert.Equal(17, r.Fixtures[0].StartChannel);
        Assert.Equal("Par LED 2", r.Fixtures[1].Name);
    }

    [Fact]
    public void HeaderWithBom_AndAccentedPortugueseHeader_IsMapped()
    {
        var csv = "\uFEFFFixture ID,Nome,Tipo,Universo,Endereço,Canais\n1,Par,A,2,10,3\n";

        var r = Parse(csv);

        Assert.Null(r.FileError);
        Assert.Single(r.Fixtures);
        Assert.Equal(1, r.Fixtures[0].Universe); // universo 2 -> base 0 = 1
        Assert.Equal(10, r.Fixtures[0].StartChannel);
    }

    [Theory]
    [InlineData("1,Par,RGB,0,1,3", "universo invalido")]
    [InlineData("1,Par,RGB,-2,1,3", "universo invalido")]
    [InlineData("1,Par,RGB,5,1,3", "universo invalido")]
    [InlineData("1,Par,RGB,abc,1,3", "universo invalido")]
    [InlineData("1,Par,RGB,,1,3", "universo invalido")]
    public void InvalidUniverse_RejectsRow_WithReason(string row, string expectedReason)
    {
        var r = Parse(Header + "\n" + row + "\n");

        Assert.Empty(r.Fixtures);
        var err = Assert.Single(r.RejectedRows);
        Assert.Equal(2, err.Line);
        Assert.Contains(expectedReason, err.Reason);
        Assert.Equal(row, err.Raw);
    }

    [Theory]
    [InlineData("1,Par,RGB,1,0,3", "endereco invalido")]
    [InlineData("1,Par,RGB,1,-1,3", "endereco invalido")]
    [InlineData("1,Par,RGB,1,513,3", "endereco invalido")]
    [InlineData("1,Par,RGB,1,abc,3", "endereco invalido")]
    [InlineData("1,Par,RGB,1,,3", "endereco invalido")]
    public void InvalidAddress_RejectsRow_WithReason(string row, string expectedReason)
    {
        var r = Parse(Header + "\n" + row + "\n");

        Assert.Empty(r.Fixtures);
        var err = Assert.Single(r.RejectedRows);
        Assert.Contains(expectedReason, err.Reason);
    }

    [Fact]
    public void FootprintCrossingUniverseEnd_IsRejected()
    {
        var r = Parse(Header + "\n1,Par,RGB,1,510,7\n");

        Assert.Empty(r.Fixtures);
        var err = Assert.Single(r.RejectedRows);
        Assert.Contains("footprint", err.Reason);
        Assert.Contains("ultrapassa 512", err.Reason);
    }

    [Theory]
    [InlineData("1,Par,RGB,1,1,0")]
    [InlineData("1,Par,RGB,1,1,-3")]
    [InlineData("1,Par,RGB,1,1,65")]
    [InlineData("1,Par,RGB,1,1,abc")]
    [InlineData("1,Par,RGB,1,1,")]
    public void InvalidChannels_RejectsRow_WithReason(string row)
    {
        var r = Parse(Header + "\n" + row + "\n");

        Assert.Empty(r.Fixtures);
        var err = Assert.Single(r.RejectedRows);
        Assert.Contains("canais invalidos", err.Reason);
    }

    [Fact]
    public void TooFewColumns_IsRejected()
    {
        var r = Parse("1,Par\n");

        Assert.Empty(r.Fixtures);
        var err = Assert.Single(r.RejectedRows);
        Assert.Contains("colunas insuficientes", err.Reason);
        Assert.Contains("esperado 6", err.Reason);
    }

    [Fact]
    public void UnbalancedQuotes_IsRejected()
    {
        var r = Parse(Header + "\n1,\"Par LED sem fechar,Generic RGB,1,20,3\n");

        Assert.Empty(r.Fixtures);
        var err = Assert.Single(r.RejectedRows);
        Assert.Equal(2, err.Line);
        Assert.Contains("aspas nao fechadas", err.Reason);
    }

    [Fact]
    public void QuotedNameWithComma_IsAccepted()
    {
        var r = Parse(Header + "\n1,\"Par, LED 1\",Generic RGB,1,20,3\n");

        Assert.Empty(r.RejectedRows);
        Assert.Single(r.Fixtures);
        Assert.Equal("Par, LED 1", r.Fixtures[0].Name);
    }

    [Fact]
    public void OverlappingDmxAddresses_RejectOnlyConflictingRow()
    {
        var csv = Header + "\n" +
                  "1,Par 1,RGB,1,1,7\n" +
                  "2,Par 2,RGB,1,8,7\n" +   // encostado (8 = 1+7) e' valido
                  "3,Par 3,RGB,1,5,3\n" +   // sobrepoe 5..7 da linha 2
                  "4,Par 4,RGB,2,1,3\n";    // outro universo nao conflita

        var r = Parse(csv);

        Assert.Equal(3, r.Fixtures.Count);
        var err = Assert.Single(r.RejectedRows);
        Assert.Equal(4, err.Line);
        Assert.Contains("conflito de DMX", err.Reason);
        Assert.Contains("linha 2", err.Reason);
    }

    [Fact]
    public void StructuralHeaderErrors_RejectWholeFile()
    {
        var noChannels = Parse("Fixture ID,Fixture Name,Fixture Type,DMX Universe,DMX Address\n1,Par,RGB,1,10\n");
        Assert.Empty(noChannels.Fixtures);
        Assert.Empty(noChannels.RejectedRows);
        Assert.Contains("canais", noChannels.FileError);

        var noAddress = Parse("Fixture ID,Name,DMX Universe,DMX Channels\n1,Par,1,3\n");
        Assert.Empty(noAddress.Fixtures);
        Assert.Empty(noAddress.RejectedRows);
        Assert.Contains("endereco", noAddress.FileError);

        Assert.Contains("aspas nao fechadas", Parse("\"Fixture ID,Name,DMX Universe,DMX Address,DMX Channels\n").FileError);
    }

    [Fact]
    public void EmptyOrHeaderOnlyInput_ReturnsEmptyWithoutErrors()
    {
        foreach (var text in new[] { null, "", "   \n\n", Header + "\n", Header })
        {
            var r = Parse(text!);
            Assert.Null(r.FileError);
            Assert.Empty(r.Fixtures);
            Assert.Empty(r.RejectedRows);
            Assert.False(r.HasErrors);
        }
    }

    [Fact]
    public void LineNumbers_AreOneBasedIncludingBlankLinesAndHeader()
    {
        var csv = Header + "\n" +   // linha 1
                  "\n" +            // linha 2 (vazia)
                  "1,Par 1,RGB,1,1,7\n" +   // linha 3 valida
                  "\n" +            // linha 4 (vazia)
                  "2,Par 2,RGB,9,1,7\n";    // linha 5 invalida

        var r = Parse(csv);

        Assert.Single(r.Fixtures);
        var err = Assert.Single(r.RejectedRows);
        Assert.Equal(5, err.Line);
        Assert.Equal(2, r.DataRowCount);
    }

    [Fact]
    public void ExportRoundTrip_ThroughStrictParse_NoRejections()
    {
        var fixtures = new List<LightingFixture>
        {
            new() { Name = "Par, \"especial\" 1", Mode = "RGB7", Channels = 7, Universe = 2, StartChannel = 100 },
            new() { Name = "Par 2", Mode = "RGB", Channels = 3, Universe = 3, StartChannel = 510 },
        };
        var csv = GrandMaInterop.BuildFixtureCsv(fixtures);

        var r = Parse(csv);

        Assert.Null(r.FileError);
        Assert.Empty(r.RejectedRows);
        Assert.Equal(2, r.Fixtures.Count);
        Assert.Equal("Par, \"especial\" 1", r.Fixtures[0].Name);
        Assert.Equal(2, r.Fixtures[0].Universe);
        Assert.Equal(100, r.Fixtures[0].StartChannel);
        Assert.Equal(3, r.Fixtures[1].Universe);
        Assert.Equal(510, r.Fixtures[1].StartChannel);
    }

    [Fact]
    public void LegacyParseFixtureCsv_ReturnsOnlyValidRows()
    {
        var csv = Header + "\n1,Par 1,RGB,1,1,7\n2,Par 2,RGB,x,1,7\n";

        var list = GrandMaInterop.ParseFixtureCsv(csv);

        Assert.Single(list);
        Assert.Equal("Par 1", list[0].Name);
    }

    // ---------- LightingInteropController ----------

    private static (LightingSettings Settings, int Dirty, string Message, int Count) ImportText(string text)
    {
        var dir = Path.Combine(Path.GetTempPath(), "vjtest", "csvval_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var file = Path.Combine(dir, "fx.csv");
            File.WriteAllText(file, text);
            var settings = new LightingSettings();
            var dirty = 0;
            var c = new LightingInteropController(() => settings, () => dirty++);
            var msg = c.ImportMaCsv(file, out var count);
            return (settings, dirty, msg, count);
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    [Fact]
    public void Controller_MixedRows_ImportsValidAndReportsInvalidWithLine()
    {
        var text = Header + "\n1,Par 1,RGB,1,1,7\n2,Par 2,RGB,5,1,7\n";

        var (settings, dirty, msg, count) = ImportText(text);

        Assert.Equal(1, count);
        Assert.Equal(1, dirty);
        Assert.Single(settings.Fixtures);
        Assert.Contains("1 aparelho(s) importados", msg);
        Assert.Contains("ATENCAO: 1 linha(s) invalida(s) ignorada(s)", msg);
        Assert.Contains("linha 3: universo invalido", msg);
    }

    [Fact]
    public void Controller_AllRowsInvalid_ImportsNothingAndReportsReasons()
    {
        var text = Header + "\n1,Par 1,RGB,0,1,7\n";

        var (settings, dirty, msg, count) = ImportText(text);

        Assert.Equal(0, count);
        Assert.Equal(0, dirty);
        Assert.Empty(settings.Fixtures);
        Assert.StartsWith("Nenhum aparelho importado: 1 linha(s) invalida(s).", msg);
        Assert.Contains("linha 2: universo invalido", msg);
    }

    [Fact]
    public void Controller_StructuralFileError_ReturnsRejectedMessage()
    {
        var (settings, dirty, msg, count) = ImportText("Fixture ID,Name,DMX Universe,DMX Channels\n1,Par,1,3\n");

        Assert.Equal(0, count);
        Assert.Equal(0, dirty);
        Assert.Empty(settings.Fixtures);
        Assert.StartsWith("CSV rejeitado:", msg);
        Assert.Contains("endereco", msg);
    }

    [Fact]
    public void Controller_LongRejectionList_IsSummarized()
    {
        var rows = "";
        for (var i = 0; i < 5; i++) rows += $"1,Par {i},RGB,bad,1,7\n";

        var (_, _, msg, count) = ImportText(Header + "\n" + rows);

        Assert.Equal(0, count);
        Assert.Contains("5 linha(s) invalida(s)", msg);
        Assert.Contains("(+2)", msg); // 3 detalhadas + 2 omitidas
    }

    [Fact]
    public void Controller_EmptyCsv_KeepsLegacyMessage()
    {
        var (_, dirty, msg, count) = ImportText(Header + "\n");

        Assert.Equal(0, count);
        Assert.Equal(0, dirty);
        Assert.Equal("Nenhum aparelho encontrado no CSV.", msg);
    }
}
