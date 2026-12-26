// KinectBridge - Kinect v1 (1473) bridge for Vj_S0le_0.
//
// Modes:
//   (default)            skeleton/heartbeat JSON lines on stdout (legacy)
//   --snapshot <path>    one color frame PPM (legacy)
//   --stream <mode>      continuous BGRA frames on stdout as binary packets
//                        modes: color, depth, rawdepth, infrared, player,
//                               pointcloud-depth, pointcloud-color,
//                               pointcloud3d, pointcloud3d-depth, pointcloud3d-ir
//
// Binary packet (little-endian), per frame:
//   'K','F','B','1'  (4 bytes magic)
//   mode             (1 byte)  1=color 2=depth 3=rawdepth 4=infrared 5=player
//                               6=pcdepth 7=pccolor 8=audio
//                               9=pc3d-color 10=pc3d-depth 11=pc3d-ir
//   flags            (1 byte)
//   reserved         (2 bytes)
//   width            (uint16)  image: px width; audio: sample rate (16000)
//   height           (uint16)  image: px height; audio: channels (1)
//   payloadBytes     (uint32)  BGRA image / s16le PCM audio / point list
//   payload          (payloadBytes)
//
// Point-list payload (modes 9/10): u32 count, then count records of 16 bytes:
//   float x, y, z   camera-space meters (Kinect skeleton space: x right,
//                   y up, z forward — the GPU projects, no CPU splat)
//   u8 r, g, b, pad sRGB color (mode 9 = RGBD-aligned camera color,
//                   mode 10 = depth heat ramp)
//
// Why a separate native process: Microsoft.Kinect.dll (SDK v1.8) cannot be
// driven from .NET 9 (TypeLoadException EventDescriptor).
#define NOMINMAX
#include <windows.h>
#include <NuiApi.h>
#include <NuiSensor.h>
#include <cstdio>
#include <cstring>
#include <cstdint>
#include <vector>
#include <string>
#include <algorithm>
#include <cmath>
#include <io.h>
#include <fcntl.h>
#include <dmoreg.h>
#include <propsys.h>
#include <mmdeviceapi.h>
#include <Audioclient.h>
#include <functiondiscoverykeys.h>
#include <wmcodecdsp.h>
#include <uuids.h>

static const char* JN[] = {
  "SpineBase","SpineMid","Neck","Head","ShoulderLeft","ElbowLeft","WristLeft","HandLeft",
  "ShoulderRight","ElbowRight","WristRight","HandRight","HipLeft","KneeLeft","AnkleLeft",
  "FootLeft","HipRight","KneeRight","AnkleRight","FootRight" };

// Tracking flags: the v1 sensor only reports a skeleton when the person is
// standing (default) — a seated or close-range user is silently dropped, so
// the app sees "waiting-body" with nobody on stage. Enabling both keeps the
// tracking alive for the real use case (a performer leaning over the table).
static const DWORD kSkeletonTrackingFlags =
    NUI_SKELETON_TRACKING_FLAG_ENABLE_SEATED_SUPPORT |
    NUI_SKELETON_TRACKING_FLAG_ENABLE_IN_NEAR_RANGE;

static const char* hrText(HRESULT hr) {
    if (hr == S_OK)                          return "ok";
    if (hr == E_NUI_DEVICE_IN_USE)           return "outro programa esta segurando o Kinect";
    if (hr == E_NUI_DEVICE_NOT_CONNECTED)    return "sensor 1473 desconectado do USB";
    if (hr == E_NUI_DEVICE_NOT_READY)        return "sensor ainda acordando";
    if (hr == E_NUI_INSUFFICIENTBANDWIDTH)   return "USB sem banda: porta propria necessaria";
    if (hr == E_NUI_FRAME_NO_DATA)           return "nenhum frame no stream";
    if (hr == E_NUI_FEATURE_NOT_INITIALIZED) return "esqueleto nao inicializado";
    if (hr == E_NUI_DATABASE_NOT_FOUND)      return "instalacao do SDK v1.8 incompleta";
    if (hr == E_NUI_NOTGENUINE)              return "o SDK nao reconhece este hardware";
    if (hr == E_NUI_NOTPOWERED)               return "sensor sem energia suficiente (E_NUI_NOTPOWERED)";
    return "erro NUI";
}

static void json(const char* s) { fputs(s, stdout); fflush(stdout); }

static int modeId(const std::string& m) {
    if (m=="color") return 1; if (m=="depth") return 2; if (m=="rawdepth") return 3;
    if (m=="infrared") return 4; if (m=="player") return 5;
    if (m=="pointcloud-depth"||m=="pointclouddepth") return 6;
    if (m=="pointcloud-color"||m=="pointcloudcolor") return 7;
    if (m=="pointcloud3d"||m=="pointcloud-3d"||m=="pc3d") return 9;
    if (m=="pointcloud3d-depth"||m=="pointcloud3d-heat"||m=="pc3d-depth") return 10;
    if (m=="pointcloud3d-ir"||m=="pc3d-ir") return 11;
    return 0;
}

static CRITICAL_SECTION g_writeLock;
static bool g_writeLockReady = false;

static void writeFrame(uint8_t mode, uint16_t w, uint16_t h, const uint8_t* bgra, uint32_t bytes) {
    uint8_t hdr[16];
    hdr[0]='K'; hdr[1]='F'; hdr[2]='B'; hdr[3]='1';
    hdr[4]=mode; hdr[5]=0; hdr[6]=0; hdr[7]=0;
    hdr[8]= (uint8_t)(w & 0xFF); hdr[9]=(uint8_t)((w>>8)&0xFF);
    hdr[10]=(uint8_t)(h & 0xFF); hdr[11]=(uint8_t)((h>>8)&0xFF);
    hdr[12]=(uint8_t)(bytes & 0xFF); hdr[13]=(uint8_t)((bytes>>8)&0xFF);
    hdr[14]=(uint8_t)((bytes>>16)&0xFF); hdr[15]=(uint8_t)((bytes>>24)&0xFF);
    if (g_writeLockReady) EnterCriticalSection(&g_writeLock);
    fwrite(hdr,1,16,stdout);
    fwrite(bgra,1,bytes,stdout);
    fflush(stdout);
    if (g_writeLockReady) LeaveCriticalSection(&g_writeLock);
}

