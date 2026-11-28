using System.Security.Cryptography;

namespace Sega.SG1000.Core.Memory;

public sealed class SgBus : IZ80Bus
{
    private readonly byte[] _ram = new byte[1024];
    private readonly byte[] _rom;
    private readonly Tms9928a _vdp;
    private readonly Sn76489a _sound;
    public byte PlayerOne { get; set; }
    public byte PlayerTwo { get; set; }

    public SgBus(byte[] rom, Tms9928a vdp, Sn76489a sound)
    {
        if (rom.Length == 0 || rom.Length > 0xC000)
            throw new InvalidDataException("Expected a raw SG-1000 cartridge up to 48 KiB. Banked and headered images are unsupported.");
        string hash = Convert.ToHexString(SHA1.HashData(rom));
        if (CartridgeHardware.Unsupported.TryGetValue(hash, out string? board))
            throw new InvalidDataException($"This cartridge requires unsupported hardware ({board}).");
        _rom = rom.ToArray();
        _vdp = vdp;
        _sound = sound;
    }

    public byte Read(ushort address)
    {
        if (address >= 0xC000)
            return _ram[address & 0x03FF];
        // Short power-of-two ROMs repeat as their unwired address lines are ignored.
        if ((_rom.Length & (_rom.Length - 1)) == 0)
            return _rom[address & (_rom.Length - 1)];
        return address < _rom.Length ? _rom[address] : (byte)0xFF;
    }

    public void Write(ushort address, byte value)
    {
        if (address >= 0xC000)
            _ram[address & 0x03FF] = value;
    }

    public byte In(ushort port) => (port & 0xC1) switch
    {
        0x80 => _vdp.ReadData(),
        0x81 => _vdp.ReadStatus(),
        0xC0 => (byte)~((PlayerOne & 63) | ((PlayerTwo & 3) << 6)),
        0xC1 => (byte)~((PlayerTwo >> 2) & 15),
        _ => 0xFF
    };

    public void Out(ushort port, byte value)
    {
        switch (port & 0xC1)
        {
            case 0x40:
            case 0x41:
                _sound.Write(value);
                break;
            case 0x80:
                _vdp.WriteData(value);
                break;
            case 0x81:
                _vdp.WriteControl(value);
                break;
        }
    }
}
