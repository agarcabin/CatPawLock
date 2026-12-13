using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using CatPawLock.Core;

namespace CatPawLock.Native
{
    /// <summary>
    /// Zero-dependency single-frame webcam capture via DirectShow (quartz.dll + COM),
    /// hand-written interop. Takes one JPEG snapshot with a ~3 s timeout and immediately
    /// tears the graph down so the camera is never held open for long. Every failure
    /// (no camera, busy, unsupported format, timeout) returns false silently.
    /// </summary>
    internal sealed class DirectShowCameraCapture : ICameraCapture
    {
        public bool TryCapture(string outputFilePath, int timeoutMs)
        {
            if (string.IsNullOrEmpty(outputFilePath))
            {
                return false;
            }

            if (timeoutMs <= 0)
            {
                timeoutMs = 3000;
            }

            try
            {
                return CaptureRgb24(outputFilePath, timeoutMs);
            }
            catch
            {
                return false;
            }
        }

        private static bool CaptureRgb24(string outputFilePath, int timeoutMs)
        {
            IGraphBuilder graph = null;
            IBaseFilter captureFilter = null;
            IBaseFilter grabberFilter = null;
            ISampleGrabber grabber = null;
            IBaseFilter nullFilter = null;
            IMediaControl control = null;

            try
            {
                graph = (IGraphBuilder)new FilterGraph();
                control = (IMediaControl)graph;

                if (!FindFirstCaptureFilter(graph, out captureFilter))
                {
                    return false;
                }

                grabberFilter = (IBaseFilter)new SampleGrabber();
                grabber = (ISampleGrabber)grabberFilter;
                nullFilter = (IBaseFilter)new NullRenderer();

                if (graph.AddFilter(grabberFilter, "SampleGrabber") != 0
                    || graph.AddFilter(nullFilter, "NullRenderer") != 0)
                {
                    return false;
                }

                // Force an RGB24 media type so the grabber delivers raw, decodeable pixels.
                SetRgb24MediaType(grabber);

                IPin captureOut = FindPin(captureFilter, PinDirection.Output);
                IPin grabberIn = FindPin(grabberFilter, PinDirection.Input);
                IPin grabberOut = FindPin(grabberFilter, PinDirection.Output);
                IPin nullIn = FindPin(nullFilter, PinDirection.Input);

                if (captureOut == null || grabberIn == null || grabberOut == null || nullIn == null)
                {
                    return false;
                }

                if (graph.Connect(captureOut, grabberIn) != 0
                    || graph.Connect(grabberOut, nullIn) != 0)
                {
                    return false;
                }

                int width;
                int height;
                int stride;
                if (!GetConnectedSize(grabber, out width, out height, out stride))
                {
                    return false;
                }

                if (control.Run() != 0)
                {
                    return false;
                }

                try
                {
                    return GrabAndSaveRgb24(grabber, outputFilePath, width, height, stride, timeoutMs);
                }
                finally
                {
                    control.Stop();
                }
            }
            finally
            {
                ReleaseCom(grabber);
                ReleaseCom(grabberFilter);
                ReleaseCom(captureFilter);
                ReleaseCom(nullFilter);
                ReleaseCom(control);
                ReleaseCom(graph);
            }
        }

        private static bool FindFirstCaptureFilter(IGraphBuilder graph, out IBaseFilter captureFilter)
        {
            captureFilter = null;
            ICreateDevEnum devEnum = null;
            IEnumMoniker enumMoniker = null;
            try
            {
                devEnum = (ICreateDevEnum)new SystemDeviceEnum();
                Guid videoCategory = DsGuid.VideoInputDeviceCategory;
                if (devEnum.CreateClassEnumerator(ref videoCategory, out enumMoniker, 0) != 0
                    || enumMoniker == null)
                {
                    return false;
                }

                IMoniker[] monikers = new IMoniker[1];
                int fetched;
                if (enumMoniker.Next(1, monikers, out fetched) != 0 || fetched == 0 || monikers[0] == null)
                {
                    return false;
                }

                object unk;
                Guid iidBaseFilter = DsGuid.IID_IBaseFilter;
                if (monikers[0].BindToObject(null, null, ref iidBaseFilter, out unk) != 0)
                {
                    return false;
                }

                captureFilter = (IBaseFilter)unk;
                return graph.AddFilter(captureFilter, "Capture") == 0;
            }
            finally
            {
                ReleaseCom(enumMoniker);
                ReleaseCom(devEnum);
            }
        }