// ---- Mic (opt-in --mic): Kinect audio DMO -> KFB1 mode=8 packets ----
// Recipe from the official C++ samples (SpeechBasics / KinectCommonBridge):
// NuiGetAudioSource -> IMediaObject + IPropertyStore, PCM 16kHz mono s16 out.
static const int AUDIO_MODE_ID = 8;
static const int AUDIO_RATE = 16000;

class StaticMediaBuffer : public IMediaBuffer {
public:
    StaticMediaBuffer() : m_ref(1), m_len(0) {}
    STDMETHODIMP QueryInterface(REFIID riid, void** ppv) override {
        if (riid == IID_IUnknown || riid == IID_IMediaBuffer) { *ppv = this; AddRef(); return S_OK; }
        *ppv = nullptr; return E_NOINTERFACE;
    }
    STDMETHODIMP_(ULONG) AddRef() override { return ++m_ref; }
    STDMETHODIMP_(ULONG) Release() override { ULONG r = --m_ref; if (r == 0) delete this; return r; }
    STDMETHODIMP SetLength(DWORD cb) override {
        if (cb > sizeof(m_data)) return E_INVALIDARG; m_len = cb; return S_OK;
    }
    STDMETHODIMP GetBufferAndLength(BYTE** ppb, DWORD* pcb) override {
        if (ppb) *ppb = m_data; if (pcb) *pcb = m_len; return S_OK;
    }
    STDMETHODIMP GetMaxLength(DWORD* pcb) override { if (pcb) *pcb = sizeof(m_data); return S_OK; }
private:
    ULONG m_ref;
    DWORD m_len;
    BYTE m_data[32768];
};

struct MicCtx {
    IMediaObject* dmo = nullptr;
    HANDLE stop = nullptr;
    HANDLE thread = nullptr;
};
static MicCtx g_mic;

static DWORD WINAPI micThread(LPVOID) {
    StaticMediaBuffer buf;
    DMO_OUTPUT_DATA_BUFFER ob = {};
    ob.pBuffer = &buf;
    DWORD status = 0;
    while (WaitForSingleObject(g_mic.stop, 0) != WAIT_OBJECT_0) {
        ob.dwStatus = 0;
        buf.SetLength(0);
        HRESULT hr = g_mic.dmo->ProcessOutput(0, 1, &ob, &status);
        if (FAILED(hr)) { Sleep(50); continue; }
        if (hr == S_OK) {
            BYTE* data = nullptr; DWORD len = 0;
            buf.GetBufferAndLength(&data, &len);
            if (len > 0)
                writeFrame((uint8_t)AUDIO_MODE_ID, (uint16_t)AUDIO_RATE, 1, data, len);
        }
        if (!(ob.dwStatus & DMO_OUTPUT_DATA_BUFFERF_INCOMPLETE)) Sleep(5);
    }
    return 0;
}

// Returns true when the mic stream started; failures are non-fatal (the
// video modes keep working — the mic is an extra reactive channel).
static bool startMic() {
    // The audio DMO is an in-proc COM object — ProcessOutput/SetOutputType
    // fail with CO_E_NOTINITIALIZED (0x800401F0) without this.
    HRESULT hrCom = CoInitializeEx(nullptr, COINIT_MULTITHREADED);
    (void)hrCom; // RPC_E_CHANGED_MODE/ALREADY_INIT are fine
    INuiAudioBeam* beam = nullptr;
    // Prefer the sensor-object API (KCB pattern): the global NuiGetAudioSource
    // returns a beam whose DMO fails ProcessOutput with ERROR_NOT_FOUND on
    // this SDK build. Sensor 0 is already initialized by runStream's
    // NuiInitialize, so we only need the object handle, not re-init.
    INuiSensor* sensor = nullptr;
    HRESULT hr = NuiCreateSensorByIndex(0, &sensor);
    if (SUCCEEDED(hr) && sensor)
        hr = sensor->NuiGetAudioSource(&beam); // KCB pattern: sensor-object API
    if (FAILED(hr) || !beam) {
        beam = nullptr;
        hr = NuiGetAudioSource(&beam); // legacy fallback
    }
    if (sensor) sensor->Release();
    if (FAILED(hr) || !beam) {
        fprintf(stderr, "{\"warn\":\"NuiGetAudioSource: 0x%08lX\"}\n", (unsigned long)hr);
        return false;
    }
    IMediaObject* dmo = nullptr;
    IPropertyStore* ps = nullptr;
    beam->QueryInterface(IID_IMediaObject, (void**)&dmo);
    beam->QueryInterface(IID_IPropertyStore, (void**)&ps);
    beam->Release();
    if (!dmo) { fprintf(stderr, "{\"warn\":\"audio DMO indisponivel\"}\n"); return false; }

    if (ps) {
        // AEC_SYSTEM_MODE: 4=OPTIBEAM_ARRAY_AND_AEC (needs render endpoint),
        // 5=SINGLE_CHANNEL_NSAGC (mic+NS/AGC only, no echo reference).
        PROPVARIANT pv; PropVariantInit(&pv); pv.vt = VT_I4; pv.lVal = 5;
        ps->SetValue(MFPKEY_WMAAECMA_SYSTEM_MODE, pv);
        PropVariantClear(&pv);
        ps->Release();
    }

    WAVEFORMATEX wf = {};
    wf.wFormatTag = WAVE_FORMAT_PCM;
    wf.nChannels = 1;
    wf.nSamplesPerSec = AUDIO_RATE;
    wf.wBitsPerSample = 16;
    wf.nBlockAlign = 2;
    wf.nAvgBytesPerSec = AUDIO_RATE * 2;
    DMO_MEDIA_TYPE mt = {};
    mt.majortype = MEDIATYPE_Audio;
    mt.subtype = MEDIASUBTYPE_PCM;
    mt.lSampleSize = 0;
    mt.bFixedSizeSamples = TRUE;
    mt.bTemporalCompression = FALSE;
    mt.formattype = FORMAT_WaveFormatEx;
    mt.cbFormat = sizeof(wf);
    mt.pbFormat = (BYTE*)CoTaskMemAlloc(sizeof(wf));
    if (!mt.pbFormat) { dmo->Release(); return false; }
    memcpy(mt.pbFormat, &wf, sizeof(wf));
    hr = dmo->SetOutputType(0, &mt, 0);
    CoTaskMemFree(mt.pbFormat);
    if (FAILED(hr)) {
        fprintf(stderr, "{\"warn\":\"audio SetOutputType: 0x%08lX\"}\n", (unsigned long)hr);
        dmo->Release(); return false;
    }
    // Optional per IMediaObject docs — some builds return ERROR_NOT_FOUND;
    // ProcessOutput works regardless, so warn and continue.
    hr = dmo->AllocateStreamingResources();
    if (FAILED(hr))
        fprintf(stderr, "{\"warn\":\"audio AllocateStreamingResources: 0x%08lX\"}\n", (unsigned long)hr);
    g_mic.dmo = dmo;
    g_mic.stop = CreateEvent(nullptr, TRUE, FALSE, nullptr);
    g_mic.thread = CreateThread(nullptr, 0, micThread, nullptr, 0, nullptr);
    if (!g_mic.thread) { dmo->Release(); g_mic.dmo = nullptr; return false; }
    fprintf(stderr, "{\"info\":\"kinect mic ok: %dHz mono s16\"}\n", AUDIO_RATE);
    return true;
}

