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
