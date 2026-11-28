using Sega.SG1000.Core.Cpu;
using Sega.SG1000.Core.Memory;

namespace Sega.SG1000.Core;

public sealed class Sg1000
{
    public const int Clock = 3_579_545;
    public Z80 Cpu { get; }
    public Tms9928a Vdp { get; } = new();
    public Sn76489a Sound { get; } = new();
    public SgBus Bus { get; }
    private bool _pause;

    public Sg1000(byte[] image)
    {
        Bus = new SgBus(image, Vdp, Sound);
        Cpu = new Z80(Bus);
        Vdp.InterruptChanged += level => Cpu.IntLine = level;
        Vdp.Reset();
        Sound.Reset();
    }

    public void SetPause(bool pressed)
    {
        if (pressed && !_pause)
            Cpu.RequestNmi();
        _pause = pressed;
    }

    public void Step()
    {
        int cycles = Cpu.Step();
        Sound.Advance(cycles);
        Vdp.Advance(cycles);
    }

    public void RunFrame()
    {
        long frame = Vdp.Frames;
        while (Vdp.Frames == frame)
            Step();
    }
}