static inline void putBGRA(uint8_t* p, uint8_t b,uint8_t g,uint8_t r,uint8_t a=255){ p[0]=b;p[1]=g;p[2]=r;p[3]=a; }

static void depthColor(uint16_t mm, uint8_t& b,uint8_t& g,uint8_t& r) {
    // Map 800..4000mm to a simple heat ramp. 0 = no depth.
    if (mm == 0) { b=g=r=0; return; }
    float t = (float)(mm - 800) / (4000.0f - 800.0f);
    if (t < 0) t = 0; if (t > 1) t = 1;
    // cyan -> green -> yellow -> red
    float x = t * 4.0f;
    if (x < 1.0f) { r=0; g=(uint8_t)(x*255); b=255; }
    else if (x < 2.0f) { r=0; g=255; b=(uint8_t)((2.0f-x)*255); }
    else if (x < 3.0f) { r=(uint8_t)((x-2.0f)*255); g=255; b=0; }
    else { r=255; g=(uint8_t)((4.0f-x)*255); b=0; }
}

static void playerColor(int player, uint8_t& b,uint8_t& g,uint8_t& r) {
    static const uint8_t pal[8][3] = {
        {0,0,0},{255,120,60},{80,255,120},{60,120,255},{255,240,80},{255,80,220},{80,255,255},{220,220,220}
    };
    int i = player & 7; b=pal[i][0]; g=pal[i][1]; r=pal[i][2];
}

struct DepthSample { uint16_t mm; int player; };

static bool getDepthFrame(HANDLE stream, std::vector<DepthSample>& out, int& w, int& h) {
    const NUI_IMAGE_FRAME* f = nullptr;
    HRESULT hr = NuiImageStreamGetNextFrame(stream, 100, &f);
    if (FAILED(hr) || !f) return false;
    bool ok = false;
    NUI_LOCKED_RECT rect;
    if (SUCCEEDED(f->pFrameTexture->LockRect(0, &rect, nullptr, 0)) && rect.pBits) {
        w = 640; h = 480;
        if (rect.size == 320*240*2) { w=320; h=240; }
        else if (rect.size == 640*480*2) { w=640; h=480; }
        else { w=640; h = rect.size / (640*2); if (h<=0) h=480; }
        out.resize((size_t)w*h);
        const uint16_t* d = (const uint16_t*)rect.pBits;
        for (int i=0;i<w*h;i++) {
            uint16_t v = d[i];
            out[i].player = NuiDepthPixelToPlayerIndex(v);
            out[i].mm = NuiDepthPixelToDepth(v);
        }
        ok = true;
        f->pFrameTexture->UnlockRect(0);
    }
    NuiImageStreamReleaseFrame(stream, f);
    return ok;
}

static bool getColorFrame(HANDLE stream, std::vector<uint8_t>& bgra, int& w, int& h) {
    const NUI_IMAGE_FRAME* f = nullptr;
    HRESULT hr = NuiImageStreamGetNextFrame(stream, 100, &f);
    if (FAILED(hr) || !f) return false;
    bool ok=false;
    NUI_LOCKED_RECT rect;
    if (SUCCEEDED(f->pFrameTexture->LockRect(0, &rect, nullptr, 0)) && rect.pBits) {
        w=640; h=480;
        if (rect.size == 1280*960*4) { w=1280; h=960; }
        else if (rect.size == 640*480*4) { w=640; h=480; }
        else { h = rect.size / (w*4); if (h<=0) h=480; }
        bgra.assign(rect.pBits, rect.pBits + (size_t)w*h*4);
        // The SDK's 4th byte is unused X=0, not alpha. Downstream blends with
        // SRC_ALPHA, so A=0 would render the frame fully transparent (black).
        for (size_t i = 3; i < bgra.size(); i += 4) bgra[i] = 255;
        ok=true;
        f->pFrameTexture->UnlockRect(0);
    }
    NuiImageStreamReleaseFrame(stream, f);
    return ok;
}

