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

    HRESULT hr = NuiInitialize(NUI_INITIALIZE_FLAG_USES_SKELETON);
    if (FAILED(hr)) { printf("{\"error\":\"NuiInitialize: %s\"}\n", hrText(hr)); return 3; }

    hr = NuiSkeletonTrackingEnable(nullptr, 0);
    if (FAILED(hr)) {
        printf("{\"error\":\"NuiSkeletonTrackingEnable: %s\"}\n", hrText(hr));
        NuiShutdown(); return 4;
    }

    printf("{\"ready\":true,\"sensors\":%d}\n", sensors);

    for (;;) {
        NUI_SKELETON_FRAME frame = {};
        if (FAILED(NuiSkeletonGetNextFrame(100, &frame))) continue;

        for (int s = 0; s < NUI_SKELETON_COUNT; ++s) {
            const NUI_SKELETON_DATA& sk = frame.SkeletonData[s];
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
    }
}