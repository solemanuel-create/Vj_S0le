using System.IO;
using Vj_S0le_0.Core;

// The Microsoft.Kinect assembly is NOT referenced: driving it from .NET 9
// throws TypeLoadException (System.Diagnostics.Eventing.EventDescriptor).
// The SDK lives in KinectBridge.exe instead and speaks JSON over stdout.
using KinectProbe = Vj_S0le_0.Kinect.KinectSensorAccess;

namespace Vj_S0le_0.Kinect;

/// <summary>
/// Kinect v1 (Xbox 360, model 1473) as a SIGNAL source, not a video source.
///
/// The SDK hands out joint positions in metres and a sound-source angle, never a
/// texture; and this app's shaders only accept scalars (ShaderModule.InputBinding).
/// Reading it as a signal is therefore the only coherent fit -- the same path
/// AudioModule already takes for the glow.
///
/// The SDK itself runs in KinectBridge.exe: Microsoft.Kinect.dll cannot be
/// driven from .NET 9 (TypeLoadException on EventDescriptor).
/// </summary>
public sealed class KinectModule : IModule
{
    private readonly ILogger _logger;
    private readonly KinectProbe _access;
    private DateTimeOffset _lastAttempt = DateTimeOffset.MinValue;
    private bool _suspendedForVisual;
    private bool _suspendedForUsb;

    /// <summary>
    /// Wired by the shell to MediaModule.HasCameraDeviceSources: true while any
    /// webcam:*/kinect:* visual source is cached. The skeleton bridge and a
    /// visual stream cannot share the Kinect's USB budget (E_NUI_NOTPOWERED),
    /// so the skeleton — the most polite consumer — yields and resumes by
    /// itself when the budget frees. Polling, not events: sources come and go
    /// through scene rebuilds without a single choke point to hook.
    /// </summary>
    public Func<bool>? UsbCompetitorActive { get; set; }

    public KinectModule(ILogger logger)
    {
        _logger = logger;
        _access = new KinectProbe(logger);
    }

    public string Name => "Kinect";
    public ModuleHealth Health { get; private set; } = ModuleHealth.Degraded;
    public string? LastError { get; private set; }

    public bool IsConnected => _access.Ready;
    public long SkeletonFrames => _access.Frames;
    public int TrackedJoints => _access.Joints;
    public double SecondsSinceSkeleton => _access.SecondsSinceLine;
    internal (KinectSensorAccess.Joint[] joints, long frame) GetJointsSnapshot() => _access.GetJointsSnapshot();

    public void Initialize() => TryStart();

    /// <summary>Kinect v1 SDK is single-owner: pause skeleton bridge while a visual kinect:* stream owns the device.</summary>
    public void SuspendForVisual()
    {
        if (_suspendedForVisual) return;
        _suspendedForVisual = true;
        try { _access.Stop(); } catch { }
        Health = ModuleHealth.Degraded;
        LastError = "pausado: stream visual Kinect ativo";
        _logger.Info("[Kinect] skeleton bridge suspended (visual stream active)");
    }

    /// <summary>
    /// Immediate yield for the USB budget — called by MediaModule.DeviceClaimed
    /// BEFORE a webcam:* source opens, so the bridge releases the sensor ahead
    /// of the camera instead of overlapping for a frame.
    /// </summary>
    public void SuspendForUsbCompetitor()
    {
        if (_suspendedForUsb) return;
        _suspendedForUsb = true;
        try { _access.Stop(); } catch { }
        Health = ModuleHealth.Degraded;
        LastError = "pausado: camera disputando USB";
        _logger.Info("[Kinect] skeleton suspended (camera claiming USB)");
    }

    public void ResumeAfterVisual()
    {
        if (!_suspendedForVisual) return;
        _suspendedForVisual = false;
        LastError = null;
        _lastAttempt = DateTimeOffset.MinValue;
        _logger.Info("[Kinect] skeleton bridge resume requested");
    }

    public void Update(double deltaTime)
    {
        var competitor = UsbCompetitorActive?.Invoke() == true;
        if (competitor)
        {
            if (!_suspendedForUsb) SuspendForUsbCompetitor();
            Health = ModuleHealth.Degraded;
            LastError = "pausado: camera usando o USB";
            return;
        }
        if (_suspendedForUsb)
        {
            _suspendedForUsb = false;
            _lastAttempt = DateTimeOffset.MinValue;
            _logger.Info("[Kinect] skeleton resume (USB livre)");
        }
        if (_suspendedForVisual) return;
        if (_access.Ready)
        {
            // A talkative bridge with nobody in front of it is still healthy:
            // "ready" means the SDK drives the sensor, not that a body exists.
            Health = ModuleHealth.Healthy;
            LastError = _access.Error;
            return;
        }

        Health = ModuleHealth.Degraded;
        LastError = _access.Error;
        TryStart();
    }

    public void Render() { }

    /// <summary>
    /// Starts the bridge with a backoff so a missing Kinect costs nothing and a
    /// replugged one comes back without restarting the app.
    /// </summary>
    private void TryStart()
    {
        if ((DateTimeOffset.UtcNow - _lastAttempt).TotalSeconds < 5) return;
        _lastAttempt = DateTimeOffset.UtcNow;

        var error = _access.Start();
        if (error != null)
        {
            Health = ModuleHealth.Degraded;
            LastError = error;
        }
    }

    public void Shutdown()
    {
        _access.Dispose();
        Health = ModuleHealth.Degraded;
    }
}