static bool getInfraredFrame(HANDLE stream, std::vector<uint8_t>& bgra, int& w, int& h) {
    const NUI_IMAGE_FRAME* f = nullptr;
    HRESULT hr = NuiImageStreamGetNextFrame(stream, 100, &f);
    if (FAILED(hr) || !f) return false;
    bool ok=false;
    NUI_LOCKED_RECT rect;
    if (SUCCEEDED(f->pFrameTexture->LockRect(0, &rect, nullptr, 0)) && rect.pBits) {
        w=640; h=480;
        if (rect.size == 640*480*2) { w=640; h=480; }
        else if (rect.size == 320*240*2) { w=320; h=240; }
        else { h = rect.size / (w*2); if (h<=0) h=480; }
        const uint16_t* ir = (const uint16_t*)rect.pBits;
        bgra.resize((size_t)w*h*4);
        for (int i=0;i<w*h;i++) {
            uint16_t v = ir[i];
            float n = (float)v / 1023.0f; if (n>1) n=1; if (n<0) n=0;
            uint8_t g = (uint8_t)(sqrtf(n) * 255.0f);
            putBGRA(&bgra[(size_t)i*4], g,g,g,255);
        }
        ok=true;
        f->pFrameTexture->UnlockRect(0);
    }
    NuiImageStreamReleaseFrame(stream, f);
    return ok;
}

