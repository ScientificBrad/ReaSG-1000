using System;

namespace Sega.SG1000.Core.Cpu;

/// <summary>
/// Full algorithmic Z80 instruction disassembler supporting unprefixed, CB, ED, DD, FD, DDCB, and FDCB opcodes.
/// </summary>
public static class Z80Disassembler
{
    private static readonly string[] Reg8 = { "B", "C", "D", "E", "H", "L", "(HL)", "A" };
    private static readonly string[] Rp = { "BC", "DE", "HL", "SP" };
    private static readonly string[] RpAf = { "BC", "DE", "HL", "AF" };
    private static readonly string[] Cc = { "NZ", "Z", "NC", "C", "PO", "PE", "P", "M" };
    private static readonly string[] Alu = { "ADD A, ", "ADC A, ", "SUB ", "SBC A, ", "AND ", "XOR ", "OR ", "CP " };
    private static readonly string[] Rot = { "RLC", "RRC", "RL", "RR", "SLA", "SRA", "SLL", "SRL" };

    public static (string Mnemonic, int Length) Disassemble(Func<ushort, byte> readByte, ushort address)
    {
        byte op = readByte(address);

        if (op == 0xCB)
        {
            byte cb = readByte((ushort)(address + 1));
            return (DisassembleCb(cb), 2);
        }

        if (op == 0xED)
        {
            return DisassembleEd(readByte, address);
        }

        if (op == 0xDD || op == 0xFD)
        {
            return DisassembleIndex(readByte, address, op == 0xFD);
        }

        return DisassembleBase(readByte, address, op);
    }

    private static string DisassembleCb(byte op)
    {
        int x = op >> 6;
        int y = (op >> 3) & 7;
        int z = op & 7;
        return x switch
        {
            0 => $"{Rot[y]} {Reg8[z]}",
            1 => $"BIT {y}, {Reg8[z]}",
            2 => $"RES {y}, {Reg8[z]}",
            _ => $"SET {y}, {Reg8[z]}"
        };
    }

    private static (string, int) DisassembleEd(Func<ushort, byte> readByte, ushort address)
    {
        byte op = readByte((ushort)(address + 1));
        int x = op >> 6;
        int y = (op >> 3) & 7;
        int z = op & 7;
        int p = y >> 1;
        int q = y & 1;

        if (x == 1)
        {
            switch (z)
            {
                case 0: return (y == 6 ? "IN (C)" : $"IN {Reg8[y]}, (C)", 2);
                case 1: return (y == 6 ? "OUT (C), 0" : $"OUT (C), {Reg8[y]}", 2);
                case 2: return (q == 0 ? $"SBC HL, {Rp[p]}" : $"ADC HL, {Rp[p]}", 2);
                case 3:
                {
                    ushort nn = ReadWord(readByte, (ushort)(address + 2));
                    return (q == 0 ? $"LD (${nn:X4}), {Rp[p]}" : $"LD {Rp[p]}, (${nn:X4})", 4);
                }
                case 4: return ("NEG", 2);
                case 5: return (y == 1 ? "RETI" : "RETN", 2);
                case 6:
                    return ((y & 3) switch { 2 => "IM 1", 3 => "IM 2", _ => "IM 0" }, 2);
                case 7:
                    return (y switch
                    {
                        0 => "LD I, A",
                        1 => "LD R, A",
                        2 => "LD A, I",
                        3 => "LD A, R",
                        4 => "RRD",
                        5 => "RLD",
                        _ => "NOP*"
                    }, 2);
            }
        }
        else if (x == 2 && z <= 3 && y >= 4)
        {
            string[,] blk =
            {
                { "LDI", "CPI", "INI", "OUTI" },
                { "LDD", "CPD", "IND", "OUTD" },
                { "LDIR", "CPIR", "INIR", "OTIR" },
                { "LDDR", "CPDR", "INDR", "OTDR" }
            };
            return (blk[y - 4, z], 2);
        }

        return ($"DB $ED, ${op:X2}", 2);
    }

