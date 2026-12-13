using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using CatPawLock.Core;

namespace CatPawLock.Native
{
    /// <summary>
    /// Zero-dependency single-frame webcam capture via DirectShow (quartz.dll + COM),
    /// hand-written interop. Takes one JPEG snapshot with a bounded timeout and immediately
    /// tears the graph down so the camera is never held open for long. Every failure
    /// (no camera, busy, unsupported format, timeout) returns false silently and records a
    /// stage-by-stage diagnostic in <see cref="LastError"/>.
    ///
    /// Instead of forcing RGB24 (which many UVC webcams reject because they negotiate
    /// MJPG/NV12/YUY2), the grabber accepts any video format; the negotiated subtype is read
    /// back after Connect and the frame is saved accordingly (MJPG -> direct JPEG bytes,
    /// RGB24/RGB32 -> Bitmap, YUY2 -> converted).
    /// </summary>
    internal sealed class DirectShowCameraCapture : ICameraCapture
    {
        private string _lastError = string.Empty;
        private static string _reportPath;

        public string LastError
        {
            get { return _lastError; }
        }

        /// <summary>
        /// When set, the stage-by-stage diagnostic is written to this file after every step so a
        /// native crash still leaves the last reached stage on disk.
        /// </summary>
        public string ReportPath
        {
            get { return _reportPath; }
            set { _reportPath = value; }
        }

        private static void Note(StringBuilder report, string text)
        {
            report.Append(text);
            if (!string.IsNullOrEmpty(_reportPath))
            {
                try
                {
                    System.IO.File.WriteAllText(_reportPath, "diagnostic=" + report.ToString() + Environment.NewLine);
                }
                catch
                {
                }
            }
        }

        public bool TryCapture(string outputFilePath, int timeoutMs)
        {
            _lastError = string.Empty;
            if (string.IsNullOrEmpty(outputFilePath))
            {
                _lastError = "阶段=参数; 详情=输出路径为空";
                return false;
            }

            if (timeoutMs <= 0)
            {
                timeoutMs = 3000;
            }

            StringBuilder report = new StringBuilder();
            try
            {
                return CaptureLoop(outputFilePath, timeoutMs, report);
            }
            catch (Exception ex)
            {
                report.AppendFormat(" | 阶段=异常; 详情={0}", ex.Message);
                return false;
            }
            finally
            {
                _lastError = report.ToString();
            }
        }

        private static bool CaptureLoop(string outputFilePath, int timeoutMs, StringBuilder report)
        {
            IGraphBuilder graph = null;
            IMediaControl control = null;
            ICreateDevEnum devEnum = null;
            IEnumMoniker enumMoniker = null;

            try
            {
                graph = (IGraphBuilder)new FilterGraph();
                control = (IMediaControl)graph;
                Note(report, "阶段=建图; 结果=成功");

                devEnum = (ICreateDevEnum)new SystemDeviceEnum();
                Guid cat = DsGuid.VideoInputDeviceCategory;
                int hrEnum = devEnum.CreateClassEnumerator(ref cat, out enumMoniker, 0);
                Note(report, string.Format(" | 阶段=枚举设备; hr=0x{0:X8}", hrEnum));
                if (hrEnum != 0 || enumMoniker == null)
                {
                    Note(report, "; 结果=无视频输入设备枚举器");
                    return false;
                }

                IMoniker[] monikers = new IMoniker[8];
                int fetched;
                int hrNext = enumMoniker.Next(monikers.Length, monikers, out fetched);
                Note(report, string.Format(" | 阶段=列出设备; hr=0x{0:X8}; 数量={1}", hrNext, fetched));
                if (fetched == 0)
                {
                    Note(report, "; 结果=未发现视频输入设备");
                    return false;
                }

                for (int i = 0; i < fetched; i++)
                {
                    Note(report, string.Format(" | 设备[{0}]:", i));
                    if (monikers[i] == null)
                    {
                        Note(report, "moniker为空");
                        continue;
                    }

                    // Standard DirectShow device binding (IMoniker.BindToObject with a NULL bind
                    // context). Some machines' device monikers reject a null context with E_INVALIDARG
                    // or cannot instantiate the capture filter; both are reported and degrade silently.
                    object bound;
                    Guid iidBaseFilter = DsGuid.IID_IBaseFilter;
                    int hrBind = monikers[i].BindToObject(null, null, ref iidBaseFilter, out bound);
                    Note(report, string.Format("绑定hr=0x{0:X8}", hrBind));
                    IBaseFilter captureFilter = bound as IBaseFilter;
                    if (hrBind != 0 || captureFilter == null)
                    {
                        Note(report, "(绑定失败)");
                        continue;
                    }

                    int hrAdd = graph.AddFilter(captureFilter, "Capture");
                    Note(report, string.Format(";AddFilter=0x{0:X8}", hrAdd));
                    if (hrAdd != 0)
                    {
                        continue;
                    }

                    bool ok = CaptureFromFilter(graph, control, captureFilter, outputFilePath, timeoutMs, report);
                    if (ok)
                    {
                        return true;
                    }
                    Note(report, ";该设备失败，尝试下一个");
                }

                Note(report, "; 结果=所有设备均失败");
                return false;
            }
            finally
            {
                Release(enumMoniker);
                Release(devEnum);
                Release(control);
                Release(graph);
            }
        }

