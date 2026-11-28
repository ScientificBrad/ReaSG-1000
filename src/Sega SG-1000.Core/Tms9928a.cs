namespace Sega.SG1000.Core;

public sealed class Tms9928a
{
    public const int Width = 256;
    public const int Height = 192;
    public const int CyclesPerLine = 228;
    public const int LinesPerFrame = 262;
    private const int ActiveStart = 40;
    private const int AddressMask = 0x3FFF;
    private static readonly byte[] RegisterMasks = [0x03, 0xFB, 0x0F, 0xFF, 0x07, 0x7F, 0x07, 0xFF];
    private readonly byte[] _vram = new byte[16384];
    private readonly byte[] _registers = new byte[8];
    private readonly byte[] _pixels = new byte[Width * Height];
    private int _address;
    private byte _readAhead;
    private bool _secondControlByte;
    private byte _status;
    private int _spriteIndex = 31;
    private int _cycle;
    private int _line;
    public long Frames { get; private set; }
    public bool InterruptAsserted { get; private set; }
    public bool IsBlanked => (_registers[1] & 0x40) == 0;
    public event Action<bool>? InterruptChanged;
    public ReadOnlySpan<byte> Registers => _registers;
    public ReadOnlySpan<byte> Vram => _vram;
    public ReadOnlySpan<byte> Pixels => _pixels;

    public void Reset()
    {
        Array.Clear(_vram);
        Array.Clear(_registers);
        Array.Clear(_pixels);
        _address = 0;
        _readAhead = 0;
        _secondControlByte = false;
        _status = 0;
        _spriteIndex = 31;
        _cycle = 0;
        _line = 0;
        Frames = 0;
        UpdateInterrupt();
    }

    public void WriteControl(byte value)
    {
        if (!_secondControlByte)
        {
            _address = (_address & 0x3F00) | value;
            _secondControlByte = true;
            return;
        }

        _secondControlByte = false;
        _address = ((value << 8) | (_address & 255)) & AddressMask;
        if ((value & 0x80) != 0)
        {
            int register = value & 7;
            _registers[register] = (byte)(_address & RegisterMasks[register]);
            UpdateInterrupt();
        }
        else if ((value & 0x40) == 0)
        {
            ReadData();
        }
    }

    public byte ReadData()
    {
        byte result = _readAhead;
        _readAhead = _vram[_address];
        AdvanceAddress();
        return result;
    }

    public void WriteData(byte value)
    {
        _vram[_address] = _readAhead = value;
        AdvanceAddress();
    }

    private void AdvanceAddress()
    {
        _address = (_address + 1) & AddressMask;
        _secondControlByte = false;
    }

    public byte ReadStatus()
    {
        byte result = _status;
        _status = (byte)_spriteIndex;
        _secondControlByte = false;
        UpdateInterrupt();
        return result;
    }

    private void UpdateInterrupt()
    {
        bool wasAsserted = InterruptAsserted;
        InterruptAsserted = (_status & 0x80) != 0 && (_registers[1] & 0x20) != 0;
        if (InterruptAsserted != wasAsserted)
            InterruptChanged?.Invoke(InterruptAsserted);
    }

    public void Advance(int cpuCycles)
    {
        _cycle += cpuCycles;
        while (_cycle >= CyclesPerLine)
        {
            _cycle -= CyclesPerLine;
            int y = _line - ActiveStart;
            if ((uint)y < Height)
                RenderLine(y);
            else if (y == Height + 1)
            {
                _status |= 0x80;
                Frames++;
                UpdateInterrupt();
            }
            _line = (_line + 1) % LinesPerFrame;
        }
    }

    private void RenderLine(int y)
    {
        Span<byte> line = _pixels.AsSpan(y * Width, Width);
        byte backdrop = (byte)(_registers[7] & 15);
        line.Fill(backdrop);
        if ((_registers[1] & 0x40) == 0)
            return;

        bool text = (_registers[1] & 0x10) != 0;
        bool multicolour = (_registers[1] & 8) != 0;
        bool graphicsTwo = (_registers[0] & 2) != 0;
        int columns = text ? 40 : 32;
        int cellWidth = text ? 6 : 8;
        int name = (_registers[2] << 10) + (y >> 3) * columns;
        int patternBase = _registers[4] << 11;
        int colourBase = _registers[3] << 6;
        for (int column = 0; column < columns; column++)
        {
            int code = _vram[name + column];
            int row = y & 7;
            int pattern = _vram[patternBase + code * 8 + row];
            int colours;
            if (text)
            {
                colours = _registers[7];
            }
            else if (multicolour)
            {
                colours = _vram[patternBase + code * 8 + ((y >> 2) & 7)];
                pattern = 0xF0;
            }
            else if (graphicsTwo)
            {
                int index = code + (y >> 6) * 256;
                int colourMask = ((_registers[3] & 127) << 3) | 7;
                int patternMask = ((_registers[4] & 3) << 8) | (colourMask & 255);
                pattern = _vram[((_registers[4] & 4) << 11) + (index & patternMask) * 8 + row];
                colours = _vram[((_registers[3] & 128) << 6) + (index & colourMask) * 8 + row];
            }
            else
            {
                colours = _vram[colourBase + (code >> 3)];
            }

            int start = column * cellWidth + (text ? 6 : 0);
            for (int pixel = 0; pixel < cellWidth; pixel++)
            {
                int colour = (pattern & (0x80 >> pixel)) != 0 ? colours >> 4 : colours & 15;
                line[start + pixel] = colour == 0 ? backdrop : (byte)colour;
            }
        }

        if (!text)
            RenderSprites(y, line);
    }

    private void RenderSprites(int y, Span<byte> line)
    {
        Span<byte> occupied = stackalloc byte[Width];
        occupied.Clear();
        int attributes = _registers[5] << 7;
        int patterns = _registers[6] << 11;
        int scale = (_registers[1] & 1) + 1;
        int size = (_registers[1] & 2) != 0 ? 16 : 8;
        int active = 0;
        for (int sprite = 0; sprite < 32; sprite++)
        {
            _spriteIndex = sprite;
            int entry = attributes + sprite * 4;
            int top = _vram[entry];
            if (top == 208)
                break;
            if (top > 224)
                top -= 256;
            int row = y - top - 1;
            if ((uint)row >= size * scale)
                continue;

            if (++active == 5)
            {
                if ((_status & 0xC0) == 0)
                    _status = (byte)((_status & 0xE0) | 0x40 | sprite);
                break;
            }

            int colour = _vram[entry + 3];
            int x = _vram[entry + 1] - ((colour & 128) != 0 ? 32 : 0);
            colour &= 15;
            int code = _vram[entry + 2];
            if (size == 16)
                code &= ~3;
            int patternAddress = patterns + code * 8 + row / scale;
            for (int pixel = 0; pixel < size; pixel++)
            {
                int bits = _vram[patternAddress + (pixel >= 8 ? 16 : 0)];
                if ((bits & (0x80 >> (pixel & 7))) == 0)
                    continue;

                for (int duplicate = 0; duplicate < scale; duplicate++)
                {
                    int screenX = x + pixel * scale + duplicate;
                    if ((uint)screenX >= Width)
                        continue;
                    if (occupied[screenX] != 0)
                        _status |= 0x20;
                    if (colour != 0 && (occupied[screenX] & 2) == 0)
                    {
                        line[screenX] = (byte)colour;
                        occupied[screenX] |= 2;
                    }
                    occupied[screenX] |= 1;
                }
            }
        }

        if ((_status & 0x40) == 0)
            _status = (byte)((_status & 0xE0) | _spriteIndex);
    }
}
