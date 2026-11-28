using System.Runtime.InteropServices;
using Sega.SG1000.Core;

namespace Sega.SG1000.Desktop;

internal sealed class WaveOutput : IDisposable
{
    private const uint InQueue = 0x10;
    private const uint Prepared = 0x02;
    private static readonly int HeaderSize = Marshal.SizeOf<Header>();
    private readonly short[] _samples = new short[512];
    private readonly IntPtr[] _headers = new IntPtr[8];
    private IntPtr _device;
    private int _count;
    private int _slot;

    public WaveOutput()
    {
        var format = new Format
        {
            Tag = 1, Channels = 1, SampleRate = Sn76489a.SampleRate,
            BytesPerSecond = Sn76489a.SampleRate * 2, BlockAlign = 2, BitsPerSample = 16
        };
        if (waveOutOpen(out _device, uint.MaxValue, ref format, IntPtr.Zero, IntPtr.Zero, 0) != 0)
        {
            _device = IntPtr.Zero;
            return;
        }

        for (int i = 0; i < _headers.Length; i++)
        {
            _headers[i] = Marshal.AllocHGlobal(HeaderSize);
            Marshal.StructureToPtr(new Header
            {
                Data = Marshal.AllocHGlobal(_samples.Length * 2),
                Length = (uint)(_samples.Length * 2)
            }, _headers[i], false);
        }
    }

    public void AddSample(short sample)
    {
        if (_device == IntPtr.Zero)
            return;
        _samples[_count++] = sample;
        if (_count < _samples.Length)
            return;
        _count = 0;
        IntPtr pointer = _headers[_slot];
        Header header = Marshal.PtrToStructure<Header>(pointer);
        if ((header.Flags & InQueue) != 0)
            return;
        Marshal.Copy(_samples, 0, header.Data, _samples.Length);
        if ((header.Flags & Prepared) == 0 && waveOutPrepareHeader(_device, pointer, HeaderSize) != 0)
            return;
        if (waveOutWrite(_device, pointer, HeaderSize) == 0)
            _slot = (_slot + 1) % _headers.Length;
    }

    public void Flush()
    {
        if (_device != IntPtr.Zero)
            waveOutReset(_device);
        _count = 0;
        _slot = 0;
    }

    public void Dispose()
    {
        if (_device == IntPtr.Zero)
            return;
        waveOutReset(_device);
        foreach (IntPtr pointer in _headers)
        {
            Header header = Marshal.PtrToStructure<Header>(pointer);
            if ((header.Flags & Prepared) != 0)
                waveOutUnprepareHeader(_device, pointer, HeaderSize);
            Marshal.FreeHGlobal(header.Data);
            Marshal.FreeHGlobal(pointer);
        }

        waveOutClose(_device);
        _device = IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct Format
    {
        public ushort Tag, Channels;
        public uint SampleRate, BytesPerSecond;
        public ushort BlockAlign, BitsPerSample, Extra;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Header
    {
        public IntPtr Data;
        public uint Length, Recorded;
        public UIntPtr User;
        public uint Flags, Loops;
        public IntPtr Next;
        public UIntPtr Reserved;
    }

    [DllImport("winmm.dll")] private static extern uint waveOutOpen(out IntPtr device, uint id, ref Format format, IntPtr callback, IntPtr instance, uint flags);
    [DllImport("winmm.dll")] private static extern uint waveOutPrepareHeader(IntPtr device, IntPtr header, int size);
    [DllImport("winmm.dll")] private static extern uint waveOutUnprepareHeader(IntPtr device, IntPtr header, int size);
    [DllImport("winmm.dll")] private static extern uint waveOutWrite(IntPtr device, IntPtr header, int size);
    [DllImport("winmm.dll")] private static extern uint waveOutReset(IntPtr device);
    [DllImport("winmm.dll")] private static extern uint waveOutClose(IntPtr device);
}
