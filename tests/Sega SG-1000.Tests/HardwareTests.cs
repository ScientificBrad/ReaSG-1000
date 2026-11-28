using Sega.SG1000.Core;

namespace Sega.SG1000.Tests;

public sealed class HardwareTests
{
    [Fact]
    public void RamRepeatsEveryKilobyteAcrossAllSixteenWindows()
    {
        var bus = new Sg1000([0]).Bus;
        bus.Write(0xFEEF, 0x73);
        for (int region = 0; region < 16; region++)
            Assert.Equal(0x73, bus.Read((ushort)(0xC2EF + region * 1024)));
        Assert.Equal(0, bus.Read(0xC2EE));
    }

    [Fact]
    public void CartridgeStartsAtZeroAndKeepsDistinct48KiBBanks()
    {
        byte[] image = new byte[0xC000];
        image[0] = 1;
        image[0x4000] = 2;
        image[0x8000] = 3;
        image[0xBFFF] = 4;
        var machine = new Sg1000(image);
        machine.Bus.Write(0, 99);
        Assert.Equal(0, machine.Cpu.PC);
        Assert.Equal(1, machine.Bus.Read(0));
        Assert.Equal(2, machine.Bus.Read(0x4000));
        Assert.Equal(3, machine.Bus.Read(0x8000));
        Assert.Equal(4, machine.Bus.Read(0xBFFF));
        Assert.Throws<InvalidDataException>(() => new Sg1000(new byte[0xC001]));
        Assert.Throws<InvalidDataException>(() => new Sg1000([]));
    }

    [Fact]
    public void ShortPowerOfTwoRomMirrorsThroughCartridgeWindow()
    {
        byte[] image = new byte[8192];
        image[0x123] = 0xAB;
        Assert.Equal(0xAB, new Sg1000(image).Bus.Read(0xA123));
    }

    [Fact]
    public void BothControllersAreActiveLowAcrossAllAliases()
    {
        var bus = new Sg1000([0]).Bus;
        bus.PlayerOne = 0b100101;
        bus.PlayerTwo = 0b100110;
        for (int port = 0xC0; port <= 0xFF; port++)
            Assert.Equal((port & 1) == 0 ? 0x5A : 0xF6, bus.In((ushort)(0x2300 | port)));
        Assert.Equal(0xFF, bus.In(0x20));
    }

    [Fact]
    public void VdpPortsMirrorAndReadAheadWrapsAt16KiB()
    {
        var bus = new Sg1000([0]).Bus;
        bus.Out(0x019F, 0xFF);
        bus.Out(0xABBF, 0x7F);
        bus.Out(0x88, 0x31);
        bus.Out(0xBE, 0x64);
        bus.Out(0x81, 0xFF);
        bus.Out(0x83, 0x3F);
        Assert.Equal(0x31, bus.In(0x9E));
        Assert.Equal(0x64, bus.In(0xBE));
    }

    [Fact]
    public void ReadingStatusOrAccessingDataCancelsHalfWrittenControlCommand()
    {
        var vdp = new Tms9928a();
        vdp.WriteControl(0x40);
        vdp.ReadStatus();
        vdp.WriteControl(0x85);
        vdp.WriteControl(0x87);
        Assert.Equal(0x85, vdp.Registers[7]);
        vdp.WriteControl(0x31);
        vdp.WriteData(0xFF);
        vdp.WriteControl(0xF1);
        vdp.WriteControl(0x87);
        Assert.Equal(0xF1, vdp.Registers[7]);
    }

