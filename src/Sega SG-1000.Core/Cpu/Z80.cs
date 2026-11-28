using Sega.SG1000.Core.Memory;

namespace Sega.SG1000.Core.Cpu;

/// <summary>
/// Validated REA Zilog Z80A microprocessor implementation (3.579545 MHz in ColecoVision).
/// Supports full documented and undocumented instruction sets, IX/IY/IXH/IXL/IYH/IYL,
/// CB/ED/DD/FD/DDCB/FDCB prefixes, alternate register banks, IM 0/1/2, edge-latched NMI,
/// refresh register R, MEMPTR (WZ), Q flag latch, and cycle-accurate T-state returns.
/// </summary>
public sealed partial class Z80
{
    public const byte FlagS = 0x80;
    public const byte FlagZ = 0x40;
    public const byte FlagY = 0x20;
    public const byte FlagH = 0x10;
    public const byte FlagX = 0x08;
    public const byte FlagPV = 0x04;
    public const byte FlagN = 0x02;
    public const byte FlagC = 0x01;

    private static readonly byte[] SzxyTable = BuildSzxyTable();
    private static readonly byte[] SzxyParityTable = BuildSzxyParityTable();

    private readonly IZ80Bus _bus;
    private bool _eiDelay;
    private byte _q;
    private bool _flagsModifiedInStep;

    public Z80(IZ80Bus bus)
    {
        _bus = bus;
        Reset();
    }

    public byte A { get; set; }
    public byte F { get; set; }
    public byte B { get; set; }
    public byte C { get; set; }
    public byte D { get; set; }
    public byte E { get; set; }
    public byte H { get; set; }
    public byte L { get; set; }

    public ushort AF
    {
        get => (ushort)((A << 8) | F);
        set { A = (byte)(value >> 8); F = (byte)value; }
    }

    public ushort BC
    {
        get => (ushort)((B << 8) | C);
        set { B = (byte)(value >> 8); C = (byte)value; }
    }

    public ushort DE
    {
        get => (ushort)((D << 8) | E);
        set { D = (byte)(value >> 8); E = (byte)value; }
    }

    public ushort HL
    {
        get => (ushort)((H << 8) | L);
        set { H = (byte)(value >> 8); L = (byte)value; }
    }

    public ushort AFShadow { get; set; }
    public ushort BCShadow { get; set; }
    public ushort DEShadow { get; set; }
    public ushort HLShadow { get; set; }

    public ushort IX { get; set; }
    public ushort IY { get; set; }
    public ushort SP { get; set; }
    public ushort PC { get; set; }
    public ushort WZ { get; set; }

    public byte I { get; set; }
    public byte R { get; set; }
    public bool Iff1 { get; set; }
    public bool Iff2 { get; set; }
    public byte InterruptMode { get; set; }
    public bool Halted { get; set; }
    public bool IntLine { get; set; }
    public byte IntVector { get; set; } = 0xFF;
    public bool NmiPending { get; set; }

    public long TotalInstructions { get; set; }
    public long TotalCycles { get; set; }
    public int NmiServicedCount { get; set; }
    public int IrqServicedCount { get; set; }

    private void SetFlags(byte flags)
    {
        F = flags;
        _flagsModifiedInStep = true;
    }

    public void Reset()
    {
        AF = 0xFFFF;
        BC = 0xFFFF;
        DE = 0xFFFF;
        HL = 0xFFFF;
        AFShadow = 0xFFFF;
        BCShadow = 0xFFFF;
        DEShadow = 0xFFFF;
        HLShadow = 0xFFFF;
        IX = 0xFFFF;
        IY = 0xFFFF;
        SP = 0xFFFF;
        PC = 0x0000;
        WZ = 0x0000;
        I = 0x00;
        R = 0x00;
        Iff1 = false;
        Iff2 = false;
        InterruptMode = 0;
        Halted = false;
        IntLine = false;
        IntVector = 0xFF;
        NmiPending = false;
        _eiDelay = false;
        _q = 0;
        _flagsModifiedInStep = false;
        TotalInstructions = 0;
        TotalCycles = 0;
        NmiServicedCount = 0;
        IrqServicedCount = 0;
    }

    public void RequestNmi()
    {
        NmiPending = true;
    }

    public int Step()
    {
        if (NmiPending)
        {
            NmiPending = false;
            Halted = false;
            Iff2 = Iff1;
            Iff1 = false;
            _eiDelay = false;
            _q = 0;
            IncrementR();
            Push(PC);
            PC = 0x0066;
            WZ = PC;
            NmiServicedCount++;
            TotalCycles += 11;
            return 11;
        }

        if (_eiDelay)
        {
            _eiDelay = false;
        }
        else if (IntLine && Iff1)
        {
            int irqCycles = AcceptMaskableInterrupt();
            _q = 0;
            IrqServicedCount++;
            TotalCycles += irqCycles;
            return irqCycles;
        }

        if (Halted)
        {
            IncrementR();
            _q = 0;
            TotalCycles += 4;
            return 4;
        }

        _flagsModifiedInStep = false;
        byte opcode = FetchOpcode();
        int cycles = ExecuteMain(opcode);
        _q = _flagsModifiedInStep ? F : (byte)0;
        TotalInstructions++;
        TotalCycles += cycles;
        return cycles;
    }

    private int AcceptMaskableInterrupt()
    {
        Halted = false;
        Iff1 = false;
        Iff2 = false;
        IncrementR();

        switch (InterruptMode)
        {
            case 0:
                return ExecuteIm0(IntVector);
            case 2:
                Push(PC);
                ushort vectorAddr = (ushort)((I << 8) | IntVector);
                PC = ReadWord(vectorAddr);
                WZ = PC;
                return 19;
            default:
                Push(PC);
                PC = 0x0038;
                WZ = PC;
                return 13;
        }
    }

    private int ExecuteIm0(byte op)
    {
        if ((op & 0xC7) == 0xC7)
        {
            Push(PC);
            PC = (ushort)(op & 0x38);
            WZ = PC;
            return 13;
        }

        return ExecuteMain(op) + 2;
    }
}
