using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace DynamicIsland
{
    public class SpectrumAnalyzer
    {
        private const int FFT_SIZE = 512;
        private const int NUM_BANDS = 10;

        private static readonly Guid CLSID_MMDeviceEnumerator = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
        private static readonly Guid IID_IAudioClient = new Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2");
        private static readonly Guid IID_IAudioCaptureClient = new Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317");

        private readonly double[] _ring = new double[FFT_SIZE];
        private int _ringPos = 0;
        private readonly double[] _hann = new double[FFT_SIZE];
        private readonly double[] _re = new double[FFT_SIZE];
        private readonly double[] _im = new double[FFT_SIZE];

        private readonly double[] _bands = new double[NUM_BANDS];
        private readonly object _lock = new object();
        private bool _running = true;
        private int _sampleRate = 48000;
        private int _channels = 2;
        private int _bitsPerSample = 32;
        private bool _isFloat = true;

        public SpectrumAnalyzer()
        {
            for (int i = 0; i < FFT_SIZE; i++)
                _hann[i] = 0.5 * (1.0 - Math.Cos(2.0 * Math.PI * i / (FFT_SIZE - 1)));

            var t = new Thread(CaptureLoop) { IsBackground = true };
            t.Start();
        }

        public void Stop() { _running = false; }

        public double[] GetBands()
        {
            var copy = new double[NUM_BANDS];
            lock (_lock)
            {
                Array.Copy(_bands, copy, NUM_BANDS);
            }
            return copy;
        }

        private void CaptureLoop()
        {
            while (_running)
            {
                IAudioClient client = null;
                IAudioCaptureClient capture = null;
                IntPtr fmtPtr = IntPtr.Zero;

                try
                {
                    Type enumType = Type.GetTypeFromCLSID(CLSID_MMDeviceEnumerator);
                    var enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(enumType);
                    IMMDevice device;
                    if (enumerator.GetDefaultAudioEndpoint(0, 1, out device) != 0 || device == null)
                    {
                        Thread.Sleep(1500);
                        continue;
                    }

                    object clientObj;
                    Guid gClient = IID_IAudioClient;
                    if (device.Activate(ref gClient, 1, IntPtr.Zero, out clientObj) != 0)
                    {
                        Thread.Sleep(1500);
                        continue;
                    }
                    client = (IAudioClient)clientObj;

                    if (client.GetMixFormat(out fmtPtr) != 0 || fmtPtr == IntPtr.Zero)
                    {
                        Thread.Sleep(1500);
                        continue;
                    }

                    ParseWaveFormat(fmtPtr);

                    // AUDCLNT_SHAREMODE_SHARED = 0, AUDCLNT_STREAMFLAGS_LOOPBACK = 0x00020000
                    Guid sessionGuid = Guid.Empty;
                    int hr = client.Initialize(0, 0x00020000, 400000, 0, fmtPtr, ref sessionGuid);
                    Marshal.FreeCoTaskMem(fmtPtr);
                    fmtPtr = IntPtr.Zero;
                    if (hr != 0)
                    {
                        Thread.Sleep(1500);
                        continue;
                    }

                    object capObj;
                    Guid gCap = IID_IAudioCaptureClient;
                    if (client.GetService(ref gCap, out capObj) != 0)
                    {
                        Thread.Sleep(1500);
                        continue;
                    }
                    capture = (IAudioCaptureClient)capObj;

                    client.Start();
                    int silentTicks = 0;

                    while (_running)
                    {
                        uint packetLen = 0;
                        if (capture.GetNextPacketSize(out packetLen) != 0) break;

                        bool gotAudio = false;
                        while (packetLen > 0 && _running)
                        {
                            IntPtr dataPtr;
                            uint frames;
                            uint flags;
                            ulong devPos, qpcPos;
                            if (capture.GetBuffer(out dataPtr, out frames, out flags, out devPos, out qpcPos) != 0)
                                break;

                            bool isSilent = (flags & 0x2) != 0; // AUDCLNT_BUFFERFLAGS_SILENT
                            if (!isSilent && dataPtr != IntPtr.Zero && frames > 0)
                            {
                                IngestFrames(dataPtr, (int)frames);
                                gotAudio = true;
                            }
                            capture.ReleaseBuffer(frames);
                            if (capture.GetNextPacketSize(out packetLen) != 0) break;
                        }

                        if (gotAudio)
                        {
                            silentTicks = 0;
                            ComputeFftBands();
                        }
                        else
                        {
                            silentTicks++;
                            if (silentTicks > 2) DecayToZero();
                        }

                        Thread.Sleep(16);
                    }
                }
                catch
                {
                    DecayToZero();
                    Thread.Sleep(1200);
                }
                finally
                {
                    if (fmtPtr != IntPtr.Zero) Marshal.FreeCoTaskMem(fmtPtr);
                    try { if (client != null) client.Stop(); } catch { }
                }
            }
        }

        private void ParseWaveFormat(IntPtr ptr)
        {
            short formatTag = Marshal.ReadInt16(ptr, 0);
            short channels = Marshal.ReadInt16(ptr, 2);
            int sampleRate = Marshal.ReadInt32(ptr, 4);
            short bits = Marshal.ReadInt16(ptr, 14);

            _channels = Math.Max(1, (int)channels);
            _sampleRate = Math.Max(8000, sampleRate);
            _bitsPerSample = bits;
            // WAVE_FORMAT_IEEE_FLOAT = 3, WAVE_FORMAT_EXTENSIBLE = -2 (0xFFFE)
            if (formatTag == 3) _isFloat = true;
            else if (formatTag == -2)
            {
                // SubFormat GUID starts at offset 24; first int is 3 for IEEE_FLOAT, 1 for PCM
                int subData1 = Marshal.ReadInt32(ptr, 24);
                _isFloat = (subData1 == 3);
            }
            else _isFloat = false;
        }

        private void IngestFrames(IntPtr dataPtr, int frames)
        {
            int bytesPerSample = _bitsPerSample / 8;
            int stride = bytesPerSample * _channels;
            byte[] buf = new byte[frames * stride];
            Marshal.Copy(dataPtr, buf, 0, buf.Length);

            for (int f = 0; f < frames; f++)
            {
                double mono = 0.0;
                int baseOff = f * stride;
                for (int c = 0; c < _channels; c++)
                {
                    int off = baseOff + c * bytesPerSample;
                    if (_isFloat && bytesPerSample == 4)
                        mono += BitConverter.ToSingle(buf, off);
                    else if (!_isFloat && bytesPerSample == 2)
                        mono += BitConverter.ToInt16(buf, off) / 32768.0;
                }
                mono /= _channels;
                _ring[_ringPos] = mono;
                _ringPos = (_ringPos + 1) % FFT_SIZE;
            }
        }

        private void DecayToZero()
        {
            lock (_lock)
            {
                for (int i = 0; i < NUM_BANDS; i++)
                {
                    _bands[i] *= 0.80;
                    if (_bands[i] < 0.005) _bands[i] = 0.0;
                }
            }
        }

        private void ComputeFftBands()
        {
            for (int i = 0; i < FFT_SIZE; i++)
            {
                int idx = (_ringPos + i) % FFT_SIZE;
                _re[i] = _ring[idx] * _hann[i];
                _im[i] = 0.0;
            }

            FftRadix2(_re, _im);

            // Logarithmic frequency bands from 40 Hz to 12000 Hz
            double[] freqEdges = { 40, 80, 140, 240, 420, 750, 1350, 2400, 4400, 7800, 13000 };
            double binHz = (double)_sampleRate / FFT_SIZE;

            lock (_lock)
            {
                for (int b = 0; b < NUM_BANDS; b++)
                {
                    int kStart = Math.Max(1, (int)Math.Floor(freqEdges[b] / binHz));
                    int kEnd = Math.Min(FFT_SIZE / 2 - 1, Math.Max(kStart, (int)Math.Ceiling(freqEdges[b + 1] / binHz)));

                    double maxMag = 0.0;
                    for (int k = kStart; k <= kEnd; k++)
                    {
                        double mag = Math.Sqrt(_re[k] * _re[k] + _im[k] * _im[k]) / (FFT_SIZE * 0.25);
                        if (mag > maxMag) maxMag = mag;
                    }

                    // Slight treble boost so hi-hats/vocals are visually balanced with bass
                    double weight = 1.0 + b * 0.18;
                    double norm = Math.Min(1.0, Math.Pow(maxMag * weight * 2.4, 0.62));
                    double alpha = norm > _bands[b] ? 0.68 : 0.22;
                    _bands[b] = _bands[b] + (norm - _bands[b]) * alpha;
                }
            }
        }

        private static void FftRadix2(double[] re, double[] im)
        {
            int n = re.Length;
            int j = 0;
            for (int i = 0; i < n; i++)
            {
                if (i < j)
                {
                    double tr = re[i]; re[i] = re[j]; re[j] = tr;
                    double ti = im[i]; im[i] = im[j]; im[j] = ti;
                }
                int m = n >> 1;
                while (m >= 1 && j >= m) { j -= m; m >>= 1; }
                j += m;
            }

            for (int s = 2; s <= n; s <<= 1)
            {
                int half = s >> 1;
                double theta = -2.0 * Math.PI / s;
                double wStepRe = Math.Cos(theta);
                double wStepIm = Math.Sin(theta);

                for (int k = 0; k < n; k += s)
                {
                    double wRe = 1.0, wIm = 0.0;
                    for (int m = 0; m < half; m++)
                    {
                        int i1 = k + m;
                        int i2 = i1 + half;
                        double tRe = wRe * re[i2] - wIm * im[i2];
                        double tIm = wRe * im[i2] + wIm * re[i2];
                        re[i2] = re[i1] - tRe;
                        im[i2] = im[i1] - tIm;
                        re[i1] += tRe;
                        im[i1] += tIm;

                        double nwRe = wRe * wStepRe - wIm * wStepIm;
                        wIm = wRe * wStepIm + wIm * wStepRe;
                        wRe = nwRe;
                    }
                }
            }
        }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IntPtr ppDevices);
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        }

        [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioClient
        {
            int Initialize(int ShareMode, int StreamFlags, long hnsBufferDuration, long hnsPeriodicity, IntPtr pFormat, [In] ref Guid AudioSessionGuid);
            int GetBufferSize(out uint pNumBufferFrames);
            int GetStreamLatency(out long phnsLatency);
            int GetCurrentPadding(out uint pNumPaddingFrames);
            int IsFormatSupported(int ShareMode, IntPtr pFormat, out IntPtr ppClosestMatch);
            int GetMixFormat(out IntPtr ppDeviceFormat);
            int GetDevicePeriod(out long phnsDefaultDevicePeriod, out long phnsMinimumDevicePeriod);
            int Start();
            int Stop();
            int Reset();
            int SetEventHandle(IntPtr eventHandle);
            int GetService([In] ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
        }

        [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioCaptureClient
        {
            int GetBuffer(out IntPtr ppData, out uint pNumFramesToRead, out uint pdwFlags, out ulong pu64DevicePosition, out ulong pu64QPCPosition);
            int ReleaseBuffer(uint NumFramesRead);
            int GetNextPacketSize(out uint pNumFramesInNextPacket);
        }
    }
}