    [Fact]
    public void VblankUsesMaskableInterruptAndStatusReadAcknowledgesIt()
    {
        var machine = new Sg1000([0]);
        machine.RunFrame();
        Assert.False(machine.Cpu.IntLine);
        SetRegister(machine.Vdp, 1, 0x20);
        Assert.True(machine.Cpu.IntLine);
        Assert.False(machine.Cpu.NmiPending);
        machine.Cpu.Iff1 = true;
        machine.Cpu.InterruptMode = 1;
        machine.Step();
        Assert.Equal(0x38, machine.Cpu.PC);
        Assert.Equal(1, machine.Cpu.IrqServicedCount);
        Assert.True(machine.Cpu.IntLine);
        Assert.Equal(0x80, machine.Bus.In(0xBF) & 0x80);
        Assert.False(machine.Cpu.IntLine);
        Assert.Equal(0, machine.Bus.In(0x81) & 0x80);
    }

    [Fact]
    public void PauseTriggersOneNmiPerPressEvenWhenInterruptsAreDisabled()
    {
        var machine = new Sg1000([0]);
        machine.SetPause(true);
        machine.Step();
        Assert.Equal(0x66, machine.Cpu.PC);
        machine.SetPause(true);
        machine.Step();
        Assert.Equal(1, machine.Cpu.NmiServicedCount);
        machine.SetPause(false);
        machine.SetPause(true);
        machine.Step();
        Assert.Equal(2, machine.Cpu.NmiServicedCount);
        Assert.False(machine.Cpu.IntLine);
    }

    [Fact]
    public void SpriteFlagsRecordCollisionAndFirstOverflowWithFourSpritePriority()
    {
        var vdp = new Tms9928a();
        SetRegister(vdp, 1, 0x40);
        SetRegister(vdp, 5, 0x20);
        SetRegister(vdp, 6, 1);
        WriteVram(vdp, 0x800, [0x80]);
        WriteVram(vdp, 0x1000, [255, 5, 0, 2, 255, 5, 0, 3, 255, 8, 0, 4,
            255, 9, 0, 5, 255, 10, 0, 6, 208]);
        vdp.Advance(41 * Tms9928a.CyclesPerLine);
        Assert.Equal(2, vdp.Pixels[5]);
        Assert.Equal(0, vdp.Pixels[10]);
        Assert.Equal(0x64, vdp.ReadStatus());
        Assert.Equal(0, vdp.ReadStatus() & 0x60);
    }

    [Fact]
    public void PsgAliasesLatchToneAndAttenuationAndClockSignedSamples()
    {
        var machine = new Sg1000([0]);
        machine.Bus.Out(0x40, 0x84);
        machine.Bus.Out(0xAB7F, 0x06);
        machine.Bus.Out(0x73, 0x90);
        Assert.Equal(100, machine.Sound.Periods[0]);
        Assert.Equal(0, machine.Sound.Volumes[0]);
        var samples = new List<short>();
        machine.Sound.Sample += samples.Add;
        machine.Sound.Advance(20_000);
        Assert.Equal(246, samples.Count);
        Assert.Contains((short)4096, samples);
        Assert.Contains((short)-4096, samples);
        machine.Bus.Out(0x41, 0x9F);
        samples.Clear();
        machine.Sound.Advance(5_000);
        Assert.All(samples, value => Assert.Equal(0, value));
    }

    [Fact]
    public void NoiseRegisterWritesProduceAnIndependentSignal()
    {
        var machine = new Sg1000([0]);
        machine.Bus.Out(0x7E, 0xE4);
        machine.Bus.Out(0x5F, 0xF0);
        var samples = new List<short>();
        machine.Sound.Sample += samples.Add;
        machine.Sound.Advance(100_000);
        Assert.Contains((short)4096, samples);
        Assert.Contains((short)-4096, samples);
    }

    private static void SetRegister(Tms9928a vdp, int register, byte value)
    {
        vdp.WriteControl(value);
        vdp.WriteControl((byte)(0x80 | register));
    }

    private static void WriteVram(Tms9928a vdp, int address, byte[] bytes)
    {
        vdp.WriteControl((byte)address);
        vdp.WriteControl((byte)(0x40 | (address >> 8)));
        foreach (byte value in bytes)
            vdp.WriteData(value);
    }
}
