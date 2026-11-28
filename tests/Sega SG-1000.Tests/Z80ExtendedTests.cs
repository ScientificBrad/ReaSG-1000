using Sega.SG1000.Core.Cpu;

namespace Sega.SG1000.Tests;

public sealed class Z80ExtendedTests
{
    [Fact]
    public void InterruptModes_Im0Im1Im2AndEiDelayAndHalt()
    {
        var (cpu, bus) = Z80Tests.CreateCpu(
            0xED, 0x56,
            0xFB,
            0x00,
            0x76,
            0x00);

        cpu.IntLine = true;
        Assert.Equal(8, cpu.Step());
        Assert.Equal((byte)1, cpu.InterruptMode);

        Assert.Equal(4, cpu.Step());
        Assert.True(cpu.Iff1);
        Assert.True(cpu.Iff2);

        Assert.Equal(4, cpu.Step());
        Assert.Equal((ushort)4, cpu.PC);

        Assert.Equal(13, cpu.Step());
        Assert.Equal((ushort)0x0038, cpu.PC);
        Assert.False(cpu.Iff1);
        Assert.False(cpu.Iff2);

        cpu.PC = 0x0004;
        cpu.IntLine = false;
        Assert.Equal(4, cpu.Step());
        Assert.True(cpu.Halted);

        byte rBeforeHalt = cpu.R;
        Assert.Equal(4, cpu.Step());
        Assert.Equal((byte)((rBeforeHalt + 1) & 0x7F), cpu.R & 0x7F);

        cpu.I = 0xC1;
        cpu.InterruptMode = 2;
        cpu.IntVector = 0x20;
        bus.Write(0xC120, 0x78);
        bus.Write(0xC121, 0x56);
        cpu.Iff1 = true;
        cpu.Iff2 = true;
        cpu.IntLine = true;

        Assert.Equal(19, cpu.Step());
        Assert.False(cpu.Halted);
        Assert.Equal((ushort)0x5678, cpu.PC);

        cpu.InterruptMode = 0;
        cpu.IntVector = 0xD7;
        cpu.Iff1 = true;
        cpu.Iff2 = true;
        Assert.Equal(13, cpu.Step());
        Assert.Equal((ushort)0x0010, cpu.PC);
    }

    [Fact]
    public void Nmi_SavesIff1AndRetnRestoresIt()
    {
        var (cpu, bus) = Z80Tests.CreateCpu();
        bus.Memory[0x0000] = 0x00;
        bus.Memory[0x0066] = 0xED;
        bus.Memory[0x0067] = 0x45;
        cpu.Iff1 = true;
        cpu.Iff2 = true;

        cpu.RequestNmi();
        Assert.Equal(11, cpu.Step());
        Assert.Equal((ushort)0x0066, cpu.PC);
        Assert.False(cpu.Iff1);
        Assert.True(cpu.Iff2);
        Assert.Equal(1, cpu.NmiServicedCount);

        Assert.Equal(14, cpu.Step());
        Assert.Equal((ushort)0x0000, cpu.PC);
        Assert.True(cpu.Iff1);
        Assert.True(cpu.Iff2);
    }

    [Fact]
    public void RefreshRegister_PreservesBit7AndLdARSetsParityFromIff2()
    {
        var (cpu, _) = Z80Tests.CreateCpu(
            0x3E, 0xFE,
            0xED, 0x4F,
            0x00,
            0x00,
            0xFB,
            0xED, 0x5F);

        Assert.Equal(7, cpu.Step());
        Assert.Equal(9, cpu.Step());
        Assert.Equal((byte)0xFE, cpu.R);

        Assert.Equal(4, cpu.Step());
        Assert.Equal((byte)0xFF, cpu.R);

        Assert.Equal(4, cpu.Step());
        Assert.Equal((byte)0x80, cpu.R);

        Assert.Equal(4, cpu.Step());
        Assert.Equal(9, cpu.Step());
        Assert.Equal((byte)0x83, cpu.A);
        Assert.NotEqual(0, cpu.F & 0x04);
    }

    [Fact]
    public void Alu16Bit_AdcAndSbcHl_SetOverflowZeroCarryAndHalfCarry()
    {
        var (cpu, _) = Z80Tests.CreateCpu(0xED, 0x4A, 0xED, 0x52);

        cpu.HL = 0x7FFF;
        cpu.BC = 0x0001;
        cpu.F = 0x00;
        Assert.Equal(15, cpu.Step());
        Assert.Equal((ushort)0x8000, cpu.HL);
        Assert.NotEqual(0, cpu.F & 0x80);
        Assert.NotEqual(0, cpu.F & 0x10);
        Assert.NotEqual(0, cpu.F & 0x04);
        Assert.Equal(0, cpu.F & 0x01);

        cpu.DE = 0x8000;
        cpu.F = 0x00;
        Assert.Equal(15, cpu.Step());
        Assert.Equal((ushort)0x0000, cpu.HL);
        Assert.NotEqual(0, cpu.F & 0x40);
        Assert.NotEqual(0, cpu.F & 0x02);
        Assert.Equal(0, cpu.F & 0x01);
    }