        private static bool CaptureFromFilter(
            IGraphBuilder graph,
            IMediaControl control,
            IBaseFilter captureFilter,
            string outputFilePath,
            int timeoutMs,
            StringBuilder report)
        {
            IBaseFilter grabberFilter = null;
            ISampleGrabber grabber = null;
            IBaseFilter nullFilter = null;
            try
            {
                grabberFilter = (IBaseFilter)new SampleGrabber();
                grabber = (ISampleGrabber)grabberFilter;
                nullFilter = (IBaseFilter)new NullRenderer();

                int hrAddG = graph.AddFilter(grabberFilter, "Grabber");
                int hrAddN = graph.AddFilter(nullFilter, "Null");
                report.AppendFormat(";加滤镜=0x{0:X8}/0x{1:X8}", hrAddG, hrAddN);
                if (hrAddG != 0 || hrAddN != 0)
                {
                    report.Append("(加滤镜失败)");
                    return false;
                }

                // Accept any video subtype; the real one is read back after Connect.
                SetWildcardVideoType(grabber);
                grabber.SetBufferSamples(true);
                grabber.SetOneShot(false);

                IPin captureOut = FindPin(captureFilter, PinDirection.Output);
                IPin grabberIn = FindPin(grabberFilter, PinDirection.Input);
                IPin grabberOut = FindPin(grabberFilter, PinDirection.Output);
                IPin nullIn = FindPin(nullFilter, PinDirection.Input);

                report.AppendFormat(";引脚={0}/{1}/{2}/{3}",
                    captureOut != null, grabberIn != null, grabberOut != null, nullIn != null);
                if (captureOut == null || grabberIn == null || grabberOut == null || nullIn == null)
                {
                    report.Append("(引脚缺失)");
                    return false;
                }

                int hrConnect1 = graph.Connect(captureOut, grabberIn);
                report.AppendFormat(";Connect(采集→Grabber)=0x{0:X8}", hrConnect1);
                if (hrConnect1 != 0)
                {
                    report.Append("(连接失败:摄像头可能不支持通配格式)");
                    return false;
                }

                int hrConnect2 = graph.Connect(grabberOut, nullIn);
                report.AppendFormat(";Connect(Grabber→Null)=0x{0:X8}", hrConnect2);
                if (hrConnect2 != 0)
                {
                    return false;
                }

                int width, height, stride;
                Guid subtype;
                if (!GetConnectedInfo(grabber, out width, out height, out stride, out subtype))
                {
                    report.Append("(读取协商格式失败)");
                    return false;
                }
                report.AppendFormat(";协商格式={0};{1}x{2}", GuidName(subtype), width, height);

                int hrRun = control.Run();
                report.AppendFormat(";Run=0x{0:X8}", hrRun);
                if (hrRun != 0)
                {
                    report.Append("(运行失败)");
                    return false;
                }

                try
                {
                    return GrabAndSave(grabber, outputFilePath, width, height, stride, subtype, timeoutMs, report);
                }
                finally
                {
                    control.Stop();
                }
            }
            finally
            {
                Release(grabber);
                Release(grabberFilter);
                Release(nullFilter);
            }
        }

