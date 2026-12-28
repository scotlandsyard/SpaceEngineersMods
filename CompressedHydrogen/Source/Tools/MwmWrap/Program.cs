// Wrapper around Keen's MwmBuilder: the console tool never initializes the VRage platform,
// which makes it crash with a NullReferenceException before Havok starts. This sets it up first.
using System;
using System.IO;
using VRage;
using VRage.Utils;

static class Program
{
    static int Main(string[] args)
    {
        var appData = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "appdata");
        Directory.CreateDirectory(appData);
        var log = new MyLog();
        log.Init(Path.Combine(appData, "platform.log"), new System.Text.StringBuilder("1"));
        VRage.Platform.Windows.MyVRageWindows.Init("MwmBuilder", log, appData, false);

        var ctx = new MwmBuilder.ProgramContext();
        var loggerType = typeof(MwmBuilder.ProgramContext).Assembly.GetType("MwmBuilder.MyConsoleLogger");
        var logger = (MwmBuilder.IMyBuildLogger)Activator.CreateInstance(loggerType);
        return ctx.Work(args, new[] { logger });
    }
}
