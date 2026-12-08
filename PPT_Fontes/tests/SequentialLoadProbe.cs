using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using PptFontes;
public class SequentialLoadProbe
{
    static void Pump(Task task)
    {
        var timer = Stopwatch.StartNew();
        while (!task.IsCompleted && timer.ElapsedMilliseconds < 45000) { Application.DoEvents(); Thread.Sleep(5); }
        if (!task.IsCompleted) throw new TimeoutException("UI load did not complete");
        task.GetAwaiter().GetResult();
    }
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            Application.EnableVisualStyles();
            using (var form = new MainForm(null))
            {
                form.CreateControl();
                ((CheckBox)typeof(MainForm).GetField("onlineSearch",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form)).Checked = false;
                var analyze = typeof(MainForm).GetMethod("Analyze",BindingFlags.Instance|BindingFlags.NonPublic);
                foreach (string path in args)
                {
                    Pump((Task)analyze.Invoke(form,new object[] { path }));
                    Console.WriteLine("Loaded " + System.IO.Path.GetFileName(path));
                }
            }
            return 0;
        }
        catch(Exception ex) { Console.WriteLine(ex); return 1; }
    }
}
