using System;
using Vj_S0le_0.Core;
using Vj_S0le_0.Kinect;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Tracking;

/// <summary>
/// Fase 14 - Videodança (base). Módulo opcional: quando desligado, sinais neutros.
/// Reaproveita o bridge Kinect v1 (skeleton) já existente; não cria pipeline novo.
/// </summary>
public sealed class TrackingModule : IModule
{
    private readonly ProjectModule _project;
    private readonly ILogger _logger;
    private readonly KinectModule _kinect;
    private long _lastFrame = -1;
    private float _prevCx;
    private float _prevCy;
    private float _smoothedMotion;
    private float _smoothedPresence;
    private float _smoothedCx = 0.5f;
    private float _smoothedCy = 0.5f;
    private float _smoothedHandL;
    private float _smoothedHandR;

    public TrackingModule(ProjectModule project, ILogger logger, KinectModule kinect)
    {
        _project = project;
        _logger = logger;
        _kinect = kinect;
    }

    public TrackingSettings Settings => _project.Current.Tracking;
    public bool Enabled => Settings.Enabled;
    public string Source => (Settings.Source ?? "kinect_skeleton").Trim().ToLowerInvariant();

    // Normalized signals (0..1). Neutral defaults.
    public float Presence { get; private set; }
    public float Motion { get; private set; }
    public float CenterX { get; private set; } = 0.5f;
    public float CenterY { get; private set; } = 0.5f;
    public float HandLeftUp { get; private set; }
    public float HandRightUp { get; private set; }
    public string Status { get; private set; } = "off";
    public long Frames { get; private set; }

    public string Name => "Tracking";
    public ModuleHealth Health { get; private set; } = ModuleHealth.Healthy;
    public string? LastError { get; private set; }

    public void Initialize()
    {
        try
        {
            ResetSignals();
            _logger.Info($"[Tracking] ready enabled={Enabled} source={Source} (neutral when off)");
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("[Tracking] initialize failed", ex);
        }
    }

    public void Update(double deltaTime)
    {
        if (!Enabled)
        {
            if (Status != "off") ResetSignals();
            return;
        }

        if (Source == "kinect_skeleton")
        {
            UpdateFromKinectSkeleton();
            return;
        }

        if (Source == "synthetic")
        {
            // Smoke/test: keep injected values (already smoothed).
            Status = "synthetic";
            return;
        }

        // webcam_motion / unknown: keep neutral (no fake signal). Real webcam motion
        // path can be wired in a next increment; this preserves pass-through safety.
        Status = $"source-unavailable:{Source}";
        ApplySmoothed(0f, 0f, 0.5f, 0.5f, 0f, 0f);
    }

    private void UpdateFromKinectSkeleton()
    {
        var (joints, frame) = _kinect.GetJointsSnapshot();
        if (joints.Length == 0 || frame <= 0)
        {
            Status = _kinect.IsConnected ? "kinect:waiting-body" : "kinect:offline";
            ApplySmoothed(0f, 0f, 0.5f, 0.5f, 0f, 0f);
            return;
        }

        if (frame == _lastFrame) { Status = "kinect:tracking"; return; }

        _lastFrame = frame;
        Frames++;

        // Kinect v1 ids: HipCenter=0, Spine=1, ShoulderCenter=2, Head=3,
        // ShoulderLeft=4, HandLeft=7, ShoulderRight=8, HandRight=11.
        bool hasHip = TryGet(joints, 0, out var hip);
        bool hasSpine = TryGet(joints, 1, out var spine);
        bool hasHead = TryGet(joints, 3, out var head);
        bool hasHandL = TryGet(joints, 7, out var handL);
        bool hasHandR = TryGet(joints, 11, out var handR);
        bool hasShoulderL = TryGet(joints, 4, out var shL);
        bool hasShoulderR = TryGet(joints, 8, out var shR);

        var center = hasSpine ? spine : (hasHip ? hip : joints[0]);
        // Normalize X/Y from typical Kinect skeleton space (meters, roughly -2.2..2.2 X, -1.2..1.2 Y)
        float cx = Clamp01((center.X + 2.2f) / 4.4f);
        float cy = Clamp01((center.Y + 1.2f) / 2.4f);
        float dx = cx - _prevCx;
        float dy = cy - _prevCy;
        float motion = Clamp01((float)Math.Sqrt(dx * dx + dy * dy) * 8f);
        _prevCx = cx; _prevCy = cy;

        float presence = 1f;
        float refYL = hasHead ? head.Y : (hasShoulderL ? shL.Y : center.Y + 0.2f);
        float refYR = hasHead ? head.Y : (hasShoulderR ? shR.Y : center.Y + 0.2f);
        float handLUp = hasHandL ? Clamp01((handL.Y - refYL + 0.1f) / 0.4f) : 0f;
        float handRUp = hasHandR ? Clamp01((handR.Y - refYR + 0.1f) / 0.4f) : 0f;

        ApplySmoothed(presence, motion, cx, cy, handLUp, handRUp);
        Status = "kinect:tracking";
    }

