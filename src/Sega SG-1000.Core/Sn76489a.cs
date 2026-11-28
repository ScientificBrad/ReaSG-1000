namespace Sega.SG1000.Core;

public sealed class Sn76489a
{
    public const int SampleRate = 44100;
    private const int Clock = Sg1000.Clock;
    private static readonly int[] Levels = [4096, 3254, 2584, 2053, 1631, 1295, 1029, 817, 649, 516, 410, 326, 259, 205, 163, 0];
    private readonly int[] _periods = new int[3];
    private readonly int[] _volume = [15, 15, 15, 15];
    private readonly int[] _counter = new int[4];
    private readonly bool[] _high = new bool[3];
    private int _latch;
    private int _noise;
    private int _shift = 0x10000;
    private int _divider;
    private long _samplePhase;
    public event Action<short>? Sample;
    public ReadOnlySpan<int> Periods => _periods;
    public ReadOnlySpan<int> Volumes => _volume;

    public void Reset()
    {
        Array.Clear(_periods);
        Array.Fill(_volume, 15);
        Array.Clear(_counter);
        Array.Clear(_high);
        _latch = 0;
        _noise = 0;
        _shift = 0x10000;
        _divider = 0;
        _samplePhase = 0;
    }

    public void Write(byte data)
    {
        bool latch = (data & 128) != 0;
        if (latch)
            _latch = (data >> 4) & 7;
        int channel = _latch >> 1;
        if ((_latch & 1) != 0)
            _volume[channel] = data & 15;
        else if (channel == 3)
        {
            _noise = data & 7;
            _shift = 0x10000;
        }
        else
            _periods[channel] = latch
                ? (_periods[channel] & 0x3F0) | (data & 15)
                : (_periods[channel] & 15) | ((data & 63) << 4);
    }

    public void Advance(int cycles)
    {
        while (cycles > 0)
        {
            int elapsed = Math.Min(cycles, 16 - _divider);
            cycles -= elapsed;
            _divider += elapsed;
            _samplePhase += elapsed * SampleRate;
            if (_samplePhase >= Clock)
            {
                _samplePhase -= Clock;
                int mix = (_shift & 1) != 0 ? Levels[_volume[3]] : -Levels[_volume[3]];
                for (int channel = 0; channel < 3; channel++)
                    mix += _high[channel] ? Levels[_volume[channel]] : -Levels[_volume[channel]];
                Sample?.Invoke((short)mix);
            }

            if (_divider == 16)
            {
                _divider = 0;
                ClockDivider();
            }
        }
    }

    private void ClockDivider()
    {
        for (int channel = 0; channel < 3; channel++)
        {
            if (--_counter[channel] > 0)
                continue;
            _counter[channel] = TonePeriod(channel);
            _high[channel] = !_high[channel];
        }

        if (--_counter[3] > 0)
            return;
        int rate = _noise & 3;
        _counter[3] = rate == 3 ? 2 * TonePeriod(2) : 32 << rate;
        int feedback = ((_shift >> 2) ^ ((_noise & 4) != 0 ? _shift >> 3 : 0)) & 1;
        _shift = (_shift >> 1) | (feedback << 16);
    }

    private int TonePeriod(int channel) => _periods[channel] == 0 ? 1024 : _periods[channel];
}
