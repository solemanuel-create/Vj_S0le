using System;
using System.Runtime.InteropServices;

namespace Vj_S0le_0.Media;

// Minimal Media Foundation interop needed by MediaFoundationVideoSource.
// COM interfaces are flattened (base IMFAttributes methods are repeated in
// IMFMediaType/IMFSample) because the CLR does not add inherited COM methods
// to the vtable automatically. Every method returns HRESULT (PreserveSig).
internal static class MediaFoundationInterop
{
    public const uint MF_VERSION = 0x00020070; // MF_SDK_VERSION 2, MF_API_VERSION 0x70
    public const uint MFSTARTUP_FULL = 0;

    public const uint MF_SOURCE_READER_FIRST_VIDEO_STREAM = 0xFFFFFFFC;
    public const uint MF_SOURCE_READERF_ERROR = 0x00000001;
    public const uint MF_SOURCE_READERF_ENDOFSTREAM = 0x00000002;
    public const uint MF_SOURCE_READERF_STREAMTICK = 0x00000100;
    public const uint MF_SOURCE_READER_ENABLE_VIDEO_PROCESSING = 0x00000001;
    public const uint MFVideoInterlace_Progressive = 2;

    public static readonly Guid MFMediaType_Video = new("73646976-0000-0010-8000-00aa00389b71");
    public static readonly Guid MFVideoFormat_RGB32 = new("00000016-0000-0010-8000-00aa00389b71");
    public static readonly Guid MFVideoFormat_NV12 = new("3231564e-0000-0010-8000-00aa00389b71");
    public static readonly Guid MF_MT_MAJOR_TYPE = new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
    public static readonly Guid MF_MT_SUBTYPE = new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
    public static readonly Guid MF_MT_FRAME_SIZE = new("1652c33d-d6b2-4012-b834-72030849a37d");
    public static readonly Guid MF_MT_DEFAULT_STRIDE = new("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
    public static readonly Guid MF_MT_INTERLACE_MODE = new("e2724bb8-e676-4806-b4b2-a8d6efb44ccd");
    public static readonly Guid MF_MT_FRAME_RATE = new("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");
    public static readonly Guid MF_MT_YUV_MATRIX = new("3e23d450-2c75-4d25-a00e-b91670d12327");
    public static readonly Guid MF_MT_AVG_BITRATE = new("20332624-fb0d-4d9e-bd0d-cbf6786c102e");
    public static readonly Guid MF_MT_PIXEL_ASPECT_RATIO = new("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6");
    public static readonly Guid MFVideoFormat_H264 = new("34363248-0000-0010-8000-00aa00389b71");
    public static readonly Guid MF_MT_VIDEO_NOMINAL_RANGE = new("c21b8ee5-b956-4071-8daf-325edf5cab11");
    public static readonly Guid MF_SOURCE_READER_ENABLE_VIDEO_PROCESSING_GUID = new("fb394f3d-ccf1-42ee-bbb3-f9b845d5681d");
    public static readonly Guid MF_READWRITE_ENABLE_HARDWARE_TRANSFORMS = new("a634a91c-822b-41b9-a494-4de4643612b0");
    public static readonly Guid MF_SOURCE_READER_DISABLE_DXVA = new("aa456cfd-3943-4a1e-a77d-1838c0ea2e35");

    public const uint MFVideoTransferMatrix_BT709 = 1;
    public const uint MFVideoTransferMatrix_BT601 = 2;
    public const uint MFNominalRange_0_255 = 1;
    public const uint MFNominalRange_16_235 = 2;

    [DllImport("mfplat.dll", ExactSpelling = true)]
    public static extern int MFStartup(uint version, uint dwFlags);

    [DllImport("mfplat.dll", ExactSpelling = true)]
    public static extern int MFShutdown();

    [DllImport("mfplat.dll", ExactSpelling = true)]
    public static extern int MFCreateAttributes(out IMFAttributes ppMFAttributes, uint cInitialSize);

    [DllImport("mfplat.dll", ExactSpelling = true)]
    public static extern int MFCreateMediaType(out IMFMediaType ppMFType);

    [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    public static extern int MFCreateSourceReaderFromURL(
        string pwszURL,
        IMFAttributes? pAttributes,
        out IMFSourceReader ppSourceReader);

    // Sink writer = the "record" side of Media Foundation. Same Windows
    // component Resolume-style apps use for the Record button; no ffmpeg.
    [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    public static extern int MFCreateSinkWriterFromURL(
        string? pwszOutputURL,
        IntPtr pByteStream,
        IMFAttributes? pAttributes,
        out IMFSinkWriter ppSinkWriter);

    [DllImport("mfplat.dll", ExactSpelling = true)]
    public static extern int MFCreateMemoryBuffer(uint cbMaxLength, out IMFMediaBuffer ppBuffer);

    [DllImport("mfplat.dll", ExactSpelling = true)]
    public static extern int MFCreateSample(out IMFSample ppIMFSample);

    public static string HResultMessage(int hr) => Marshal.GetExceptionForHR(hr)?.Message ?? $"HRESULT 0x{hr:X8}";
}

internal static class MediaFoundationRuntime
{
    private static readonly object Gate = new();
    private static int _refCount;

    public static bool Acquire(out string? error)
    {
        lock (Gate)
        {
            error = null;
            if (_refCount == 0)
            {
                var hr = MediaFoundationInterop.MFStartup(MediaFoundationInterop.MF_VERSION, MediaFoundationInterop.MFSTARTUP_FULL);
                if (hr < 0)
                {
                    error = MediaFoundationInterop.HResultMessage(hr);
                    return false;
                }
            }
            _refCount++;
            return true;
        }
    }

    public static void Release()
    {
        lock (Gate)
        {
            if (_refCount <= 0) return;
            _refCount--;
            if (_refCount == 0)
            {
                try { MediaFoundationInterop.MFShutdown(); } catch { }
            }
        }
    }
}

[StructLayout(LayoutKind.Explicit, Size = 24)]
internal struct PropVariant
{
    [FieldOffset(0)] public ushort vt;
    [FieldOffset(2)] public ushort wReserved1;
    [FieldOffset(4)] public ushort wReserved2;
    [FieldOffset(6)] public ushort wReserved3;
    [FieldOffset(8)] public long hVal;
    [FieldOffset(8)] public IntPtr pointer;
}

// IMFAttributes: 30 methods after IUnknown.
[ComImport]
[Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMFAttributes
{
    [PreserveSig] int GetItem(Guid guidKey, IntPtr pValue);
    [PreserveSig] int GetItemType(Guid guidKey, out uint pType);
    [PreserveSig] int CompareItem(Guid guidKey, IntPtr value, out int pbResult);
    [PreserveSig] int Compare(IMFAttributes? theirs, uint matchType, out int pbResult);
    [PreserveSig] int GetUINT32(Guid guidKey, out uint punValue);
    [PreserveSig] int GetUINT64(Guid guidKey, out ulong punValue);
    [PreserveSig] int GetDouble(Guid guidKey, out double pfValue);
    [PreserveSig] int GetGUID(Guid guidKey, out Guid pguidValue);
    [PreserveSig] int GetStringLength(Guid guidKey, out uint pcchLength);
    [PreserveSig] int GetString(Guid guidKey, IntPtr pwszValue, uint cchBufSize, IntPtr pcchLength);
    [PreserveSig] int GetAllocatedString(Guid guidKey, out IntPtr ppwszValue, out uint pcchLength);
    [PreserveSig] int GetBlobSize(Guid guidKey, out uint pcbBlobSize);
    [PreserveSig] int GetBlob(Guid guidKey, IntPtr pBuf, uint cbBufSize, IntPtr pcbBlobSize);
    [PreserveSig] int GetAllocatedBlob(Guid guidKey, out IntPtr ppBuf, out uint pcbSize);
    [PreserveSig] int GetUnknown(Guid guidKey, ref Guid riid, out IntPtr ppv);
    [PreserveSig] int SetItem(Guid guidKey, IntPtr value);
    [PreserveSig] int DeleteItem(Guid guidKey);
    [PreserveSig] int DeleteAllItems();
    [PreserveSig] int SetUINT32(Guid guidKey, uint unValue);
    [PreserveSig] int SetUINT64(Guid guidKey, ulong unValue);
    [PreserveSig] int SetDouble(Guid guidKey, double fValue);
    [PreserveSig] int SetGUID(Guid guidKey, Guid guidValue);
    [PreserveSig] int SetString(Guid guidKey, [MarshalAs(UnmanagedType.LPWStr)] string wszValue);
    [PreserveSig] int SetBlob(Guid guidKey, IntPtr pBuf, uint cbBufSize);
    [PreserveSig] int SetUnknown(Guid guidKey, IntPtr pUnknown);
    [PreserveSig] int LockStore();
    [PreserveSig] int UnlockStore();
    [PreserveSig] int GetCount(out uint pcItems);
    [PreserveSig] int GetItemByIndex(uint unIndex, out Guid pguidKey, IntPtr pValue);
    [PreserveSig] int CopyAllItems(IMFAttributes? pDest);
}

// IMFAttributes methods + 5 IMFMediaType methods, flattened.
[ComImport]
[Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMFMediaType
{
    [PreserveSig] int GetItem(Guid guidKey, IntPtr pValue);
    [PreserveSig] int GetItemType(Guid guidKey, out uint pType);
    [PreserveSig] int CompareItem(Guid guidKey, IntPtr value, out int pbResult);
    [PreserveSig] int Compare(IMFAttributes? theirs, uint matchType, out int pbResult);
    [PreserveSig] int GetUINT32(Guid guidKey, out uint punValue);
    [PreserveSig] int GetUINT64(Guid guidKey, out ulong punValue);
    [PreserveSig] int GetDouble(Guid guidKey, out double pfValue);
    [PreserveSig] int GetGUID(Guid guidKey, out Guid pguidValue);
    [PreserveSig] int GetStringLength(Guid guidKey, out uint pcchLength);
    [PreserveSig] int GetString(Guid guidKey, IntPtr pwszValue, uint cchBufSize, IntPtr pcchLength);
    [PreserveSig] int GetAllocatedString(Guid guidKey, out IntPtr ppwszValue, out uint pcchLength);
    [PreserveSig] int GetBlobSize(Guid guidKey, out uint pcbBlobSize);
    [PreserveSig] int GetBlob(Guid guidKey, IntPtr pBuf, uint cbBufSize, IntPtr pcbBlobSize);
    [PreserveSig] int GetAllocatedBlob(Guid guidKey, out IntPtr ppBuf, out uint pcbSize);
    [PreserveSig] int GetUnknown(Guid guidKey, ref Guid riid, out IntPtr ppv);
    [PreserveSig] int SetItem(Guid guidKey, IntPtr value);
    [PreserveSig] int DeleteItem(Guid guidKey);
    [PreserveSig] int DeleteAllItems();
    [PreserveSig] int SetUINT32(Guid guidKey, uint unValue);
    [PreserveSig] int SetUINT64(Guid guidKey, ulong unValue);
    [PreserveSig] int SetDouble(Guid guidKey, double fValue);
    [PreserveSig] int SetGUID(Guid guidKey, Guid guidValue);
    [PreserveSig] int SetString(Guid guidKey, [MarshalAs(UnmanagedType.LPWStr)] string wszValue);
    [PreserveSig] int SetBlob(Guid guidKey, IntPtr pBuf, uint cbBufSize);
    [PreserveSig] int SetUnknown(Guid guidKey, IntPtr pUnknown);
    [PreserveSig] int LockStore();
    [PreserveSig] int UnlockStore();
    [PreserveSig] int GetCount(out uint pcItems);
    [PreserveSig] int GetItemByIndex(uint unIndex, out Guid pguidKey, IntPtr pValue);
    [PreserveSig] int CopyAllItems(IMFAttributes? pDest);
    [PreserveSig] int GetMajorType(out Guid pguidMajorType);
    [PreserveSig] int IsCompressedFormat(out int pfCompressed);
    [PreserveSig] int IsEqual(IMFMediaType? pIMediaType, out uint pdwFlags);
    [PreserveSig] int GetRepresentation(Guid guidRepresentation, out IntPtr ppvRepresentation);
    [PreserveSig] int FreeRepresentation(Guid guidRepresentation, IntPtr pvRepresentation);
}

[ComImport]
[Guid("045fa593-8799-42b8-bc8d-8968c6453507")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMFMediaBuffer
{
    [PreserveSig] int Lock(out IntPtr ppbBuffer, out uint pcbMaxLength, out uint pcbCurrentLength);
    [PreserveSig] int Unlock();
    [PreserveSig] int GetCurrentLength(out uint pcbCurrentLength);
    [PreserveSig] int SetCurrentLength(uint cbCurrentLength);
    [PreserveSig] int GetMaxLength(out uint pcbMaxLength);
}

// IMF2DBuffer: same underlying buffer may implement it when the decoder
// exposes a real 2D pitch — used when the media type omits
// MF_MT_DEFAULT_STRIDE (the artist's 732x854 clip hit exactly that).
// IID from mfapi.idl: a274f81c-016f-4cae-8e9d-7eea5a1d4e9d.
[ComImport]
[Guid("a274f81c-016f-4cae-8e9d-7eea5a1d4e9d")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMF2DBuffer
{
    [PreserveSig] int Lock2D(out IntPtr ppbBuffer, out int plPitch, out uint pcbBufferStart, out uint pcbBufferMax);
    [PreserveSig] int Unlock2D();
    [PreserveSig] int Get2DSize(out uint pcbBufferStart, out uint pcbBufferMax);
    [PreserveSig] int Set2DSize(uint cbBufferStart, uint cbBufferMax);
    [PreserveSig] int IsContiguousLockSupported([MarshalAs(UnmanagedType.Bool)] out bool pfValue);
}

// IMFAttributes methods + 14 IMFSample methods, flattened.
[ComImport]
[Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMFSample
{
    [PreserveSig] int GetItem(Guid guidKey, IntPtr pValue);
    [PreserveSig] int GetItemType(Guid guidKey, out uint pType);
    [PreserveSig] int CompareItem(Guid guidKey, IntPtr value, out int pbResult);
    [PreserveSig] int Compare(IMFAttributes? theirs, uint matchType, out int pbResult);
    [PreserveSig] int GetUINT32(Guid guidKey, out uint punValue);
    [PreserveSig] int GetUINT64(Guid guidKey, out ulong punValue);
    [PreserveSig] int GetDouble(Guid guidKey, out double pfValue);
    [PreserveSig] int GetGUID(Guid guidKey, out Guid pguidValue);
    [PreserveSig] int GetStringLength(Guid guidKey, out uint pcchLength);
    [PreserveSig] int GetString(Guid guidKey, IntPtr pwszValue, uint cchBufSize, IntPtr pcchLength);
    [PreserveSig] int GetAllocatedString(Guid guidKey, out IntPtr ppwszValue, out uint pcchLength);
    [PreserveSig] int GetBlobSize(Guid guidKey, out uint pcbBlobSize);
    [PreserveSig] int GetBlob(Guid guidKey, IntPtr pBuf, uint cbBufSize, IntPtr pcbBlobSize);
    [PreserveSig] int GetAllocatedBlob(Guid guidKey, out IntPtr ppBuf, out uint pcbSize);
    [PreserveSig] int GetUnknown(Guid guidKey, ref Guid riid, out IntPtr ppv);
    [PreserveSig] int SetItem(Guid guidKey, IntPtr value);
    [PreserveSig] int DeleteItem(Guid guidKey);
    [PreserveSig] int DeleteAllItems();
    [PreserveSig] int SetUINT32(Guid guidKey, uint unValue);
    [PreserveSig] int SetUINT64(Guid guidKey, ulong unValue);
    [PreserveSig] int SetDouble(Guid guidKey, double fValue);
    [PreserveSig] int SetGUID(Guid guidKey, Guid guidValue);
    [PreserveSig] int SetString(Guid guidKey, [MarshalAs(UnmanagedType.LPWStr)] string wszValue);
    [PreserveSig] int SetBlob(Guid guidKey, IntPtr pBuf, uint cbBufSize);
    [PreserveSig] int SetUnknown(Guid guidKey, IntPtr pUnknown);
    [PreserveSig] int LockStore();
    [PreserveSig] int UnlockStore();
    [PreserveSig] int GetCount(out uint pcItems);
    [PreserveSig] int GetItemByIndex(uint unIndex, out Guid pguidKey, IntPtr pValue);
    [PreserveSig] int CopyAllItems(IMFAttributes? pDest);
    [PreserveSig] int GetSampleFlags(out uint pdwSampleFlags);
    [PreserveSig] int SetSampleFlags(uint dwSampleFlags);
    [PreserveSig] int GetSampleTime(out long phnsSampleTime);
    [PreserveSig] int SetSampleTime(long hnsSampleTime);
    [PreserveSig] int GetSampleDuration(out long phnsSampleDuration);
    [PreserveSig] int SetSampleDuration(long hnsSampleDuration);
    [PreserveSig] int GetBufferCount(out uint pdwBufferCount);
    [PreserveSig] int GetBufferByIndex(uint dwIndex, out IMFMediaBuffer ppBuffer);
    [PreserveSig] int ConvertToContiguousBuffer(out IMFMediaBuffer ppBuffer);
    [PreserveSig] int AddBuffer(IMFMediaBuffer pBuffer);
    [PreserveSig] int RemoveBufferByIndex(uint dwIndex);
    [PreserveSig] int RemoveAllBuffers();
    [PreserveSig] int GetTotalLength(out uint pcbTotalLength);
    [PreserveSig] int CopyToBuffer(IMFMediaBuffer pBuffer);
}

[ComImport]
[Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMFSourceReader
{
    [PreserveSig] int GetStreamSelection(uint dwStreamIndex, out int pfSelected);
    [PreserveSig] int SetStreamSelection(uint dwStreamIndex, int fSelected);
    [PreserveSig] int GetNativeMediaType(uint dwStreamIndex, uint dwMediaTypeIndex, out IMFMediaType ppMediaType);
    [PreserveSig] int GetCurrentMediaType(uint dwStreamIndex, out IMFMediaType ppMediaType);
    [PreserveSig] int SetCurrentMediaType(uint dwStreamIndex, IntPtr pdwReserved, IMFMediaType pMediaType);
    [PreserveSig] int SetCurrentPosition(Guid guidTimeFormat, ref PropVariant varPosition);
    [PreserveSig] int ReadSample(uint dwStreamIndex, uint dwControlFlags, out uint pdwActualStreamIndex,
        out uint pdwStreamFlags, out long pllTimestamp, out IMFSample? ppSample);
    [PreserveSig] int Flush(uint dwStreamIndex);
    [PreserveSig] int GetServiceForStream(uint dwStreamIndex, Guid guidService, ref Guid riid, out IntPtr ppvObject);
    [PreserveSig] int GetPresentationAttribute(uint dwStreamIndex, Guid guidAttribute, IntPtr pvarAttribute);
}

// IMFMediaType/IMFSample/IMFMediaBuffer are reused above; the sink writer
// encodes RGB32 frames into H.264 inside an MP4 container.
[ComImport]
[Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMFSinkWriter
{
    [PreserveSig] int AddStream(IMFMediaType pTargetMediaType, out uint pdwStreamIndex);
    [PreserveSig] int SetInputMediaType(uint dwStreamIndex, IMFMediaType pInputMediaType, IMFAttributes? pEncodingParameters);
    [PreserveSig] int BeginWriting();
    [PreserveSig] int WriteSample(uint dwStreamIndex, IMFSample pSample);
    [PreserveSig] int SendStreamTick(uint dwStreamIndex, long llTimestamp);
    [PreserveSig] int PlaceMarker(uint dwStreamIndex, IntPtr pvContext);
    [PreserveSig] int NotifyEndOfSegment(uint dwStreamIndex);
    [PreserveSig] int Flush(uint dwStreamIndex);
    // Finalize is a reserved method name in .NET; the vtable position is what matters.
    [PreserveSig] int Finalize_();
    [PreserveSig] int GetServiceForStream(uint dwStreamIndex, Guid guidService, ref Guid riid, out IntPtr ppvObject);
}
