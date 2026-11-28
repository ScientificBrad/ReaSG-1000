namespace Sega.SG1000.Core.Memory;

/// <summary>
/// 16-bit memory and I/O bus abstraction for the Zilog Z80A CPU.
/// </summary>
public interface IZ80Bus
{
    byte Read(ushort address);
    void Write(ushort address, byte value);
    byte In(ushort port);
    void Out(ushort port, byte value);
}
