namespace Sega.SG1000.Desktop;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new ConsoleWindow(args.FirstOrDefault()));
    }
}
