// KinectBridge - Kinect v1 (1473) skeleton -> newline JSON on stdout.
//
// Why a separate native process: Microsoft.Kinect.dll (SDK v1.8) is compiled
// against .NET Framework and throws TypeLoadException
// (System.Diagnostics.Eventing.EventDescriptor) from .NET 9. The NuiApi it
// wraps is the same one Circle-000 uses (src/kinect1473.cpp) -- native, no CLR.
//
// Measured on this host: NuiInitialize=0x0, NuiSkeletonTrackingEnable=0x0,
// 296/300 skeleton frames arriving. Note E_NUI_DEVICE_IN_USE (0x83010009) when
// another process holds the sensor -- that is why hrText exists.
#define NOMINMAX
#include <windows.h>
#include <NuiApi.h>
#include <cstdio>
#include <cstring>
#include <vector>

static const char* JN[] = {
  "SpineBase","SpineMid","Neck","Head","ShoulderLeft","ElbowLeft","WristLeft","HandLeft",
  "ShoulderRight","ElbowRight","WristRight","HandRight","HipLeft","KneeLeft","AnkleLeft",
  "FootLeft","HipRight","KneeRight","AnkleRight","FootRight" };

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
    return "erro NUI";
}

int main() {
    setvbuf(stdout, nullptr, _IONBF, 0);
    int sensors = 0;
    if (FAILED(NuiGetSensorCount(&sensors)) || sensors == 0) {
        printf("{\"error\":\"nenhum sensor 1473\"}\n"); return 2;
    }

    // Skeleton and colour together: colour proves what the sensor actually
    // sees when no skeleton is tracked, which numbers alone cannot convey.
    HRESULT hr = NuiInitialize(NUI_INITIALIZE_FLAG_USES_SKELETON | NUI_INITIALIZE_FLAG_USES_COLOR
                             | NUI_INITIALIZE_FLAG_USES_DEPTH);
    if (FAILED(hr)) { printf("{\"error\":\"NuiInitialize: %s\"}\n", hrText(hr)); return 3; }

    hr = NuiSkeletonTrackingEnable(nullptr, 0);
    if (FAILED(hr)) {
        printf("{\"error\":\"NuiSkeletonTrackingEnable: %s\"}\n", hrText(hr));
        NuiShutdown(); return 4;
    }

    // Colour stream: a one-shot snapshot written as a raw file so the operator
    // can see the sensor's own view. Without it "nobody tracked" is an opinion.
    HANDLE colorStream = nullptr;
    const char* snapPath = nullptr;
    for (int a = 1; a < __argc; ++a) {
        if (!std::strcmp(__argv[a], "--snapshot") && a + 1 < __argc) snapPath = __argv[a + 1];
    }
    HRESULT chr = NuiImageStreamOpen(NUI_IMAGE_TYPE_COLOR, NUI_IMAGE_RESOLUTION_640x480,
                                     0, 2, nullptr, &colorStream);

    // Depth is what the skeleton engine consumes. A blown-out IR scene (window,
    // lamp, sunlight) blinds it while colour still looks fine, so measuring
    // depth is the only way to tell "empty room" from "sensor cannot see".
    HANDLE depthStream = nullptr;
    HRESULT dhr = NuiImageStreamOpen(NUI_IMAGE_TYPE_DEPTH, NUI_IMAGE_RESOLUTION_320x240,
                                     0, 2, nullptr, &depthStream);

    printf("{\"ready\":true,\"sensors\":%d,\"color\":\"%s\",\"depth\":\"%s\"}\n",
           sensors, hrText(chr), hrText(dhr));

    // Report how much of the depth image is valid (non-zero). A person in view
    // produces a large valid region; a blinded sensor produces near-total zero.
    if (SUCCEEDED(dhr)) {
        for (int tries = 0; tries < 30; ++tries) {
            const NUI_IMAGE_FRAME* f = nullptr;
            if (SUCCEEDED(NuiImageStreamGetNextFrame(depthStream, 100, &f)) && f) {
                NUI_LOCKED_RECT rect;
                f->pFrameTexture->LockRect(0, &rect, nullptr, 0);
                if (rect.pBits) {
                    const unsigned short* d = (const unsigned short*)rect.pBits;
                    int w = 320, h = 240, valid = 0, nearest = 0, farthest = 0;
                    for (int i = 0; i < w * h; ++i) {
                        unsigned short v = d[i];
                        if (v == 0) continue;
                        ++valid;
                        if (nearest == 0 || v < nearest) nearest = v;
                        if (v > farthest) farthest = v;
                    }
                    char m[320];
                    snprintf(m, sizeof(m),
                        "{\"depth_stats\":true,\"valid_pct\":%.1f,\"nearest_mm\":%d,\"farthest_mm\":%d}\n",
                        valid * 100.0 / (w * h), nearest, farthest);
                    fputs(m, stdout);
                }
                f->pFrameTexture->UnlockRect(0);
                NuiImageStreamReleaseFrame(depthStream, f);
                break;
            }
        }
    }

    if (snapPath && SUCCEEDED(chr)) {
        // Wait up to 3s for the first colour frame, then dump BGR as PPM.
        for (int tries = 0; tries < 30; ++tries) {
            const NUI_IMAGE_FRAME* f = nullptr;
            if (SUCCEEDED(NuiImageStreamGetNextFrame(colorStream, 100, &f)) && f) {
                NUI_LOCKED_RECT rect;
                f->pFrameTexture->LockRect(0, &rect, nullptr, 0);
                if (rect.pBits) {
                    int w = 640, h = 480;
                    FILE* fp = std::fopen(snapPath, "wb");
                    if (fp) {
                        std::fprintf(fp, "P6\n%d %d\n255\n", w, h);
                        // BGRA in memory -> RGB for PPM
                        std::vector<unsigned char> rgb((size_t)w * h * 3);
                        for (int i = 0, n = w * h; i < n; ++i) {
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
                }
                f->pFrameTexture->UnlockRect(0);
                NuiImageStreamReleaseFrame(colorStream, f);
                break;
            }
        }
    }

    // Counting what the sensor reports separates "nobody in front" from
    // "tracking is not running". Without this the two look identical on
    // stdout: silence either way, and a person at the sensor cannot tell.
    long frames = 0, seen = 0;
    DWORD lastReport = GetTickCount();

    for (;;) {
        NUI_SKELETON_FRAME frame = {};
        if (FAILED(NuiSkeletonGetNextFrame(100, &frame))) continue;
        ++frames;

        for (int s = 0; s < NUI_SKELETON_COUNT; ++s) {
            const NUI_SKELETON_DATA& sk = frame.SkeletonData[s];
            if (sk.eTrackingState == NUI_SKELETON_POSITION_ONLY) ++seen;
            if (sk.eTrackingState != NUI_SKELETON_TRACKED) continue;

            char buf[4096];
            int k = snprintf(buf, sizeof(buf),
                "{\"tracked\":%d,\"frame\":%d,\"joints\":[", s, frame.dwFrameNumber);
            bool first = true;
            for (int j = 0; j < NUI_SKELETON_POSITION_COUNT; ++j) {
                if (sk.eSkeletonPositionTrackingState[j] == NUI_SKELETON_POSITION_NOT_TRACKED) continue;
                const Vector4& p = sk.SkeletonPositions[j];
                k += snprintf(buf + k, sizeof(buf) - k, "%s[%d,\"%s\",%.4f,%.4f,%.4f]",
                    first ? "" : ",", j, JN[j], p.x, p.y, p.z);
                first = false;
            }
            snprintf(buf + k, sizeof(buf) - k, "]}\n");
            fputs(buf, stdout);
        }

        // Heartbeat once a second: proves the stream is alive while nobody is
        // tracked, so the app can say NO-BODY instead of looking broken.
        // The per-slot states are included because "seen" alone cannot tell a
        // person out of frame from a sensor that is not detecting at all.
        DWORD now = GetTickCount();
        if (now - lastReport >= 1000) {
            lastReport = now;
            char hb[512];
            int k = snprintf(hb, sizeof(hb),
                "{\"heartbeat\":true,\"frames\":%ld,\"seen\":%ld,\"slots\":[", frames, seen);
            for (int s = 0; s < NUI_SKELETON_COUNT; ++s) {
                k += snprintf(hb + k, sizeof(hb) - k, "%s%d", s ? "," : "",
                    (int)frame.SkeletonData[s].eTrackingState);
            }
            snprintf(hb + k, sizeof(hb) - k, "]}\n");
            fputs(hb, stdout);
        }
    }
}