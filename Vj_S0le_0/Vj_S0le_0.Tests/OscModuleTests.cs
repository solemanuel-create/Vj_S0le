using System.IO;
using System.Net;
using System.Net.Sockets;
using Vj_S0le_0.Media;
using Vj_S0le_0.Osc;
using Vj_S0le_0.Project;
using Vj_S0le_0.Scenes;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Fase 19 — OscModule sobre UDP loopback real: saída envia datagramas
/// /vj/* decodificáveis e a entrada despacha comandos p/ o handler.
/// </summary>
public class OscModuleTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "vjosc_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private static int FreePort()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var p = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return p;
    }

    private (OscModule Osc, ProjectModule Project) CreateModule(int inPort, int outPort)
    {
        var logger = new NullLogger();
        var project = new ProjectModule(logger, Path.Combine(_dir, "t.vjs0le.json"));
        project.Initialize();
        project.Current.Osc.Enabled = true;
        project.Current.Osc.OutEnabled = true;
        project.Current.Osc.OutHost = "127.0.0.1";
        project.Current.Osc.OutPort = outPort;
        project.Current.Osc.InPort = inPort;
        project.Current.Osc.OutHz = 60;

        var media = new MediaModule(logger);
        var scenes = new SceneModule(project, media, logger);
        scenes.Initialize();
        var osc = new OscModule(project, logger, scenes: scenes);
        osc.Initialize();
        return (osc, project);
    }

    [Fact]
    public void Tx_SendsDecodableVjDatagrams()
    {
        var outPort = FreePort();
        var (osc, _) = CreateModule(inPort: 0, outPort: outPort);
        try
        {
            using var rx = new UdpClient();
            rx.Client.ReceiveTimeout = 3000;
            rx.Client.Bind(new IPEndPoint(IPAddress.Loopback, outPort));

            osc.Update(1.0); // força um burst (accum >= intervalo)

            IPEndPoint? remote = null;
            var datagram = rx.Receive(ref remote);
            var msgs = OscMessage.DecodeDatagram(datagram);
            Assert.Contains(msgs, m => m.Address == "/vj/scene/index");
            Assert.True(osc.TxCount > 0);
        }
        finally { osc.Shutdown(); }
    }

    [Fact]
    public void Rx_DispatchesCommandsToHandler()
    {
        var inPort = FreePort();
        var (osc, _) = CreateModule(inPort: inPort, outPort: FreePort());
        try
        {
            string? gotAddr = null;
            var gotArgs = new List<object>();
            osc.CommandHandler = (addr, args) =>
            {
                gotAddr = addr;
                gotArgs.AddRange(args);
                return true;
            };

            osc.Update(0.016); // sobe o listener
            using var tx = new UdpClient();
            var payload = OscMessage.Float("/vj/test/probe", 0.5f).Encode();
            tx.Send(payload, payload.Length, "127.0.0.1", inPort);

            var deadline = DateTime.UtcNow.AddSeconds(3);
            while (gotAddr == null && DateTime.UtcNow < deadline)
                Thread.Sleep(20);

            Assert.Equal("/vj/test/probe", gotAddr);
            Assert.Equal(0.5f, Assert.IsType<float>(Assert.Single(gotArgs)), 3);
            Assert.True(osc.RxCount > 0);
        }
        finally { osc.Shutdown(); }
    }

    [Fact]
    public void Disabled_DoesNotSendOrListen()
    {
        var logger = new NullLogger();
        var project = new ProjectModule(logger, Path.Combine(_dir, "t.vjs0le.json"));
        project.Initialize(); // Osc.Enabled = false por default
        var osc = new OscModule(project, logger);
        osc.Initialize();
        try
        {
            osc.Update(1.0);
            Assert.Equal(0, osc.TxCount);
            Assert.Equal(0, osc.RxCount);
        }
        finally { osc.Shutdown(); }
    }
}