static int runStream(const std::string& modeStr, bool wantMic) {
    int mid = modeId(modeStr);
    if (mid == 0) { fprintf(stderr, "{\"error\":\"modo desconhecido: %s\"}\n", modeStr.c_str()); return 2; }

    DWORD flags = 0;
    bool needColor = (mid==1 || mid==7 || mid==9);
    bool needDepth = (mid==2 || mid==3 || mid==5 || mid==6 || mid==7 || mid==9 || mid==10 || mid==11);
    bool needIr    = (mid==4 || mid==11);
    if (needColor) flags |= NUI_INITIALIZE_FLAG_USES_COLOR;
    if (needDepth) flags |= NUI_INITIALIZE_FLAG_USES_DEPTH_AND_PLAYER_INDEX;
    if (needIr)    flags |= NUI_INITIALIZE_FLAG_USES_COLOR; // IR uses color camera in IR mode on v1
    if (wantMic)   flags |= NUI_INITIALIZE_FLAG_USES_AUDIO;
    // Player-index segmentation only assigns indexes when skeleton tracking
    // is enabled — without it every depth pixel reports player 0 and the
    // mode renders solid black (verified live: 77 frames, luma=0).
    bool needPlayer = (mid == 5 || mid == 9 || mid == 10 || mid == 11);
    if (needPlayer) flags |= NUI_INITIALIZE_FLAG_USES_SKELETON;

    // Mode switches kill the previous bridge and start this one immediately;
    // the SDK releases the sensor a beat after Process.Kill, so retry while
    // the device is still owned (E_NUI_DEVICE_IN_USE = 0x83010009).
    HRESULT hr = E_FAIL;
    for (int attempt = 0; attempt < 30; attempt++) {
        hr = NuiInitialize(flags);
        if (SUCCEEDED(hr)) break;
        if (hr != (HRESULT)0x83010009) break; // not "device in use" -> real error
        Sleep(100);
    }
    if (FAILED(hr)) {
        // Raw HRESULT in hex: hrText only names the common cases — the exact
        // code is needed to diagnose sensor/firmware states on real hardware.
        fprintf(stderr, "{\"error\":\"NuiInitialize: %s\",\"hr\":\"0x%08lX\"}\n",
                hrText(hr), (unsigned long)hr);
        return 3;
    }

    // The v1 SDK exposes a frame-wide depth->color mapper. Use it once per
    // color point-cloud frame instead of making ~40k COM calls per frame.
    INuiSensor* pointSensor = nullptr;
    if (mid == 9 || mid == 11) NuiCreateSensorByIndex(0, &pointSensor);

    HANDLE colorStream = nullptr;
    HANDLE depthStream = nullptr;

    if (needColor) {
        hr = NuiImageStreamOpen(NUI_IMAGE_TYPE_COLOR, NUI_IMAGE_RESOLUTION_640x480, 0, 2, nullptr, &colorStream);
        if (FAILED(hr)) { fprintf(stderr, "{\"error\":\"color stream: %s\"}\n", hrText(hr)); NuiShutdown(); return 4; }
    }
    if (needDepth) {
        hr = NuiImageStreamOpen(NUI_IMAGE_TYPE_DEPTH_AND_PLAYER_INDEX, NUI_IMAGE_RESOLUTION_640x480, 0, 2, nullptr, &depthStream);
        if (FAILED(hr)) { fprintf(stderr, "{\"error\":\"depth stream: %s\"}\n", hrText(hr)); NuiShutdown(); return 4; }
    }
    if (needIr) {
        hr = NuiImageStreamOpen(NUI_IMAGE_TYPE_COLOR_INFRARED, NUI_IMAGE_RESOLUTION_640x480, 0, 2, nullptr, &colorStream);
        if (FAILED(hr)) { fprintf(stderr, "{\"error\":\"infrared stream: %s\"}\n", hrText(hr)); NuiShutdown(); return 4; }
    }

    if (needPlayer) {
        hr = NuiSkeletonTrackingEnable(nullptr, kSkeletonTrackingFlags);
        if (FAILED(hr)) { fprintf(stderr, "{\"error\":\"skeleton: %s\"}\n", hrText(hr)); NuiShutdown(); return 4; }
    }

    _setmode(_fileno(stdout), _O_BINARY);
    InitializeCriticalSection(&g_writeLock);
    g_writeLockReady = true;

    if (wantMic) startMic(); // non-fatal: visual modes still stream without it

    std::vector<uint8_t> outBgra;
    std::vector<uint8_t> colorBgra;
    std::vector<DepthSample> depth;
    std::vector<USHORT> packedDepth;
    std::vector<LONG> colorCoordinates;
    std::vector<uint8_t> pointBuf; // reused: avoids per-frame alloc+zero-fill
    int cw=640,ch=480,dw=640,dh=480;
    const int pcW = 640, pcH = 480;

    for (;;) {
        bool got = false;
        if (mid == 1) {
            got = getColorFrame(colorStream, outBgra, cw, ch);
            if (got) writeFrame((uint8_t)mid, (uint16_t)cw, (uint16_t)ch, outBgra.data(), (uint32_t)outBgra.size());
        } else if (mid == 4) {
            got = getInfraredFrame(colorStream, outBgra, cw, ch);
            if (got) writeFrame((uint8_t)mid, (uint16_t)cw, (uint16_t)ch, outBgra.data(), (uint32_t)outBgra.size());
        } else if (mid == 2 || mid == 3 || mid == 5) {
            got = getDepthFrame(depthStream, depth, dw, dh);
            if (got) {
                outBgra.assign((size_t)dw*dh*4, 0);
                for (int i=0;i<dw*dh;i++) {
                    uint8_t b=0,g=0,r=0;
                    if (mid == 2) { depthColor(depth[i].mm,b,g,r); }
                    else if (mid == 3) {
                        uint16_t mm = depth[i].mm;
                        if (mm>0) {
                            float t = 1.0f - (float)(mm - 400) / (4000.0f - 400.0f);
                            if (t<0) t=0; if (t>1) t=1;
                            uint8_t v = (uint8_t)(t*255.0f);
                            b=g=r=v;
                        }
                    } else {
                        if (depth[i].mm > 0) playerColor(depth[i].player,b,g,r);
                    }
                    putBGRA(&outBgra[(size_t)i*4], b,g,r,255);
                }
                writeFrame((uint8_t)mid, (uint16_t)dw, (uint16_t)dh, outBgra.data(), (uint32_t)outBgra.size());
            }
        } else if (mid == 6 || mid == 7) {
            bool gotD = getDepthFrame(depthStream, depth, dw, dh);
            bool gotC = true;
            if (mid == 7) gotC = getColorFrame(colorStream, colorBgra, cw, ch);
            got = gotD && gotC;
            if (got) {
                outBgra.assign((size_t)pcW*pcH*4, 0);
                for (int y=0;y<dh;y++) {
                    for (int x=0;x<dw;x++) {
                        const auto& s = depth[(size_t)y*dw + x];
                        if (s.mm == 0) continue;
                        Vector4 v = NuiTransformDepthImageToSkeleton((LONG)x, (LONG)y, (s.mm << 3), NUI_IMAGE_RESOLUTION_640x480);
                        if (v.z < 0.2f) continue;
                        float px = (v.x / v.z) * 420.0f + pcW * 0.5f;
                        float py = (-v.y / v.z) * 420.0f + pcH * 0.5f;
                        int ix = (int)px; int iy = (int)py;
                        if (ix < 0 || ix >= pcW || iy < 0 || iy >= pcH) continue;
                        uint8_t b,g,r;
                        if (mid == 7) {
                            LONG cx=0, cy=0;
                            NuiImageGetColorPixelCoordinatesFromDepthPixelAtResolution(
                                NUI_IMAGE_RESOLUTION_640x480, NUI_IMAGE_RESOLUTION_640x480, nullptr,
                                (LONG)x, (LONG)y, (s.mm << 3), &cx, &cy);
                            if (cx >=0 && cx < cw && cy >=0 && cy < ch && !colorBgra.empty()) {
                                size_t idx = ((size_t)cy * cw + cx) * 4;
                                b = colorBgra[idx+0]; g=colorBgra[idx+1]; r=colorBgra[idx+2];
                            } else { depthColor(s.mm,b,g,r); }
                        } else {
                            depthColor(s.mm,b,g,r);
                        }
                        for (int oy=0; oy<2; oy++) for (int ox=0; ox<2; ox++) {
                            int jx=ix+ox, jy=iy+oy; if (jx>=pcW||jy>=pcH) continue;
                            size_t di = ((size_t)jy*pcW + jx)*4;
                            outBgra[di+0]=b; outBgra[di+1]=g; outBgra[di+2]=r; outBgra[di+3]=255;
                        }
                    }
                }
                writeFrame((uint8_t)mid, (uint16_t)pcW, (uint16_t)pcH, outBgra.data(), (uint32_t)outBgra.size());
            }
        } else if (mid == 9 || mid == 10 || mid == 11) {
            // GPU point cloud: emit raw camera-space points (16B each) and
            // let the renderer project them as round sprites — the TD/oF
            // way. CPU only unprojects depth->skeleton space; no splat.
            bool gotD = getDepthFrame(depthStream, depth, dw, dh);
            bool gotC = true;
            if (mid == 9) gotC = getColorFrame(colorStream, colorBgra, cw, ch);
            else if (mid == 11) gotC = getInfraredFrame(colorStream, colorBgra, cw, ch);
            // Depth is the geometry source. RGB/IR only add optional texture
            // color, so a delayed/empty color frame must not blank the cloud.
            got = gotD;
            if (got) {
                // packedDepth (mm<<3 | player) alimenta o unproject skeleton;
                // colorCoordinates vem do frame mapper do INuiSensor — UMA
                // chamada por frame em vez de ~45k por pixel. Antes ambos
                // eram lidos vazios (UB) e o cloud 9/11 caía no fallback.
                if ((size_t)dw * dh != packedDepth.size()) {
                    packedDepth.resize((size_t)dw * dh);
                    colorCoordinates.assign((size_t)dw * dh * 2, 0);
                }
                for (int i = 0; i < dw * dh; ++i) {
                    const auto& s = depth[i];
                    packedDepth[i] = (USHORT)((s.mm << 3) | (s.player & 0x7));
                }
                if ((mid == 9 || mid == 11) && pointSensor
                    && dw == 640 && dh == 480) {
                    pointSensor->NuiImageGetColorPixelCoordinateFrameFromDepthPixelFrameAtResolution(
                        NUI_IMAGE_RESOLUTION_640x480, NUI_IMAGE_RESOLUTION_640x480,
                        (DWORD)(dw * dh), packedDepth.data(),
                        (DWORD)(dw * dh * 2), colorCoordinates.data());
                }
                // Step 2: 320x240 candidates (~77k max). The old baked modes
                // splat every pixel on CPU — this is the perf win that makes
                // the GPU path affordable end-to-end.
                const int step = 2;
                const int gridW = dw / step; // 320
                const int gridH = dh / step; // 240
                const size_t maxPoints = (size_t)gridW * (size_t)gridH;
                // Fixed grid + optional skeleton joints. Fixed grid lets the
                // renderer connect neighboring points into a 3D wire/mesh
                // (row/col adjacency) without changing the 16B record format.
                // Reuse one buffer: no per-frame alloc/zero-fill after first frame.
                const size_t need = 4 + (maxPoints + 40) * 16;
                if (pointBuf.size() != need) pointBuf.assign(need, 0);
                else memset(pointBuf.data() + 4, 0, maxPoints * 16); // clear grid slots only
                uint8_t* dst = pointBuf.data() + 4;
                uint32_t count = (uint32_t)maxPoints; // grid slots always emitted; invalid => alpha 0
                // Prefer the SDK player-index mask. Some Kinect v1 rooms do
                // not produce stable player bits even while depth is live;
                // use a bounded nearest-depth layer as the fallback so the
                // performer does not disappear completely while skeleton
                // acquisition is settling or outside its tracking volume.
                uint16_t nearestMm = 0xffff;
                uint32_t playerSamples = 0;
                for (int y = 0; y < dh; y += step) {
                    for (int x = 0; x < dw; x += step) {
                        const auto& s = depth[(size_t)y*dw + x];
                        if (s.mm == 0 || s.mm < 400 || s.mm > 6000) continue;
                        if (s.mm < nearestMm) nearestMm = s.mm;
                        if (s.player > 0) ++playerSamples;
                    }
                }
                const bool hasPlayerMask = playerSamples >= 64;
                const USHORT fallbackFarMm = (nearestMm < 0xfffe)
                    ? (USHORT)(nearestMm + 900) : (USHORT)0;
                // Step 3: map depth pixel -> skeleton-space XYZ + color.
                // The Kinect SDK does the intrinsics+distortion+parallax.
                // Reject invalid (0) and out-of-range depth.
                for (int gy = 0, y = 0; y < dh; y += step, ++gy) {
                    for (int gx = 0, x = 0; x < dw; x += step, ++gx) {
                        const auto& s = depth[(size_t)y*dw + x];
                        if (s.mm == 0 || s.mm < 400 || s.mm > 6000) continue;
                        if (hasPlayerMask) { if (s.player == 0) continue; }
                        else if (s.mm > fallbackFarMm) continue;
                        Vector4 v = NuiTransformDepthImageToSkeleton(
                            (LONG)x, (LONG)y, packedDepth[(size_t)y*dw + x], NUI_IMAGE_RESOLUTION_640x480);
                        // Skip NaN/degenerate.
                        if (!(v.z > 0.1f) || !(v.z < 8.0f)) continue;
                        uint8_t r = 255, g = 255, b = 255;
                        if (mid == 9) {
                            // Color point cloud: real RGB from the color camera.
                            long cx = colorCoordinates[((size_t)y*dw + x) * 2 + 0];
                            long cy = colorCoordinates[((size_t)y*dw + x) * 2 + 1];
                            if (cx >= 0 && cx < cw && cy >= 0 && cy < ch) {
                                size_t idx = ((size_t)cy*cw + cx) * 4;
                                b = colorBgra[idx+0]; g = colorBgra[idx+1]; r = colorBgra[idx+2];
                            } else {
                                depthColor(s.mm, b, g, r);
                            }
                            // Mild depth shading keeps 3D volume readable without killing color.
                            float nearWeight = 1.0f - (v.z - 0.8f) / 4.2f;
                            if (nearWeight < 0.0f) nearWeight = 0.0f;
                            if (nearWeight > 1.0f) nearWeight = 1.0f;
                            float shade = 0.72f + nearWeight * 0.28f;
                            r = (uint8_t)(r * shade); g = (uint8_t)(g * shade); b = (uint8_t)(b * shade);
                        } else if (mid == 11) {
                            // IR point cloud: luminância do frame IR mapeada
                            // por depth->color coords; rampa iron-bow
                            // (azul profundo -> ciano -> âmbar) + shade de
                            // profundidade. Fallback: profundidade normalizada.
                            long cx = colorCoordinates[((size_t)y*dw + x) * 2 + 0];
                            long cy = colorCoordinates[((size_t)y*dw + x) * 2 + 1];
                            float ir = -1.0f;
                            if (cx >= 0 && cx < cw && cy >= 0 && cy < ch && !colorBgra.empty()) {
                                size_t idx = ((size_t)cy*cw + cx) * 4;
                                ir = colorBgra[idx+1] / 255.0f; // canal gray do BGRA
                            }
                            if (ir < 0.0f) ir = 1.0f - (float)(s.mm - 400) / 5600.0f;
                            float heat = ir * ir * 0.65f + ir * 0.35f;
                            if (heat > 1.0f) heat = 1.0f;
                            // iron-bow 3-stop: #0d1b3e -> #1f9e8f -> #f2d8a0
                            if (heat < 0.5f) {
                                float h2 = heat * 2.0f;
                                r = (uint8_t)(13.0f + 18.0f*h2);
                                g = (uint8_t)(27.0f + 131.0f*h2);
                                b = (uint8_t)(62.0f + 81.0f*h2);
                            } else {
                                float h2 = (heat - 0.5f) * 2.0f;
                                r = (uint8_t)((31.0f + (242.0f-31.0f)*h2));
                                g = (uint8_t)((158.0f + (216.0f-158.0f)*h2));
                                b = (uint8_t)((143.0f + (160.0f-143.0f)*h2));
                            }
                            float nearWeight = 1.0f - (v.z - 0.8f) / 4.2f;
                            if (nearWeight < 0.0f) nearWeight = 0.0f;
                            if (nearWeight > 1.0f) nearWeight = 1.0f;
                            float shade = 0.72f + nearWeight * 0.28f;
                            r = (uint8_t)(r * shade); g = (uint8_t)(g * shade); b = (uint8_t)(b * shade);
                        } else {
                            // Depth mode: restrained monochrome luminance by distance.
                            depthColor(s.mm, b, g, r);
                            float nearWeight = 1.0f - (v.z - 0.8f) / 4.2f;
                            if (nearWeight < 0.0f) nearWeight = 0.0f;
                            if (nearWeight > 1.0f) nearWeight = 1.0f;
                            uint8_t value = (uint8_t)(178.0f + nearWeight * 77.0f);
                            b = g = r = value;
                        }
                        // 16B record: f32 x,y,z + u8 r,g,b,a (LE, x86).
                        // a=255 valid, a=0 invalid slot (renderer skips it).
                        float f[3] = { v.x, v.y, v.z };
                        uint8_t* record = dst + ((size_t)gy * (size_t)gridW + (size_t)gx) * 16;
                        memcpy(record, f, 12);
                        record[12] = r; record[13] = g; record[14] = b; record[15] = 255;
                    }
                }
                // Add the SDK's smoothed tracked joints to the same camera-
                // space cloud. Depth remains the surface; joint markers make
                // the tracked body structure visible and follow the person.
                NUI_SKELETON_FRAME skeletonFrame = {};
                if (SUCCEEDED(NuiSkeletonGetNextFrame(0, &skeletonFrame))) {
                    NuiTransformSmooth(&skeletonFrame, nullptr);
                    for (int si = 0; si < NUI_SKELETON_COUNT && count < maxPoints + 40; ++si) {
                        const auto& sk = skeletonFrame.SkeletonData[si];
                        if (sk.eTrackingState != NUI_SKELETON_TRACKED) continue;
                        for (int ji = 0; ji < NUI_SKELETON_POSITION_COUNT && count < maxPoints + 40; ++ji) {
                            if (sk.eSkeletonPositionTrackingState[ji] == NUI_SKELETON_POSITION_NOT_TRACKED) continue;
                            const Vector4& joint = sk.SkeletonPositions[ji];
                            if (joint.z < 0.4f || joint.z > 6.0f) continue;
                            uint8_t* record = dst + (size_t)count * 16;
                            float f[3] = { joint.x, joint.y, joint.z };
                            memcpy(record, f, 12);
                            record[12] = 255; record[13] = 244; record[14] = 170; record[15] = 255;
                            ++count;
                        }
                    }
                }
                const size_t payload = 4 + (size_t)count * 16;
                pointBuf[0] = (uint8_t)(count & 0xFF);
                pointBuf[1] = (uint8_t)((count >> 8) & 0xFF);
                pointBuf[2] = (uint8_t)((count >> 16) & 0xFF);
                pointBuf[3] = (uint8_t)((count >> 24) & 0xFF);
                writeFrame((uint8_t)mid, 640, 480, pointBuf.data(), (uint32_t)payload);            }
        }
        if (!got) Sleep(5);
    }
}