    private static (string, int) DisassembleIndex(Func<ushort, byte> readByte, ushort address, bool isIy)
    {
        string ix = isIy ? "IY" : "IX";
        byte op = readByte((ushort)(address + 1));

        if (op == 0xCB)
        {
            sbyte d = (sbyte)readByte((ushort)(address + 2));
            byte cb = readByte((ushort)(address + 3));
            string disp = FormatDisp(ix, d);
            int x = cb >> 6;
            int y = (cb >> 3) & 7;
            int z = cb & 7;
            string core = x switch
            {
                0 => $"{Rot[y]} {disp}",
                1 => $"BIT {y}, {disp}",
                2 => $"RES {y}, {disp}",
                _ => $"SET {y}, {disp}"
            };
            if (x != 1 && z != 6)
            {
                core += $", {Reg8[z]}";
            }
            return (core, 4);
        }

        int bx = op >> 6;
        int by = (op >> 3) & 7;
        int bz = op & 7;

        if (bx == 1 && op != 0x76)
        {
            if (by == 6)
            {
                sbyte d = (sbyte)readByte((ushort)(address + 2));
                return ($"LD {FormatDisp(ix, d)}, {Reg8[bz]}", 3);
            }
            if (bz == 6)
            {
                sbyte d = (sbyte)readByte((ushort)(address + 2));
                return ($"LD {Reg8[by]}, {FormatDisp(ix, d)}", 3);
            }
            if (by is 4 or 5 || bz is 4 or 5)
            {
                return ($"LD {IxReg8(ix, by)}, {IxReg8(ix, bz)}", 2);
            }
        }
        else if (bx == 2)
        {
            if (bz == 6)
            {
                sbyte d = (sbyte)readByte((ushort)(address + 2));
                return ($"{Alu[by]}{FormatDisp(ix, d)}", 3);
            }
            if (bz is 4 or 5)
            {
                return ($"{Alu[by]}{IxReg8(ix, bz)}", 2);
            }
        }

        switch (op)
        {
            case 0x09: return ($"ADD {ix}, BC", 2);
            case 0x19: return ($"ADD {ix}, DE", 2);
            case 0x29: return ($"ADD {ix}, {ix}", 2);
            case 0x39: return ($"ADD {ix}, SP", 2);
            case 0x21: return ($"LD {ix}, ${ReadWord(readByte, (ushort)(address + 2)):X4}", 4);
            case 0x22: return ($"LD (${ReadWord(readByte, (ushort)(address + 2)):X4}), {ix}", 4);
            case 0x23: return ($"INC {ix}", 2);
            case 0x24: return ($"INC {ix}H", 2);
            case 0x25: return ($"DEC {ix}H", 2);
            case 0x26: return ($"LD {ix}H, ${readByte((ushort)(address + 2)):X2}", 3);
            case 0x2A: return ($"LD {ix}, (${ReadWord(readByte, (ushort)(address + 2)):X4})", 4);
            case 0x2B: return ($"DEC {ix}", 2);
            case 0x2C: return ($"INC {ix}L", 2);
            case 0x2D: return ($"DEC {ix}L", 2);
            case 0x2E: return ($"LD {ix}L, ${readByte((ushort)(address + 2)):X2}", 3);
            case 0x34: return ($"INC {FormatDisp(ix, (sbyte)readByte((ushort)(address + 2)))}", 3);
            case 0x35: return ($"DEC {FormatDisp(ix, (sbyte)readByte((ushort)(address + 2)))}", 3);
            case 0x36:
            {
                sbyte d = (sbyte)readByte((ushort)(address + 2));
                byte n = readByte((ushort)(address + 3));
                return ($"LD {FormatDisp(ix, d)}, ${n:X2}", 4);
            }
            case 0xE1: return ($"POP {ix}", 2);
            case 0xE3: return ($"EX (SP), {ix}", 2);
            case 0xE5: return ($"PUSH {ix}", 2);
            case 0xE9: return ($"JP ({ix})", 2);
            case 0xF9: return ($"LD SP, {ix}", 2);
            default:
                var (inner, len) = DisassembleBase(readByte, (ushort)(address + 1), op);
                return ($"{ix}: {inner}", len + 1);
        }
    }