        private static bool GrabAndSave(
            ISampleGrabber grabber,
            string outputFilePath,
            int width,
            int height,
            int stride,
            Guid subtype,
            int timeoutMs,
            StringBuilder report)
        {
            if (width <= 0 || height <= 0)
            {
                report.Append("(宽高无效)");
                return false;
            }

            int bufferBytes = checked(stride * Math.Abs(height));
            if (bufferBytes <= 0 || bufferBytes > 64 * 1024 * 1024)
            {
                report.Append("(缓冲区尺寸无效)");
                return false;
            }

            IntPtr buffer = Marshal.AllocHGlobal(bufferBytes);
            try
            {
                int got = 0;
                long deadline = Environment.TickCount + timeoutMs;
                while (Environment.TickCount < deadline)
                {
                    int query = bufferBytes;
                    int hr = grabber.GetCurrentBuffer(ref query, buffer);
                    if (hr == 0 && query > 0)
                    {
                        got = Math.Min(query, bufferBytes);
                        break;
                    }
                    Thread.Sleep(15);
                }

                if (got == 0)
                {
                    report.Append("(抓帧超时)");
                    return false;
                }
                report.AppendFormat(";抓到{0}字节", got);

                if (subtype == DsGuid.MediaSubType_MJPG)
                {
                    // MJPEG frames are already JPEG.
                    WriteBytes(buffer, got, outputFilePath);
                    return true;
                }
                if (subtype == DsGuid.MediaSubType_RGB24)
                {
                    return SaveRgbBuffer(buffer, width, height, stride, outputFilePath, 24);
                }
                if (subtype == DsGuid.MediaSubType_RGB32)
                {
                    return SaveRgbBuffer(buffer, width, height, stride, outputFilePath, 32);
                }
                if (subtype == DsGuid.MediaSubType_YUY2)
                {
                    return SaveYuy2Buffer(buffer, width, height, stride, outputFilePath);
                }

                report.Append("(不支持的格式)");
                return false;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        private static void SetWildcardVideoType(ISampleGrabber grabber)
        {
            AMMediaType mt = new AMMediaType();
            mt.majorType = DsGuid.MediaType_Video;
            mt.subType = Guid.Empty;       // accept any video subtype
            mt.formatType = Guid.Empty;    // accept any format block
            mt.fixedSizeSamples = false;
            mt.temporalCompression = false;
            mt.sampleSize = 0;
            mt.pUnk = IntPtr.Zero;
            mt.cbFormat = 0;
            mt.pbFormat = IntPtr.Zero;
            grabber.SetMediaType(mt);
        }

        private static bool GetConnectedInfo(
            ISampleGrabber grabber, out int width, out int height, out int stride, out Guid subtype)
        {
            width = 0;
            height = 0;
            stride = 0;
            subtype = Guid.Empty;

            AMMediaType mt = new AMMediaType();
            if (grabber.GetConnectedMediaType(mt) != 0)
            {
                return false;
            }

            try
            {
                subtype = mt.subType;
                if (mt.pbFormat != IntPtr.Zero)
                {
                    VideoInfoHeader vih = (VideoInfoHeader)Marshal.PtrToStructure(mt.pbFormat, typeof(VideoInfoHeader));
                    width = vih.BmiHeader.biWidth;
                    height = vih.BmiHeader.biHeight;
                    int bpp = Math.Max(8, (int)vih.BmiHeader.biBitCount);
                    stride = (width * (bpp / 8) + 3) & ~3;
                }
                return width > 0 && Math.Abs(height) > 0;
            }
            finally
            {
                if (mt.pbFormat != IntPtr.Zero) Marshal.FreeCoTaskMem(mt.pbFormat);
                if (mt.pUnk != IntPtr.Zero) Marshal.FreeCoTaskMem(mt.pUnk);
            }
        }

        private static bool SaveRgbBuffer(IntPtr buffer, int width, int height, int stride, string outputFilePath, int bpp)
        {
            PixelFormat fmt = bpp == 32 ? PixelFormat.Format32bppRgb : PixelFormat.Format24bppRgb;
            using (Bitmap bmp = new Bitmap(width, Math.Abs(height), fmt))
            {
                BitmapData data = bmp.LockBits(
                    new Rectangle(0, 0, width, Math.Abs(height)), ImageLockMode.WriteOnly, fmt);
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
                        CopyMemory(dstRow, src, Math.Min(stride, dstStride));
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

        private static bool SaveYuy2Buffer(IntPtr buffer, int width, int height, int stride, string outputFilePath)
        {
            int absHeight = Math.Abs(height);
            bool bottomUp = height > 0;
            using (Bitmap bmp = new Bitmap(width, absHeight, PixelFormat.Format24bppRgb))
            {
                BitmapData data = bmp.LockBits(
                    new Rectangle(0, 0, width, absHeight), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
                try
                {
                    int dstStride = data.Stride;
                    IntPtr dst = data.Scan0;
                    for (int row = 0; row < absHeight; row++)
                    {
                        int srcOffset = bottomUp ? (absHeight - 1 - row) * stride : row * stride;
                        IntPtr src = IntPtr.Add(buffer, srcOffset);
                        IntPtr dstRow = IntPtr.Add(dst, row * dstStride);
                        Yuy2RowToRgb24(src, dstRow, width);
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

        private static void Yuy2RowToRgb24(IntPtr src, IntPtr dst, int width)
        {
            int pairs = width / 2;
            for (int x = 0; x < pairs; x++)
            {
                int y0 = Marshal.ReadByte(src, x * 4);
                int u = Marshal.ReadByte(src, x * 4 + 1);
                int y1 = Marshal.ReadByte(src, x * 4 + 2);
                int v = Marshal.ReadByte(src, x * 4 + 3);

                int r0, g0, b0, r1, g1, b1;
                YuvToRgb(y0, u, v, out r0, out g0, out b0);
                YuvToRgb(y1, u, v, out r1, out g1, out b1);

                int baseDst = x * 6;
                Marshal.WriteByte(dst, baseDst, (byte)b0);
                Marshal.WriteByte(dst, baseDst + 1, (byte)g0);
                Marshal.WriteByte(dst, baseDst + 2, (byte)r0);
                Marshal.WriteByte(dst, baseDst + 3, (byte)b1);
                Marshal.WriteByte(dst, baseDst + 4, (byte)g1);
                Marshal.WriteByte(dst, baseDst + 5, (byte)r1);
            }
        }

        private static void YuvToRgb(int y, int u, int v, out int r, out int g, out int b)
        {
            int c = y - 16;
            int d = u - 128;
            int e = v - 128;
            r = Clamp((298 * c + 409 * e + 128) >> 8);
            g = Clamp((298 * c - 100 * d - 208 * e + 128) >> 8);
            b = Clamp((298 * c + 516 * d + 128) >> 8);
        }

        private static int Clamp(int v)
        {
            return v < 0 ? 0 : (v > 255 ? 255 : v);
        }

        private static void WriteBytes(IntPtr buffer, int count, string path)
        {
            byte[] bytes = new byte[count];
            Marshal.Copy(buffer, bytes, 0, count);
            System.IO.File.WriteAllBytes(path, bytes);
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
                    if (pins[0] == null) continue;
                    int dir;
                    if (pins[0].QueryDirection(out dir) == 0 && dir == (int)direction)
                    {
                        return pins[0];
                    }
                }
                return null;
            }
            finally
            {
                Release(enumPins);
            }
        }

        private static void Release(object obj)
        {
            if (obj != null && Marshal.IsComObject(obj))
            {
                try { Marshal.ReleaseComObject(obj); } catch { }
            }
        }

        private static string GuidName(Guid g)
        {
            if (g == DsGuid.MediaSubType_MJPG) return "MJPG";
            if (g == DsGuid.MediaSubType_RGB24) return "RGB24";
            if (g == DsGuid.MediaSubType_RGB32) return "RGB32";
            if (g == DsGuid.MediaSubType_YUY2) return "YUY2";
            if (g == DsGuid.MediaSubType_NV12) return "NV12";
            return g.ToString();
        }

        [DllImport("msvcrt.dll", EntryPoint = "memcpy", CallingConvention = CallingConvention.Cdecl, SetLastError = false)]
        private static extern IntPtr CopyMemory(IntPtr dest, IntPtr src, int count);
    }

    internal static class DsGuid
    {
        public static readonly Guid VideoInputDeviceCategory = new Guid("860BB310-5D01-11D0-BD3B-00A0C911CE86");
        public static readonly Guid IID_IBaseFilter = new Guid("56A86895-0AD4-11CE-B03A-0020AF0BA770");
        public static readonly Guid MediaType_Video = new Guid("73646976-0000-0010-8000-00AA00389B71");
        public static readonly Guid MediaSubType_MJPG = new Guid("47504A4D-0000-0010-8000-00AA00389B71");
        public static readonly Guid MediaSubType_RGB24 = new Guid("E436EB7D-524F-11CE-9F53-0020AF0BA770");
        public static readonly Guid MediaSubType_RGB32 = new Guid("E436EB7E-524F-11CE-9F53-0020AF0BA770");
        public static readonly Guid MediaSubType_YUY2 = new Guid("32595559-0000-0010-8000-00AA00389B71");
        public static readonly Guid MediaSubType_NV12 = new Guid("3231564E-0000-0010-8000-00AA00389B71");
    }

    // ---- DirectShow COM interfaces (minimal, hand-written interop) ----

    [ComImport, Guid("E436EBB3-524F-11CE-9F53-0020AF0BA770")]
    internal class FilterGraph { }
    [ComImport, Guid("62BE5D10-60EB-11D0-BD3B-00A0C911CE86")]
    internal class SystemDeviceEnum { }
    [ComImport, Guid("C1F400A0-3F08-11D3-9F0B-006008039E37")]
    internal class SampleGrabber { }
    [ComImport, Guid("C1F400A4-3F08-11D3-9F0B-006008039E37")]
    internal class NullRenderer { }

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
        int BindToObject([In, MarshalAs(UnmanagedType.Interface)] object pbc, [In, MarshalAs(UnmanagedType.Interface)] object pmkToLeft, [In] ref Guid riidResult, [MarshalAs(UnmanagedType.Interface)] out object ppvResult);
    }

    [ComImport, Guid("00000102-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IEnumMoniker
    {
        [PreserveSig]
        int Next(int celt, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] IMoniker[] rgelt, out int pceltFetched);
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
        [PreserveSig] int QueryFilterInfo(out IntPtr pInfo);
        [PreserveSig] int JoinFilterGraph(IntPtr pGraph, [MarshalAs(UnmanagedType.LPWStr)] string pName);
        [PreserveSig] int QueryVendorInfo([MarshalAs(UnmanagedType.LPWStr)] out string pVendorInfo);
    }

    [ComImport, Guid("56A86892-0AD4-11CE-B03A-0020AF0BA770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IEnumPins
    {
        [PreserveSig]
        int Next(int cPins, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] IPin[] ppPins, out int pcFetched);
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
        [PreserveSig] int QueryPinInfo(out IntPtr pInfo);
        [PreserveSig] int QueryDirection(out int pPinDir);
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
    internal struct DsRect { public int Left; public int Top; public int Right; public int Bottom; }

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