        private static bool GrabAndSaveRgb24(
            ISampleGrabber grabber, string outputFilePath, int width, int height, int stride, int timeoutMs)
        {
            if (width <= 0 || height <= 0)
            {
                return false;
            }

            int bufferBytes = checked(stride * height);
            if (bufferBytes <= 0 || bufferBytes > 64 * 1024 * 1024)
            {
                return false;
            }

            IntPtr buffer = Marshal.AllocHGlobal(bufferBytes);
            try
            {
                int size = bufferBytes;
                long deadline = Environment.TickCount + timeoutMs;
                bool gotFrame = false;

                while (Environment.TickCount < deadline)
                {
                    // The pointer stays fixed; GetCurrentBuffer writes into it.
                    int query = bufferBytes;
                    if (grabber.GetCurrentBuffer(ref query, buffer) == 0 && query > 0)
                    {
                        size = Math.Min(query, bufferBytes);
                        gotFrame = true;
                        break;
                    }
                    Thread.Sleep(20);
                }

                if (!gotFrame)
                {
                    return false;
                }

                return SaveRgb24Buffer(buffer, width, height, stride, outputFilePath);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        private static bool SaveRgb24Buffer(IntPtr buffer, int width, int height, int stride, string outputFilePath)
        {
            using (Bitmap bmp = new Bitmap(width, height, PixelFormat.Format24bppRgb))
            {
                BitmapData data = bmp.LockBits(
                    new Rectangle(0, 0, width, height),
                    ImageLockMode.WriteOnly,
                    PixelFormat.Format24bppRgb);

                try
                {
                    int dstStride = data.Stride;
                    IntPtr dst = data.Scan0;
                    bool bottomUp = height > 0;
                    int absHeight = Math.Abs(height);

                    for (int row = 0; row < absHeight; row++)
                    {
                        int srcOffset = bottomUp ? (absHeight - 1 - row) * stride : row * stride;
                        IntPtr src = IntPtr.Add(buffer, srcOffset);
                        IntPtr dstRow = IntPtr.Add(dst, row * dstStride);
                        // Copy the tightest of the two strides.
                        int copyBytes = Math.Min(stride, dstStride);
                        CopyMemory(dstRow, src, copyBytes);
                    }
                }
                finally
                {
                    bmp.UnlockBits(data);
                }

                bmp.Save(outputFilePath, ImageFormat.Jpeg);
            }
            return true;
        }

        private static void SetRgb24MediaType(ISampleGrabber grabber)
        {
            VideoInfoHeader vih = new VideoInfoHeader();
            vih.BmiHeader.biSize = 40;
            vih.BmiHeader.biWidth = 0;
            vih.BmiHeader.biHeight = 0;
            vih.BmiHeader.biPlanes = 1;
            vih.BmiHeader.biBitCount = 24;
            vih.BmiHeader.biCompression = 0;
            vih.BmiHeader.biSizeImage = 0;

            IntPtr format = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(VideoInfoHeader)));
            try
            {
                Marshal.StructureToPtr(vih, format, false);

                AMMediaType mediaType = new AMMediaType();
                mediaType.majorType = DsGuid.MediaType_Video;
                mediaType.subType = DsGuid.MediaSubType_RGB24;
                mediaType.fixedSizeSamples = true;
                mediaType.temporalCompression = false;
                mediaType.sampleSize = 0;
                mediaType.formatType = DsGuid.FormatType_VideoInfo;
                mediaType.pUnk = IntPtr.Zero;
                mediaType.cbFormat = Marshal.SizeOf(typeof(VideoInfoHeader));
                mediaType.pbFormat = format;

                grabber.SetMediaType(mediaType);
                grabber.SetBufferSamples(true);
                grabber.SetOneShot(false);
            }
            finally
            {
                Marshal.FreeHGlobal(format);
            }
        }