static int runLegacy(bool doSnapshot, const char* snapPath) {
    int count = 0;
    HRESULT hr = NuiGetSensorCount(&count);
    if (FAILED(hr) || count <= 0) {
        json("{\"ready\":false,\"sensors\":0,\"reason\":\"nenhum sensor Kinect 1473 encontrado\"}\n");
        return 1;
    }
    hr = NuiInitialize(NUI_INITIALIZE_FLAG_USES_SKELETON | NUI_INITIALIZE_FLAG_USES_COLOR);
    if (FAILED(hr)) {
        char b[512];
        snprintf(b, sizeof(b),
            "{\"ready\":false,\"sensors\":%d,\"hr\":\"0x%08lX\",\"reason\":\"%s\"}\n",
            count, (unsigned long)hr, hrText(hr));
        json(b);
        return 2;
    }

    HANDLE next = CreateEventW(nullptr, TRUE, FALSE, nullptr);
    hr = NuiSkeletonTrackingEnable(next, kSkeletonTrackingFlags);
    if (FAILED(hr)) {
        char b[256];
        snprintf(b, sizeof(b),
            "{\"ready\":false,\"sensors\":%d,\"hr\":\"0x%08lX\",\"reason\":\"%s\"}\n",
            count, (unsigned long)hr, hrText(hr));
        json(b);
        NuiShutdown();
        return 3;
    }

    char b[256];
    snprintf(b, sizeof(b), "{\"ready\":true,\"sensors\":%d}\n", count);
    json(b);

    HANDLE colorStream = nullptr;
    if (doSnapshot) {
        NuiImageStreamOpen(NUI_IMAGE_TYPE_COLOR, NUI_IMAGE_RESOLUTION_640x480,
            0, 2, nullptr, &colorStream);
        DWORD t0 = GetTickCount();
        for (;;) {
            const NUI_IMAGE_FRAME* f = nullptr;
            HRESULT hrF = NuiImageStreamGetNextFrame(colorStream, 200, &f);
            if (FAILED(hrF) || !f) {
                if (GetTickCount() - t0 > 5000) {
                    char m[256]; snprintf(m, sizeof(m),
                        "{\"snapshot\":null,\"reason\":\"%s\",\"hr\":\"0x%08lX\"}\n",
                        hrText(hrF), (unsigned long)hrF);
                    fputs(m, stdout); fflush(stdout);
                    break;
                }
                continue;
            }
            NUI_LOCKED_RECT rect;
            if (SUCCEEDED(f->pFrameTexture->LockRect(0, &rect, nullptr, 0)) && rect.pBits) {
                int w = 640, h = 480;
                FILE* fp = nullptr; fopen_s(&fp, snapPath, "wb");
                if (fp) {
                    fprintf(fp, "P6\n%d %d\n255\n", w, h);
                    std::vector<unsigned char> rgb((size_t)w * h * 3);
                    for (int i = 0; i < w * h; ++i) {
                        const unsigned char* px = rect.pBits + i * 4;
                        rgb[i * 3 + 0] = px[2];
                        rgb[i * 3 + 1] = px[1];
                        rgb[i * 3 + 2] = px[0];
                    }
                    std::fwrite(rgb.data(), 1, rgb.size(), fp);
                    std::fclose(fp);
                    char m[256];
                    snprintf(m, sizeof(m), "{\"snapshot\":\"%s\",\"w\":%d,\"h\":%d}\n", snapPath, w, h);
                    fputs(m, stdout);
                }
                f->pFrameTexture->UnlockRect(0);
                NuiImageStreamReleaseFrame(colorStream, f);
                break;
            }
        }
    }

    long frames = 0, seen = 0;
    DWORD lastReport = GetTickCount();

    for (;;) {
        NUI_SKELETON_FRAME frame = {};
        if (FAILED(NuiSkeletonGetNextFrame(100, &frame))) continue;
        ++frames;

        for (int s = 0; s < NUI_SKELETON_COUNT; ++s) {
            const NUI_SKELETON_DATA& sk = frame.SkeletonData[s];
            if (sk.eTrackingState != NUI_SKELETON_TRACKED) continue;
            ++seen;

            fputs("{\"tracked\":1,\"frame\":", stdout);
            fprintf(stdout, "%ld,\"joints\":[", (long)frame.dwFrameNumber);
            bool first = true;
            for (int j = 0; j < NUI_SKELETON_POSITION_COUNT; ++j) {
                const auto& st = sk.eSkeletonPositionTrackingState[j];
                if (st == NUI_SKELETON_POSITION_NOT_TRACKED) continue;
                const Vector4& p = sk.SkeletonPositions[j];
                if (!first) fputc(',', stdout);
                fprintf(stdout, "[%d,%.4f,%.4f,%.4f]", j, p.x, p.y, p.z);
                first = false;
            }
            fputs("]}\n", stdout);
            fflush(stdout);
        }

        DWORD now = GetTickCount();
        if (now - lastReport >= 3000) {
            char hb[128];
            snprintf(hb, sizeof(hb),
                "{\"ready\":true,\"heartbeat\":true,\"frames\":%ld,\"seen\":%ld}\n",
                frames, seen);
            json(hb);
            lastReport = now;
        }
    }

    NuiShutdown();
    return 0;
}

