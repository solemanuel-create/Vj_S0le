using System;
using System.IO;
using System.Linq;
using System.Threading;
using Xunit;
using Vj_S0le_0.Core;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Robustez do ProjectStore: backups (criação/poda), recuperação de arquivo
/// corrompido, validação de schema e LoadOrCreate/VerifyRoundTrip.
/// </summary>
public class ProjectStoreRobustnessTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "vjtest", "projstore_" + Guid.NewGuid().ToString("N"));

    public ProjectStoreRobustnessTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private string ProjectPath(string name = "proj.vjs0le.json") => Path.Combine(_dir, name);
    private static ProjectDocument Doc(string name) => new() { Name = name };

    private sealed class ListLogger : ILogger
    {
        public readonly System.Collections.Generic.List<string> Lines = new();
        public void Info(string m) => Lines.Add("INFO " + m);
        public void Warn(string m) => Lines.Add("WARN " + m);
        public void Error(string m, Exception? ex = null) => Lines.Add("ERROR " + m);
        public void Debug(string m) => Lines.Add("DEBUG " + m);
    }

    [Fact]
    public void Save_OverExistingFile_CreatesBackupWithPreviousContent()
    {
        var store = new ProjectStore(new NullLogger());
        var path = ProjectPath();
        store.Save(Doc("first"), path);
        Thread.Sleep(20);
        store.Save(Doc("second"), path);

        var backupDir = Path.Combine(_dir, "backups");
        var backups = Directory.GetFiles(backupDir, "proj.vjs0le.*.json.bak");
        Assert.Single(backups);
        Assert.Contains("first", File.ReadAllText(backups[0]));
        Assert.Contains("second", File.ReadAllText(path));
    }

    [Fact]
    public void Save_PrunesOldBackupsToConfiguredMaximum()
    {
        var store = new ProjectStore(new NullLogger(), maxBackups: 2);
        var path = ProjectPath("prune.vjs0le.json");
        for (var i = 0; i < 5; i++)
        {
            store.Save(Doc("v" + i), path);
            Thread.Sleep(20); // timestamps distintos para a ordenacao/poda
        }
        var backups = Directory.GetFiles(Path.Combine(_dir, "backups"), "prune.vjs0le.*.json.bak");
        Assert.Equal(2, backups.Length);
        // Backups guardam a versao anterior de cada save: v0..v3 foram gerados
        // e os dois mais recentes (v2, v3) sobrevivem a poda.
        var names = backups.Select(File.ReadAllText).ToList();
        Assert.Contains(names, t => t.Contains("\"name\": \"v2\""));
        Assert.Contains(names, t => t.Contains("\"name\": \"v3\""));
        Assert.DoesNotContain(names, t => t.Contains("\"name\": \"v0\""));
    }

    [Fact]
    public void Save_PrunesBackupsWhenOnlyOneExists_KeepsIt()
    {
        var store = new ProjectStore(new NullLogger(), maxBackups: 1);
        var path = ProjectPath("one.vjs0le.json");
        store.Save(Doc("a"), path);
        Thread.Sleep(20);
        store.Save(Doc("b"), path);
        var backups = Directory.GetFiles(Path.Combine(_dir, "backups"), "one.vjs0le.*.json.bak");
        Assert.Single(backups);
        Assert.Contains("a", File.ReadAllText(backups[0]));
    }

    [Fact]
    public void Load_CorruptMainFile_RecoversBackupAndRestoresMain()
    {
        var log = new ListLogger();
        var store = new ProjectStore(log);
        var path = ProjectPath();
        store.Save(Doc("good-backup"), path);
        Thread.Sleep(20);
        store.Save(Doc("newer"), path); // cria backup com "good-backup"
        File.WriteAllText(path, "{ isso nao e json valido");

        var loaded = store.Load(path);

        Assert.Equal("good-backup", loaded.Name);
        Assert.Contains("good-backup", File.ReadAllText(path)); // main restaurado
        Assert.Contains(log.Lines, l => l.StartsWith("WARN ") && l.Contains("Recovered project from backup"));
        Assert.Contains(log.Lines, l => l.StartsWith("ERROR ") && l.Contains("Load failed"));
    }

    [Fact]
    public void Load_SkipsInvalidNewestBackup_AndRecoversOlderValid()
    {
        var store = new ProjectStore(new NullLogger());
        var path = ProjectPath();
        store.Save(Doc("old-valid"), path);
        Thread.Sleep(20);
        store.Save(Doc("main"), path); // backup valido = old-valid
        // .bak invalido com nome/timestamp mais recente (ordem por LastWriteTimeUtc)
        Thread.Sleep(20);
        var badBak = Path.Combine(_dir, "backups", "proj.vjs0le.99999999-999999-999.json.bak");
        File.WriteAllText(badBak, "corrompido");
        File.SetLastWriteTimeUtc(badBak, DateTime.UtcNow.AddSeconds(5));
        File.WriteAllText(path, "lixo");

        var loaded = store.Load(path);

        Assert.Equal("old-valid", loaded.Name);
    }

    [Fact]
    public void Load_MissingFile_ThrowsFileNotFound()
    {
        var store = new ProjectStore(new NullLogger());
        Assert.Throws<FileNotFoundException>(() => store.Load(ProjectPath("nao-existe.vjs0le.json")));
    }

    [Fact]
    public void Load_InvalidJsonWithoutBackup_Rethrows()
    {
        var store = new ProjectStore(new NullLogger());
        var path = ProjectPath();
        File.WriteAllText(path, "isto nao e json");
        Assert.ThrowsAny<Exception>(() => store.Load(path));
    }

    [Fact]
    public void Load_NewerSchemaVersion_IsRejected()
    {
        var store = new ProjectStore(new NullLogger());
        var path = ProjectPath();
        store.Save(Doc("schema"), path);
        var json = File.ReadAllText(path).Replace(
            $"\"schema_version\": {ProjectDocument.CurrentSchemaVersion}",
            $"\"schema_version\": {ProjectDocument.CurrentSchemaVersion + 1}");
        File.WriteAllText(path, json);
        var ex = Assert.Throws<InvalidDataException>(() => store.Load(path));
        Assert.Contains("newer than supported", ex.Message);
    }

    [Fact]
    public void Load_LowerSchemaVersion_IsMigratedToCurrent()
    {
        var store = new ProjectStore(new NullLogger());
        var path = ProjectPath();
        store.Save(Doc("old-schema"), path);
        var json = File.ReadAllText(path).Replace(
            $"\"schema_version\": {ProjectDocument.CurrentSchemaVersion}",
            "\"schema_version\": 1");
        File.WriteAllText(path, json);

        var loaded = store.Load(path);

        Assert.Equal(ProjectDocument.CurrentSchemaVersion, loaded.SchemaVersion);
        Assert.Equal("old-schema", loaded.Name);
    }

    [Fact]
    public void Save_WritesUtf8WithoutBom()
    {
        var store = new ProjectStore(new NullLogger());
        var path = ProjectPath();
        store.Save(Doc("sem-bom"), path);
        var bytes = File.ReadAllBytes(path);
        Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF,
            "projeto deve ser UTF-8 sem BOM");
    }

    [Fact]
    public void LoadOrCreate_ExistingFile_DoesNotCallFactory()
    {
        var store = new ProjectStore(new NullLogger());
        var path = ProjectPath();
        store.Save(Doc("existente"), path);

        var loaded = store.LoadOrCreate(path, () => throw new InvalidOperationException("factory nao deve rodar"));

        Assert.Equal("existente", loaded.Name);
    }

    [Fact]
    public void LoadOrCreate_MissingFile_CreatesAndPersistsFromFactory()
    {
        var store = new ProjectStore(new NullLogger());
        var path = ProjectPath("novo.vjs0le.json");
        Assert.False(File.Exists(path));

        var created = store.LoadOrCreate(path, () => Doc("criado"));

        Assert.Equal("criado", created.Name);
        Assert.True(File.Exists(path));
        Assert.Equal("criado", store.Load(path).Name);
    }

    [Fact]
    public void VerifyRoundTrip_SucceedsThroughFreshStore()
    {
        var store = new ProjectStore(new NullLogger());
        var path = ProjectPath();
        var doc = Doc("roundtrip");

        var result = store.VerifyRoundTrip(doc, path);

        Assert.True(result.Ok, $"expected={result.ExpectedFingerprint} actual={result.ActualFingerprint}");
        Assert.Equal(result.ExpectedFingerprint, result.ActualFingerprint);
        Assert.Equal(path, result.Path);
        Assert.True(File.Exists(path));
    }
}