    private static (string, int) DisassembleBase(Func<ushort, byte> readByte, ushort address, byte op)
    {
        int x = op >> 6;
        int y = (op >> 3) & 7;
        int z = op & 7;
        int p = y >> 1;
        int q = y & 1;

        if (x == 1)
        {
            return (op == 0x76 ? "HALT" : $"LD {Reg8[y]}, {Reg8[z]}", 1);
        }

        if (x == 2)
        {
            return ($"{Alu[y]}{Reg8[z]}", 1);
        }

        if (x == 0)
        {
            switch (z)
            {
                case 0:
                    if (y == 0) return ("NOP", 1);
                    if (y == 1) return ("EX AF, AF'", 1);
                    {
                        sbyte d = (sbyte)readByte((ushort)(address + 1));
                        ushort target = (ushort)(address + 2 + d);
                        if (y == 2) return ($"DJNZ ${target:X4}", 2);
                        if (y == 3) return ($"JR ${target:X4}", 2);
                        return ($"JR {Cc[y - 4]}, ${target:X4}", 2);
                    }
                case 1:
                    if (q == 0) return ($"LD {Rp[p]}, ${ReadWord(readByte, (ushort)(address + 1)):X4}", 3);
                    return ($"ADD HL, {Rp[p]}", 1);
                case 2:
                    return y switch
                    {
                        0 => ("LD (BC), A", 1),
                        1 => ("LD A, (BC)", 1),
                        2 => ("LD (DE), A", 1),
                        3 => ("LD A, (DE)", 1),
                        4 => ($"LD (${ReadWord(readByte, (ushort)(address + 1)):X4}), HL", 3),
                        5 => ($"LD HL, (${ReadWord(readByte, (ushort)(address + 1)):X4})", 3),
                        6 => ($"LD (${ReadWord(readByte, (ushort)(address + 1)):X4}), A", 3),
                        _ => ($"LD A, (${ReadWord(readByte, (ushort)(address + 1)):X4})", 3)
                    };
                case 3:
                    return (q == 0 ? $"INC {Rp[p]}" : $"DEC {Rp[p]}", 1);
                case 4:
                    return ($"INC {Reg8[y]}", 1);
                case 5:
                    return ($"DEC {Reg8[y]}", 1);
                case 6:
                    return ($"LD {Reg8[y]}, ${readByte((ushort)(address + 1)):X2}", 2);
                default:
                {
                    string[] misc = { "RLCA", "RRCA", "RLA", "RRA", "DAA", "CPL", "SCF", "CCF" };
                    return (misc[y], 1);
                }
            }
        }

        // x == 3
        switch (z)
        {
            case 0: return ($"RET {Cc[y]}", 1);
            case 1:
                if (q == 0) return ($"POP {RpAf[p]}", 1);
                return p switch
                {
                    0 => ("RET", 1),
                    1 => ("EXX", 1),
                    2 => ("JP (HL)", 1),
                    _ => ("LD SP, HL", 1)
                };
            case 2:
                return ($"JP {Cc[y]}, ${ReadWord(readByte, (ushort)(address + 1)):X4}", 3);
            case 3:
                return y switch
                {
                    0 => ($"JP ${ReadWord(readByte, (ushort)(address + 1)):X4}", 3),
                    2 => ($"OUT (${readByte((ushort)(address + 1)):X2}), A", 2),
                    3 => ($"IN A, (${readByte((ushort)(address + 1)):X2})", 2),
                    4 => ("EX (SP), HL", 1),
                    5 => ("EX DE, HL", 1),
                    6 => ("DI", 1),
                    _ => ("EI", 1)
                };
            case 4:
                return ($"CALL {Cc[y]}, ${ReadWord(readByte, (ushort)(address + 1)):X4}", 3);
            case 5:
                if (q == 0) return ($"PUSH {RpAf[p]}", 1);
                return ($"CALL ${ReadWord(readByte, (ushort)(address + 1)):X4}", 3);
            case 6:
                return ($"{Alu[y]}${readByte((ushort)(address + 1)):X2}", 2);
            default:
                return ($"RST ${y * 8:X2}", 1);
        }
    }

    private static string IxReg8(string ix, int index) => index switch
    {
        4 => $"{ix}H",
        5 => $"{ix}L",
        _ => Reg8[index]
    };

    private static string FormatDisp(string ix, sbyte d) =>
        d >= 0 ? $"({ix}+${d:X2})" : $"({ix}-${-d:X2})";

    private static ushort ReadWord(Func<ushort, byte> readByte, ushort addr) =>
        (ushort)(readByte(addr) | (readByte((ushort)(addr + 1)) << 8));
}