    [Fact]
    public void BlockOperations_LdirCpirAndInOutBlock()
    {
        var (cpu, bus) = Z80Tests.CreateCpu(
            0xED, 0xB0,
            0xED, 0xB1,
            0xED, 0xB2,
            0xED, 0xB3);

        bus.Write(0xC000, 0x11);
        bus.Write(0xC001, 0x22);
        bus.Write(0xC002, 0x33);
        cpu.HL = 0xC000;
        cpu.DE = 0xC100;
        cpu.BC = 3;

        Assert.Equal(21, cpu.Step());
        Assert.Equal(21, cpu.Step());
        Assert.Equal(16, cpu.Step());
        Assert.Equal((byte)0x11, bus.Read(0xC100));
        Assert.Equal((byte)0x22, bus.Read(0xC101));
        Assert.Equal((byte)0x33, bus.Read(0xC102));
        Assert.Equal((ushort)0, cpu.BC);

        cpu.HL = 0xC100;
        cpu.BC = 3;
        cpu.A = 0x22;
        Assert.Equal(21, cpu.Step());
        Assert.Equal(16, cpu.Step());
        Assert.NotEqual(0, cpu.F & 0x40);
        Assert.Equal((ushort)1, cpu.BC);

        bus.Inputs[0x7E] = 0xAB;
        cpu.HL = 0xC200;
        cpu.B = 2;
        cpu.C = 0x7E;
        Assert.Equal(21, cpu.Step());
        Assert.Equal(16, cpu.Step());
        Assert.Equal((byte)0xAB, bus.Read(0xC200));
        Assert.Equal((byte)0xAB, bus.Read(0xC201));

        cpu.HL = 0xC200;
        cpu.B = 2;
        cpu.C = 0xBE;
        Assert.Equal(21, cpu.Step());
        Assert.Equal(16, cpu.Step());
        Assert.Equal(2, bus.Outputs.Count);
        Assert.Equal(((byte)0xBE, (byte)0xAB), bus.Outputs[0]);
    }

    [Fact]
    public void RotatesShiftsRrdRldAndExchanges()
    {
        var (cpu, bus) = Z80Tests.CreateCpu(
            0xED, 0x67,
            0xED, 0x6F,
            0xCB, 0x30,
            0x08,
            0xD9,
            0xE3);

        cpu.A = 0x12;
        cpu.HL = 0xC000;
        bus.Write(0xC000, 0x34);

        Assert.Equal(18, cpu.Step());
        Assert.Equal((byte)0x14, cpu.A);
        Assert.Equal((byte)0x23, bus.Read(0xC000));

        Assert.Equal(18, cpu.Step());
        Assert.Equal((byte)0x12, cpu.A);
        Assert.Equal((byte)0x34, bus.Read(0xC000));

        cpu.B = 0x80;
        Assert.Equal(8, cpu.Step());
        Assert.Equal((byte)0x01, cpu.B);
        Assert.NotEqual(0, cpu.F & 0x01);

        cpu.AF = 0x1234;
        cpu.AFShadow = 0x5678;
        Assert.Equal(4, cpu.Step());
        Assert.Equal((ushort)0x5678, cpu.AF);
        Assert.Equal((ushort)0x1234, cpu.AFShadow);

        cpu.BC = 0x1111;
        cpu.BCShadow = 0x2222;
        Assert.Equal(4, cpu.Step());
        Assert.Equal((ushort)0x2222, cpu.BC);

        cpu.HL = 0xAAAA;
        bus.Write(cpu.SP, 0x34);
        bus.Write((ushort)(cpu.SP + 1), 0x12);
        Assert.Equal(19, cpu.Step());
        Assert.Equal((ushort)0x1234, cpu.HL);
        Assert.Equal((byte)0xAA, bus.Read(cpu.SP));
        Assert.Equal((byte)0xAA, bus.Read((ushort)(cpu.SP + 1)));
    }

    [Fact]
    public void Disassembler_DecodesBaseCbEdAndIndexedInstructions()
    {
        var (_, bus) = Z80Tests.CreateCpu(
            0x31, 0xB9, 0x73,
            0xCB, 0x67,
            0xED, 0xB0,
            0xDD, 0xCB, 0x02, 0x46);

        var d1 = Z80Disassembler.Disassemble(bus.Read, 0x0000);
        Assert.Equal(("LD SP, $73B9", 3), d1);

        var d2 = Z80Disassembler.Disassemble(bus.Read, 0x0003);
        Assert.Equal(("BIT 4, A", 2), d2);

        var d3 = Z80Disassembler.Disassemble(bus.Read, 0x0005);
        Assert.Equal(("LDIR", 2), d3);

        var d4 = Z80Disassembler.Disassemble(bus.Read, 0x0007);
        Assert.Equal(("BIT 0, (IX+$02)", 4), d4);
    }
}