    private void ApplySmoothed(float presence, float motion, float cx, float cy, float handL, float handR)
    {
        float s = (float)Math.Clamp(Settings.Smoothing, 0, 0.95);
        _smoothedPresence = Lerp(_smoothedPresence, presence, 1 - s);
        _smoothedMotion = Lerp(_smoothedMotion, motion, 1 - s);
        _smoothedCx = Lerp(_smoothedCx, cx, 1 - s);
        _smoothedCy = Lerp(_smoothedCy, cy, 1 - s);
        _smoothedHandL = Lerp(_smoothedHandL, handL, 1 - s);
        _smoothedHandR = Lerp(_smoothedHandR, handR, 1 - s);
        Presence = _smoothedPresence;
        Motion = _smoothedMotion;
        CenterX = _smoothedCx;
        CenterY = _smoothedCy;
        HandLeftUp = _smoothedHandL;
        HandRightUp = _smoothedHandR;
    }

    private static bool TryGet(KinectSensorAccess.Joint[] joints, int id, out KinectSensorAccess.Joint joint)
    {
        for (int i = 0; i < joints.Length; i++)
            if (joints[i].Id == id) { joint = joints[i]; return true; }
        joint = default;
        return false;
    }

    private void ResetSignals()
    {
        Presence = Motion = HandLeftUp = HandRightUp = 0f;
        CenterX = CenterY = 0.5f;
        _smoothedPresence = _smoothedMotion = _smoothedHandL = _smoothedHandR = 0f;
        _smoothedCx = _smoothedCy = 0.5f;
        _prevCx = 0.5f; _prevCy = 0.5f;
        Status = Enabled ? "waiting" : "off";
    }

    public void Render() { }

    public void Shutdown()
    {
        ResetSignals();
        _logger.Info($"[Tracking] shutdown frames={Frames}");
    }

    /// <summary>Smoke/test hook: inject a synthetic skeleton frame (no hardware).</summary>
    public void InjectSyntheticForSmoke()
    {
        Settings.Enabled = true;
        Settings.Source = "synthetic";
        Settings.Smoothing = 0f; // deterministic
        var joints = new[]
        {
            new KinectSensorAccess.Joint(0, 0f, 0.0f, 2.0f),   // HipCenter
            new KinectSensorAccess.Joint(1, 0f, 0.2f, 2.0f),   // Spine
            new KinectSensorAccess.Joint(2, 0f, 0.4f, 2.0f),   // ShoulderCenter
            new KinectSensorAccess.Joint(3, 0f, 0.6f, 2.0f),   // Head
            new KinectSensorAccess.Joint(4, -0.2f, 0.4f, 2.0f),// ShoulderLeft
            new KinectSensorAccess.Joint(7, -0.2f, 0.1f, 2.0f),// HandLeft (down)
            new KinectSensorAccess.Joint(8, 0.2f, 0.4f, 2.0f), // ShoulderRight
            new KinectSensorAccess.Joint(11, 0.2f, 0.9f, 2.0f) // HandRight (up)
        };
        // Two frames to establish motion/settle values deterministically.
        ComputeFromJoints(joints, Frames + 1);
        ComputeFromJoints(joints, Frames + 1);
    }

    private void ComputeFromJoints(KinectSensorAccess.Joint[] joints, long frame)
    {
        _lastFrame = frame;
        Frames++;
        bool hasHead = TryGet(joints, 3, out var head);
        bool hasSpine = TryGet(joints, 1, out var spine);
        bool hasHip = TryGet(joints, 0, out var hip);
        bool hasHandL = TryGet(joints, 7, out var handL);
        bool hasHandR = TryGet(joints, 11, out var handR);
        bool hasShoulderL = TryGet(joints, 4, out var shL);
        bool hasShoulderR = TryGet(joints, 8, out var shR);
        var center = hasSpine ? spine : (hasHip ? hip : joints[0]);
        float cx = Clamp01((center.X + 2.2f) / 4.4f);
        float cy = Clamp01((center.Y + 1.2f) / 2.4f);
        float dx = cx - _prevCx; float dy = cy - _prevCy;
        float motion = Clamp01((float)Math.Sqrt(dx * dx + dy * dy) * 8f);
        _prevCx = cx; _prevCy = cy;
        float refYL = hasHead ? head.Y : (hasShoulderL ? shL.Y : center.Y + 0.2f);
        float refYR = hasHead ? head.Y : (hasShoulderR ? shR.Y : center.Y + 0.2f);
        float handLUp = hasHandL ? Clamp01((handL.Y - refYL + 0.1f) / 0.4f) : 0f;
        float handRUp = hasHandR ? Clamp01((handR.Y - refYR + 0.1f) / 0.4f) : 0f;
        ApplySmoothed(1f, motion, cx, cy, handLUp, handRUp);
        Status = "synthetic";
    }

    private static float Clamp01(float v) => v < 0 ? 0 : (v > 1 ? 1 : v);
    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
