using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Sega.SG1000.Core;

namespace Sega.SG1000.Desktop;

internal sealed class ConsoleWindow : Form, IMessageFilter
{
    private static readonly int[] Palette =
    [
        0x000000, 0x000000, 0x21C842, 0x5EDC78, 0x5455ED, 0x7D76FC, 0xD4524D, 0x42EBF5,
        0xFC5554, 0xFF7978, 0xD4C154, 0xE6CE80, 0x21B03B, 0xC95BBA, 0xCCCCCC, 0xFFFFFF
    ];
    private static readonly Keys[] PlayerOne = [Keys.Up, Keys.Down, Keys.Left, Keys.Right, Keys.Z, Keys.X];
    private static readonly Keys[] PlayerTwo = [Keys.W, Keys.S, Keys.A, Keys.D, Keys.F, Keys.G];
    private const int WidthPixels = Tms9928a.Width;
    private const int HeightPixels = Tms9928a.Height;
    private const double FrameSeconds = (double)(Tms9928a.CyclesPerLine * Tms9928a.LinesPerFrame) / Sg1000.Clock;
    private readonly Bitmap _frame = new(WidthPixels, HeightPixels, PixelFormat.Format32bppRgb);
    private readonly int[] _rgb = new int[WidthPixels * HeightPixels];
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 4 };
    private readonly Stopwatch _clock = new();
    private readonly HashSet<Keys> _keys = [];
    private readonly WaveOutput _audio = new();
    private readonly ToolStripStatusLabel _status = new("Open or drag and drop an SG-1000 cartridge (.sg)");
    private readonly Viewport _viewport = new() { Dock = DockStyle.Fill, BackColor = Color.Black };
    private Sg1000? _machine;
    private double _nextFrame;

    public ConsoleWindow(string? startupPath)
    {
        Text = "Sega SG-1000";
        ClientSize = new Size(768, 630);
        MinimumSize = new Size(450, 340);
        var menu = new MenuStrip();
        var file = new ToolStripMenuItem("&File");
        file.DropDownItems.Add(new ToolStripMenuItem("&Open...", null, (_, _) => PickCartridge())
            { ShortcutKeys = Keys.Control | Keys.O });
        file.DropDownItems.Add("E&xit", null, (_, _) => Close());
        menu.Items.Add(file);
        menu.Items.Add("&Controls", null, (_, _) => MessageBox.Show(this,
            "Player 1: arrows, Z and X\nPlayer 2: W A S D, F and G\nConsole Pause: P", "Sega SG-1000 controls"));
        var status = new StatusStrip();
        _status.Spring = true;
        _status.TextAlign = ContentAlignment.MiddleLeft;
        status.Items.Add(_status);
        status.Items.Add(new ToolStripStatusLabel("Arrows / Z / X   Pause P"));
        Controls.AddRange([_viewport, status, menu]);
        MainMenuStrip = menu;
        Application.AddMessageFilter(this);

        foreach (Control target in new Control[] { this, _viewport, menu, status })
        {
            target.AllowDrop = true;
            target.DragEnter += (_, e) =>
                e.Effect = e.Data?.GetData(DataFormats.FileDrop) is string[] { Length: 1 } paths &&
                    IsCartridgePath(paths[0]) ? DragDropEffects.Copy : DragDropEffects.None;
            target.DragDrop += (_, e) =>
            {
                if (e.Data?.GetData(DataFormats.FileDrop) is string[] { Length: 1 } paths)
                    LoadCartridge(paths[0]);
            };
        }
        _viewport.Paint += (_, e) => DrawFrame(e.Graphics);
        _timer.Tick += (_, _) => UpdateFrames();
        Shown += (_, _) =>
        {
            if (startupPath is not null)
                LoadCartridge(startupPath);
            _timer.Start();
        };
        Deactivate += (_, _) => ClearInputs();
        menu.MenuActivate += (_, _) => ClearInputs();
    }

    private static bool IsCartridgePath(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".sg" or ".bin";

    private void PickCartridge()
    {
        using var picker = new OpenFileDialog
        {
            Title = "Open SG-1000 cartridge",
            Filter = "SG-1000 cartridge (*.sg)|*.sg|Raw cartridge (*.bin)|*.bin"
        };
        if (picker.ShowDialog(this) == DialogResult.OK)
            LoadCartridge(picker.FileName);
    }

    private void LoadCartridge(string path)
    {
        try
        {
            if (!IsCartridgePath(path))
                throw new InvalidDataException("Choose an SG-1000 .sg or raw .bin cartridge.");
            if (new FileInfo(path).Length > 0xC000)
                throw new InvalidDataException("Standard unbanked cartridges are limited to 48 KiB.");
            var machine = new Sg1000(File.ReadAllBytes(path));
            ClearInputs();
            _audio.Flush();
            if (_machine is not null)
                _machine.Sound.Sample -= _audio.AddSample;
            _machine = machine;
            machine.Sound.Sample += _audio.AddSample;
            Text = $"Sega SG-1000 | {Path.GetFileNameWithoutExtension(path)}";
            _status.Text = Path.GetFileName(path);
            _nextFrame = 0;
            _clock.Restart();
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            MessageBox.Show(this, error.Message, "Sega SG-1000 cartridge", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    public bool PreFilterMessage(ref Message message)
    {
        const int keyDown = 0x100;
        const int keyUp = 0x101;
        if (ContainsFocus && (message.Msg == keyUp ||
            (message.Msg == keyDown && (ModifierKeys & (Keys.Control | Keys.Alt)) == 0)))
        {
            Keys key = (Keys)(int)message.WParam;
            if (key == Keys.P || PlayerOne.Contains(key) || PlayerTwo.Contains(key))
            {
                if (message.Msg == keyUp)
                    _keys.Remove(key);
                else if ((message.LParam.ToInt64() & (1L << 30)) == 0)
                    _keys.Add(key);
                UpdateInput();
                return true;
            }
        }
        return false;
    }

    private void ClearInputs()
    {
        _keys.Clear();
        UpdateInput();
    }

    private void UpdateInput()
    {
        if (_machine is null)
            return;
        _machine.Bus.PlayerOne = ReadKeys(PlayerOne);
        _machine.Bus.PlayerTwo = ReadKeys(PlayerTwo);
        _machine.SetPause(_keys.Contains(Keys.P));
    }

    private byte ReadKeys(Keys[] mapping)
    {
        int bits = 0;
        for (int bit = 0; bit < mapping.Length; bit++)
            if (_keys.Contains(mapping[bit]))
                bits |= 1 << bit;
        return (byte)bits;
    }

    private void UpdateFrames()
    {
        if (_machine is null)
            return;

        double now = _clock.Elapsed.TotalSeconds;
        _nextFrame = Math.Max(_nextFrame, now - FrameSeconds * 3);
        if (_nextFrame > now)
            return;
        do
        {
            _machine.RunFrame();
            _nextFrame += FrameSeconds;
        }
        while (_nextFrame <= now);

        var pixels = _machine.Vdp.Pixels;
        for (int i = 0; i < _rgb.Length; i++)
            _rgb[i] = Palette[pixels[i]];

        var data = _frame.LockBits(new Rectangle(0, 0, WidthPixels, HeightPixels), ImageLockMode.WriteOnly, _frame.PixelFormat);
        try { Marshal.Copy(_rgb, 0, data.Scan0, _rgb.Length); }
        finally { _frame.UnlockBits(data); }
        _viewport.Invalidate();
    }

    private void DrawFrame(Graphics graphics)
    {
        if (_machine is null)
            return;
        Size size = _viewport.ClientSize;
        float scale = Math.Min(size.Width / (float)WidthPixels, size.Height / (float)HeightPixels);
        if (scale <= 0)
            return;
        float width = WidthPixels * scale;
        float height = HeightPixels * scale;
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        graphics.PixelOffsetMode = PixelOffsetMode.Half;
        graphics.DrawImage(_frame, new RectangleF((size.Width - width) / 2, (size.Height - height) / 2, width, height));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Application.RemoveMessageFilter(this);
            _timer.Dispose();
            _audio.Dispose();
            _frame.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class Viewport : Panel
    {
        public Viewport() => DoubleBuffered = true;
    }
}