        private static bool GetConnectedSize(ISampleGrabber grabber, out int width, out int height, out int stride)
        {
            width = 0;
            height = 0;
            stride = 0;

            AMMediaType mediaType = new AMMediaType();
            if (grabber.GetConnectedMediaType(mediaType) != 0 || mediaType.pbFormat == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                VideoInfoHeader vih =
                    (VideoInfoHeader)Marshal.PtrToStructure(mediaType.pbFormat, typeof(VideoInfoHeader));
                width = vih.BmiHeader.biWidth;
                height = vih.BmiHeader.biHeight;
                int bytesPerPixel = Math.Max(1, vih.BmiHeader.biBitCount / 8);
                stride = (width * bytesPerPixel + 3) & ~3;
                return width > 0 && Math.Abs(height) > 0;
            }
            finally
            {
                if (mediaType.pbFormat != IntPtr.Zero)
                {
                    Marshal.FreeCoTaskMem(mediaType.pbFormat);
                }
                if (mediaType.pUnk != IntPtr.Zero)
                {
                    Marshal.FreeCoTaskMem(mediaType.pUnk);
                }
            }
        }

        private static IPin FindPin(IBaseFilter filter, PinDirection direction)
        {
            IEnumPins enumPins;
            if (filter.EnumPins(out enumPins) != 0 || enumPins == null)
            {
                return null;
            }

            try
            {
                IPin[] pins = new IPin[1];
                int fetched;
                while (enumPins.Next(1, pins, out fetched) == 0 && fetched == 1)
                {
                    PinInfo info;
                    PinDirection dir;
                    if (pins[0].QueryPinInfo(out info) == 0
                        && pins[0].QueryDirection(out dir) == 0
                        && dir == direction)
                    {
                        return pins[0];
                    }
                }
                return null;
            }
            finally
            {
                ReleaseCom(enumPins);
            }
        }

        private static void ReleaseCom(object obj)
        {
            if (obj != null && Marshal.IsComObject(obj))
            {
                Marshal.ReleaseComObject(obj);
            }
        }

        [DllImport("msvcrt.dll", EntryPoint = "memcpy", CallingConvention = CallingConvention.Cdecl, SetLastError = false)]
        private static extern IntPtr CopyMemory(IntPtr dest, IntPtr src, int count);
    }

    internal static class DsGuid
    {
        public static readonly Guid VideoInputDeviceCategory = new Guid("860BB310-5D01-11D0-BD3B-00A0C911CE86");
        public static readonly Guid IID_IBaseFilter = new Guid("56A86895-0AD4-11CE-B03A-0020AF0BA770");
        public static readonly Guid MediaType_Video = new Guid("73646976-0000-0010-8000-00AA00389B71");
        public static readonly Guid MediaSubType_RGB24 = new Guid("E436EB7D-524F-11CE-9F53-0020AF0BA770");
        public static readonly Guid FormatType_VideoInfo = new Guid("05589F80-C356-11CE-BF01-00AA0055595A");
    }

    // ---- DirectShow COM interfaces (minimal, hand-written interop) ----

    [ComImport, Guid("E436EBB3-524F-11CE-9F53-0020AF0BA770")]
    internal class FilterGraph
    {
    }

    [ComImport, Guid("62BE5D10-60EB-11D0-BD3B-00A0C911CE86")]
    internal class SystemDeviceEnum
    {
    }

    [ComImport, Guid("C1F400A0-3F08-11D3-9F0B-006008039E37")]
    internal class SampleGrabber
    {
    }

    [ComImport, Guid("C1F400A4-3F08-11D3-9F0B-006008039E37")]
    internal class NullRenderer
    {
    }

