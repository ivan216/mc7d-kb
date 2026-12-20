// Requires a desktop session and DirectX. From bin\x86\Release:
// C:\Windows\Microsoft.NET\Framework\v3.5\csc /nologo /platform:x86 /r:mc7d.exe ..\..\..\tests\StatusRegression.cs
// StatusRegression.exe
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using _3dedit;

static class StatusRegression {
    [DllImport("kernel32.dll")] static extern uint SetErrorMode(uint mode);
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static Form1 form;

    static T Get<T>(string name) {
        return (T)typeof(Form1).GetField(name,Private).GetValue(form);
    }

    static object Call(string name,params object[] args) {
        return typeof(Form1).GetMethod(name,Private).Invoke(form,args);
    }

    static void Check(bool ok,string message) {
        if(!ok) throw new Exception(message);
    }

    static void Run() {
        Timer timer=Get<Timer>("m_Timer");
        var time=Get<ToolStripStatusLabel>("m_lblCTime");
        var strip=Get<StatusStrip>("statusStrip1");
        var host=Get<Panel>("_statusScrollHost");
        var cube=Get<Cube7D>("Cube");
        Application.DoEvents();
        Check(!timer.Enabled && timer.Interval==117,"Idle clock");

        int layouts=0;
        strip.Layout+=delegate { layouts++; };
        Call("ShowRevStack");
        Call("RedrawClickStatus");
        Application.DoEvents();
        Check(layouts==0,"Unchanged status triggered layout");

        form.ClientSize=new Size(590,700);
        var macro=Get<ToolStripStatusLabel>("ms_MacroStatus");
        Call("SetStatusText",macro,new string('M',150));
        Application.DoEvents();
        Check(host.HorizontalScroll.Visible && strip.Width>=Get<ToolStripStatusLabel>("ms_RevStack").Bounds.Right,
            "Long status clipped");
        Call("RedrawClickStatus");
        form.ClientSize=new Size(1350,720);
        Application.DoEvents();
        Check(!host.HorizontalScroll.Visible,"Stale scrollbar");

        Call("Scramble",1);
        Check(!cube.CheckCube() && !timer.Enabled,"Scramble started clock");
        cube.CTime=TimeSpan.FromHours(10).Ticks;
        int width=time.Width;
        Call("TestBuild");
        Stopwatch wait=Stopwatch.StartNew();
        while(time.Width<=width && wait.ElapsedMilliseconds<2000) {
            Application.DoEvents();
            System.Threading.Thread.Sleep(10);
        }
        Check(timer.Enabled && time.Text.Contains("10:00:") && time.Width>width,"Clock did not expand");
        Call("SavePuzzle","progress.log",false);
        Check(timer.Enabled && cube.CTime>TimeSpan.FromHours(10).Ticks,"Running save");
        Check((bool)Call("OpenPuzzle","progress.log") && !timer.Enabled,"Loaded clock running");
        Check(Get<Cube7D>("Cube").CTime==cube.CTime/10000*10000,"Saved time changed");
        Call("TestBuild");
        Check(timer.Enabled,"Clock did not resume");
        Call("mi_Reset_Click",null,EventArgs.Empty);
        Check(!timer.Enabled && time.Text.EndsWith("0:00:00.000"),"Reset clock");
    }

    [STAThread] static void Main() {
        SetErrorMode(0x8003);
        // Form1 reads settings from the working directory; never load a player's last puzzle.
        string previous=Environment.CurrentDirectory;
        string dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try {
            Environment.CurrentDirectory=dir;
            File.WriteAllText("MC7D_settings.txt","MC7D Settings\r\nSize 4 3\r\n");
            using(form=new Form1 { ShowInTaskbar=false, Opacity=0 }) {
                form.Show();
                Run();
            }
        } finally {
            Environment.CurrentDirectory=previous;
            File.Delete(Path.Combine(dir,"MC7D_settings.txt"));
            File.Delete(Path.Combine(dir,"progress.log"));
            Directory.Delete(dir);
        }
        Console.WriteLine("Passed status checks");
    }
}
