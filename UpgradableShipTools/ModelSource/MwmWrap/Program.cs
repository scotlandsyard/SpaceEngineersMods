// Runs Keen's MwmBuilder (from the Space Engineers ModSDK) from the command line.
// MwmBuilder.exe on its own stops with a NullReferenceException because nothing has set up the VRage
// platform layer yet; this sets it up and then hands the arguments to MwmBuilder unchanged.
using System;
using System.IO;
using System.Text;
using VRage.Utils;

static class Program
{
    static int Main(string[] args)
    {
        string data = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "appdata");
        Directory.CreateDirectory(data);
        var log = new MyLog();
        log.Init(Path.Combine(data, "platform.log"), new StringBuilder("1"));
        VRage.Platform.Windows.MyVRageWindows.Init("MwmBuilder", log, data, false);

        var builder = new MwmBuilder.ProgramContext();
        Type consoleLogger = typeof(MwmBuilder.ProgramContext).Assembly.GetType("MwmBuilder.MyConsoleLogger");
        return builder.Work(args, new[] { (MwmBuilder.IMyBuildLogger)Activator.CreateInstance(consoleLogger) });
    }
}