    [ComImport, Guid("00020400-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDispatch
    {
        [PreserveSig] int GetTypeInfoCount(out int pctinfo);
        [PreserveSig] int GetTypeInfo(int iTInfo, int lcid, out IntPtr ppTInfo);
        [PreserveSig] int GetIDsOfNames(ref Guid riid, IntPtr rgszNames, int cNames, int lcid, IntPtr rgDispId);
        [PreserveSig] int Invoke(int dispIdMember, ref Guid riid, int lcid, short wFlags, IntPtr pDispParams, IntPtr pVarResult, IntPtr pExcepInfo, IntPtr puArgErr);
    }

    [ComImport, Guid("0000010C-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPersist
    {
        [PreserveSig] int GetClassID(out Guid pClassID);
    }

    [ComImport, Guid("00000109-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPersistStream : IPersist
    {
        [PreserveSig] int IsDirty();
        [PreserveSig] int Load([MarshalAs(UnmanagedType.Interface)] object pStm);
        [PreserveSig] int Save([MarshalAs(UnmanagedType.Interface)] object pStm, [MarshalAs(UnmanagedType.Bool)] bool fClearDirty);
        [PreserveSig] int GetSizeMax(out long pcbSize);
    }

    [ComImport, Guid("0000000F-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMoniker : IPersistStream
    {
        [PreserveSig]
        int BindToObject(
            [MarshalAs(UnmanagedType.Interface)] object pbc,
            [MarshalAs(UnmanagedType.Interface)] object pmkToLeft,
            ref Guid riidResult,
            [MarshalAs(UnmanagedType.Interface)] out object ppvResult);
    }

    [ComImport, Guid("00000102-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IEnumMoniker
    {
        [PreserveSig]
        int Next(int celt, [Out, MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.Interface, SizeParamIndex = 0)] IMoniker[] rgelt, out int pceltFetched);
        [PreserveSig] int Skip(int celt);
        [PreserveSig] int Reset();
        [PreserveSig] int Clone(out IEnumMoniker ppenum);
    }

    [ComImport, Guid("29840822-5B84-11D0-BD3B-00A0C911CE86"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ICreateDevEnum
    {
        [PreserveSig] int CreateClassEnumerator(ref Guid clsidDeviceClass, out IEnumMoniker ppEnumMoniker, int dwFlags);
    }

    [ComImport, Guid("56A86899-0AD4-11CE-B03A-0020AF0BA770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMediaFilter : IPersist
    {
        [PreserveSig] int Stop();
        [PreserveSig] int Pause();
        [PreserveSig] int Run(long tStart);
        [PreserveSig] int GetState(int dwMilliSecsTimeout, out int filtState);
        [PreserveSig] int SetSyncSource(IntPtr pClock);
        [PreserveSig] int GetSyncSource(out IntPtr pClock);
    }

    [ComImport, Guid("56A86895-0AD4-11CE-B03A-0020AF0BA770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IBaseFilter : IMediaFilter
    {
        [PreserveSig] int EnumPins(out IEnumPins ppEnum);
        [PreserveSig] int FindPin([MarshalAs(UnmanagedType.LPWStr)] string Id, out IPin ppPin);
        [PreserveSig] int QueryFilterInfo(out FilterInfo pInfo);
        [PreserveSig] int JoinFilterGraph(IFilterGraph pGraph, [MarshalAs(UnmanagedType.LPWStr)] string pName);
        [PreserveSig] int QueryVendorInfo([MarshalAs(UnmanagedType.LPWStr)] out string pVendorInfo);
    }

    [ComImport, Guid("56A86892-0AD4-11CE-B03A-0020AF0BA770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IEnumPins
    {
        [PreserveSig]
        int Next(int cPins, [Out, MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.Interface, SizeParamIndex = 0)] IPin[] ppPins, out int pcFetched);
        [PreserveSig] int Skip(int cPins);
        [PreserveSig] int Reset();
        [PreserveSig] int Clone(out IEnumPins ppEnum);
    }

    [ComImport, Guid("56A86891-0AD4-11CE-B03A-0020AF0BA770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPin
    {
        [PreserveSig] int Connect(IPin pReceivePin, AMMediaType pmt);
        [PreserveSig] int ReceiveConnection(IPin pConnector, AMMediaType pmt);
        [PreserveSig] int Disconnect();
        [PreserveSig] int ConnectedTo(out IPin pPin);
        [PreserveSig] int ConnectionMediaType(AMMediaType pmt);
        [PreserveSig] int QueryPinInfo(out PinInfo pInfo);
        [PreserveSig] int QueryDirection(out PinDirection pPinDir);
        [PreserveSig] int QueryId([MarshalAs(UnmanagedType.LPWStr)] out string Id);
        [PreserveSig] int QueryAccept(AMMediaType pmt);
        [PreserveSig] int EnumMediaTypes(IntPtr ppEnum);
        [PreserveSig] int QueryInternalConnections(IntPtr apPin, out int nPin);
        [PreserveSig] int EndOfStream();
        [PreserveSig] int BeginFlush();
        [PreserveSig] int EndFlush();
        [PreserveSig] int NewSegment(long tStart, long tStop, double dRate);
    }

    [ComImport, Guid("56A8689F-0AD4-11CE-B03A-0020AF0BA770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IFilterGraph
    {
        [PreserveSig] int AddFilter(IBaseFilter pFilter, [MarshalAs(UnmanagedType.LPWStr)] string pName);
        [PreserveSig] int RemoveFilter(IBaseFilter pFilter);
        [PreserveSig] int EnumFilters(out IntPtr ppEnum);
        [PreserveSig] int FindFilterByName([MarshalAs(UnmanagedType.LPWStr)] string pName, out IBaseFilter ppFilter);
        [PreserveSig] int ConnectDirect(IPin ppinOut, IPin ppinIn, AMMediaType pmt);
        [PreserveSig] int Reconnect(IPin ppin);
        [PreserveSig] int Disconnect(IPin ppin);
        [PreserveSig] int SetDefaultSyncSource();
    }

    [ComImport, Guid("56A868A9-0AD4-11CE-B03A-0020AF0BA770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IGraphBuilder : IFilterGraph
    {
        [PreserveSig] int Connect(IPin ppinOut, IPin ppinIn);
        [PreserveSig] int Render(IPin ppinOut);
        [PreserveSig] int RenderFile([MarshalAs(UnmanagedType.LPWStr)] string lpcwstrFile, [MarshalAs(UnmanagedType.LPWStr)] string lpcwstrPlayList);
        [PreserveSig] int AddSourceFilter([MarshalAs(UnmanagedType.LPWStr)] string lpcwstrFileName, [MarshalAs(UnmanagedType.LPWStr)] string lpcwstrFilterName, out IBaseFilter ppFilter);
        [PreserveSig] int SetLogFile(IntPtr hFile);
        [PreserveSig] int Abort();
        [PreserveSig] int ShouldOperationContinue();
    }

    [ComImport, Guid("56A868B1-0AD4-11CE-B03A-0020AF0BA770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMediaControl : IDispatch
    {
        [PreserveSig] int Run();
        [PreserveSig] int Pause();
        [PreserveSig] int Stop();
        [PreserveSig] int GetState(int msTimeout, out int pfs);
        [PreserveSig] int RenderFile([MarshalAs(UnmanagedType.LPWStr)] string strFilename);
        [PreserveSig] int AddSourceFilter([MarshalAs(UnmanagedType.LPWStr)] string strFilename, out object ppUnk);
        [PreserveSig] int get_FilterCollection(out object ppUnk);
        [PreserveSig] int get_RegFilterCollection(out object ppUnk);
        [PreserveSig] int StopWhenReady();
    }

    [ComImport, Guid("6B652FFF-11FE-4FCE-92AD-0266B5D7C78F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ISampleGrabber
    {
        [PreserveSig] int SetOneShot([MarshalAs(UnmanagedType.Bool)] bool oneShot);
        [PreserveSig] int SetMediaType([In] AMMediaType pType);
        [PreserveSig] int GetConnectedMediaType([Out] AMMediaType pType);
        [PreserveSig] int SetBufferSamples([MarshalAs(UnmanagedType.Bool)] bool bufferThem);
        [PreserveSig] int GetCurrentBuffer(ref int pBufferSize, IntPtr pBuffer);
        [PreserveSig] int GetCurrentSample(out IntPtr ppSample);
        [PreserveSig] int SetCallback(IntPtr pCallback, int whichMethodToCallback);
    }

    // ---- DirectShow structures ----

    [StructLayout(LayoutKind.Sequential)]
    internal class AMMediaType
    {
        public Guid majorType;
        public Guid subType;
        [MarshalAs(UnmanagedType.Bool)] public bool fixedSizeSamples;
        [MarshalAs(UnmanagedType.Bool)] public bool temporalCompression;
        public int sampleSize;
        public Guid formatType;
        public IntPtr pUnk;
        public int cbFormat;
        public IntPtr pbFormat;
    }

    internal enum PinDirection
    {
        Input = 0,
        Output = 1
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PinInfo
    {
        public IntPtr pFilter;
        public PinDirection dir;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string achName;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct FilterInfo
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string achName;
        public IntPtr pGraph;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct BitmapInfoHeader
    {
        public uint biSize;
        public int biWidth;
        public int biHeight;
        public ushort biPlanes;
        public ushort biBitCount;
        public uint biCompression;
        public uint biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public uint biClrUsed;
        public uint biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct DsRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct VideoInfoHeader
    {
        public DsRect SrcRect;
        public DsRect TargetRect;
        public uint BitRate;
        public uint BitErrorRate;
        public long AvgTimePerFrame;
        public BitmapInfoHeader BmiHeader;
    }
}