// Orphan guard: the app can be killed without running Close() (taskkill,
// crash, debugger stop), which leaves this bridge holding the single-owner
// Kinect sensor forever — the next launch then fails with
// "outro programa esta segurando o Kinect". Watch the parent process and
// exit when it dies, whatever the cause.
static void parentWatchdog() {
    typedef LONG (NTAPI *PNQIP)(HANDLE, UINT, PVOID, ULONG, PULONG);
    HMODULE ntdll = GetModuleHandleW(L"ntdll.dll");
    auto NtQIP = ntdll ? (PNQIP)GetProcAddress(ntdll, "NtQueryInformationProcess") : nullptr;
    if (!NtQIP) return;
    struct {
        PVOID Reserved1; PVOID PebBaseAddress; PVOID Reserved2[2];
        ULONG_PTR UniqueProcessId; ULONG_PTR InheritedFromUniqueProcessId;
    } pbi{};
    if (NtQIP(GetCurrentProcess(), 0 /*ProcessBasicInformation*/, &pbi, sizeof(pbi), nullptr) != 0) return;
    HANDLE h = OpenProcess(SYNCHRONIZE, FALSE, (DWORD)pbi.InheritedFromUniqueProcessId);
    if (!h) return;
    WaitForSingleObject(h, INFINITE);
    ExitProcess(0);
}

static DWORD WINAPI watchdogThread(LPVOID) { parentWatchdog(); return 0; }

static void startParentWatchdog() {
    HANDLE t = CreateThread(nullptr, 0, watchdogThread, nullptr, 0, nullptr);
    if (t) CloseHandle(t);
}

int main(int argc, char** argv) {
    startParentWatchdog();
    bool doSnapshot = false;
    const char* snapPath = "kinect-snapshot.ppm";
    std::string streamMode;
    bool wantMic = false;

    for (int i = 1; i < argc; ++i) {
        std::string a = argv[i];
        if (a == "--snapshot" && i + 1 < argc) { doSnapshot = true; snapPath = argv[++i]; }
        else if (a == "--stream" && i + 1 < argc) { streamMode = argv[++i]; }
        else if (a == "--mic") { wantMic = true; }
        else if (a == "--snapshot") { doSnapshot = true; }
    }

    if (!streamMode.empty()) return runStream(streamMode, wantMic);
    return runLegacy(doSnapshot, snapPath);
}
