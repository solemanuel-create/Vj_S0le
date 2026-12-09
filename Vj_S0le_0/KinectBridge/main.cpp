// KinectBridge - Kinect v1 (1473) bridge for Vj_S0le_0.
//
// Modes:
//   (default)            skeleton/heartbeat JSON lines on stdout (legacy)
//   --snapshot <path>    one color frame PPM (legacy)
//   --stream <mode>      continuous BGRA frames on stdout as binary packets
//                        modes: color, depth, rawdepth, infrared, player,
//                               pointcloud-depth, pointcloud-color
//
// Binary packet (little-endian), per frame:
//   'K','F','B','1'  (4 bytes magic)
//   mode             (1 byte)  1=color 2=depth 3=rawdepth 4=infrared 5=player 6=pcdepth 7=pccolor
//   flags            (1 byte)
//   reserved         (2 bytes)
//   width            (uint16)
//   height           (uint16)
//   payloadBytes     (uint32)  BGRA
//   payload          (payloadBytes)
//
// Why a separate native process: Microsoft.Kinect.dll (SDK v1.8) cannot be
// driven from .NET 9 (TypeLoadException EventDescriptor).
#define NOMINMAX
#include <windows.h>
#include <NuiApi.h>
#include <cstdio>
#include <cstring>
#include <cstdint>
#include <vector>
#include <string>
#include <algorithm>
#include <cmath>
#include <io.h>
#include <fcntl.h>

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

static void json(const char* s) { fputs(s, stdout); fflush(stdout); }

static int modeId(const std::string& m) {
    if (m=="color") return 1; if (m=="depth") return 2; if (m=="rawdepth") return 3;
    if (m=="infrared") return 4; if (m=="player") return 5;
    if (m=="pointcloud-depth"||m=="pointclouddepth") return 6;
    if (m=="pointcloud-color"||m=="pointcloudcolor") return 7;
    return 0;
}

static void writeFrame(uint8_t mode, uint16_t w, uint16_t h, const uint8_t* bgra, uint32_t bytes) {
    uint8_t hdr[16];
    hdr[0]='K'; hdr[1]='F'; hdr[2]='B'; hdr[3]='1';
    hdr[4]=mode; hdr[5]=0; hdr[6]=0; hdr[7]=0;
    hdr[8]= (uint8_t)(w & 0xFF); hdr[9]=(uint8_t)((w>>8)&0xFF);
    hdr[10]=(uint8_t)(h & 0xFF); hdr[11]=(uint8_t)((h>>8)&0xFF);
    hdr[12]=(uint8_t)(bytes & 0xFF); hdr[13]=(uint8_t)((bytes>>8)&0xFF);
    hdr[14]=(uint8_t)((bytes>>16)&0xFF); hdr[15]=(uint8_t)((bytes>>24)&0xFF);
    fwrite(hdr,1,16,stdout);
    fwrite(bgra,1,bytes,stdout);
    fflush(stdout);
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

static int runStream(const std::string& modeStr) {
    int mid = modeId(modeStr);
    if (mid == 0) { fprintf(stderr, "{\"error\":\"modo desconhecido: %s\"}\n", modeStr.c_str()); return 2; }

    DWORD flags = 0;
    bool needColor = (mid==1 || mid==7);
    bool needDepth = (mid==2 || mid==3 || mid==5 || mid==6 || mid==7);
    bool needIr    = (mid==4);
    if (needColor) flags |= NUI_INITIALIZE_FLAG_USES_COLOR;
    if (needDepth) flags |= NUI_INITIALIZE_FLAG_USES_DEPTH_AND_PLAYER_INDEX;
    if (needIr)    flags |= NUI_INITIALIZE_FLAG_USES_COLOR; // IR uses color camera in IR mode on v1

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
    if (FAILED(hr)) { fprintf(stderr, "{\"error\":\"NuiInitialize: %s\"}\n", hrText(hr)); return 3; }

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

    _setmode(_fileno(stdout), _O_BINARY);

    std::vector<uint8_t> outBgra;
    std::vector<uint8_t> colorBgra;
    std::vector<DepthSample> depth;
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
    hr = NuiSkeletonTrackingEnable(next, 0);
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

    for (int i = 1; i < argc; ++i) {
        std::string a = argv[i];
        if (a == "--snapshot" && i + 1 < argc) { doSnapshot = true; snapPath = argv[++i]; }
        else if (a == "--stream" && i + 1 < argc) { streamMode = argv[++i]; }
        else if (a == "--snapshot") { doSnapshot = true; }
    }

    if (!streamMode.empty()) return runStream(streamMode);
    return runLegacy(doSnapshot, snapPath);
}
