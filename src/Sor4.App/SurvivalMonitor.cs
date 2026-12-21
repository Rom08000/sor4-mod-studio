using System.Windows;
using Sor4.Core.Survival;

namespace Sor4.App;

/// <summary>Surveille le jeu en arrière-plan et applique la reprise en Survie si elle est activée.</summary>
public static class SurvivalMonitor
{
    private static readonly object Gate = new();
    private static Thread? _thread;

    public static void Start()
    {
        lock (Gate)
        {
            if (_thread != null) return;
            _thread = new Thread(Loop) { IsBackground = true, Name = "Reprise Survie" };
            _thread.Start();
        }
    }

    private static SurvivalResumeSettings Current() => Services.Studio?.State.SurvivalResume.Clone() ?? new SurvivalResumeSettings();

    private static void Loop()
    {
        WindowsGameMemory? mem = null;
        SurvivalResumeEngine? engine = null;
        while (true)
        {
            try
            {
                if (!Current().Enabled) { mem?.Dispose(); mem = null; engine = null; Thread.Sleep(1000); continue; }
                if (mem == null || !mem.IsAlive)
                {
                    mem?.Dispose();
                    mem = WindowsGameMemory.TryOpen();
                    engine = mem == null ? null : new SurvivalResumeEngine(mem, Current) { Diag = m => Services.Log("Reprise en Survie : " + m) };
                    if (mem == null) { Thread.Sleep(2000); continue; }
                    Services.Log($"Reprise en Survie : jeu détecté (processus {mem.ProcessId}).");
                }
                foreach (var msg in engine!.Tick())
                {
                    Services.Log(msg);
                    Application.Current?.Dispatcher.BeginInvoke(() => MainWindow.Instance?.SetStatus("🔁 " + msg));
                }
            }
            catch (Exception ex)
            {
                Services.Log("Reprise en Survie : " + ex.Message);
                mem?.Dispose(); mem = null; engine = null;
                Thread.Sleep(3000);
            }
            Thread.Sleep(250);
        }
    }
}
