// Requires a desktop session and DirectX. From bin\x86\Release:
// C:\Windows\Microsoft.NET\Framework\v3.5\csc /nologo /platform:x86 /r:mc7d.exe ..\..\..\tests\StatusRegression.cs
// StatusRegression.exe
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using _3dedit;
using Axis=_3dedit.Keybindings.Axis;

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

    static void Key(Keys key,bool down) {
        Call(down ? "KeyDownEvt" : "KeyUpEvt",form,new KeyEventArgs(key));
    }

    static bool TrackingPiece() {
        return (bool)typeof(Cube7D).GetProperty("IsTrackingPiece",Private).GetValue(Get<Cube7D>("Cube"),null);
    }

    static void TrackPiece() {
        var cube=Get<Cube7D>("Cube");
        typeof(Cube7D).GetMethod("TrackPiece",Private).Invoke(cube,new object[]{0});
        Call("ProcessHighLights");
        Get<DXControl>("dxControl2").Scene.SceneChanged=false;
    }

    static void CheckInput() {
        var cube=Get<Cube7D>("Cube");
        var scene=Get<DXControl>("dxControl2").Scene;
        var mode=Get<CheckBox>("cb_HighlightByColors");
        var cubies=Get<CheckBox>("cb_Show1C");
        var axis=Get<CheckBox>("cb_GripAxis1");
        var layer=Get<NumericUpDown>("nud_GripLayer1");
        var chips=Get<Dictionary<int,CheckBox>>("m_orbChipMap");
        int key=cube.GetAllOrbitKeys()[0];
        scene.SceneChanged=false;
        cubies.CheckState=axis.CheckState=chips[key].CheckState=CheckState.Checked;
        layer.Value=2;
        Check(!scene.SceneChanged && Get<int[]>("GripLayerNum")[1]==2,"Disabled filters");
        mode.CheckState=CheckState.Indeterminate;
        Check(scene.SceneChanged && Get<int[]>("GripAxisMask")[1]==1 &&
            Get<int[]>("NColMask")[1]==1 && Get<Dictionary<int,int>>("m_orbitMaskCache")[key]==1,
            "Deferred filters");
        Call("btn_ResetHighlightSelection_Click",null,EventArgs.Empty);
        Get<CheckBox>("cb_Show5C").CheckState=CheckState.Checked;
        Get<CheckBox>("cb_GripAxis5").CheckState=CheckState.Checked;
        Get<CheckBox>("cb_Col5").CheckState=Get<CheckBox>("cb_Col12").CheckState=CheckState.Checked;
        Check(!(bool)Call("NeedsReplayHighlight"),"Inactive 4D filters triggered replay highlighting");
        Get<CheckBox>("cb_Col11").CheckState=CheckState.Unchecked;
        Check((bool)Call("NeedsReplayHighlight"),"Skipped valid opposite face in 4D");
        mode.CheckState=CheckState.Unchecked;
        Call("btn_ResetHighlightSelection_Click",null,EventArgs.Empty);

        var keys=new Keybindings.KeybindSet();
        keys.binds["A"]=new Keybindings.Twist3c(Axis.W,false);
        keys.binds["B"]=new Keybindings.Twist3c(Axis.X,false);
        keys.binds["C"]=new Keybindings.Twist3c(Axis.Y,false);
        keys.binds["D"]=new Keybindings.Twist3c(Axis.T,false); // unavailable in 4D
        keys.binds["G"]=new Keybindings.Grip(Axis.W,1);
        keys.binds["V"]=new Keybindings.Grip(Axis.V,1);
        keys.binds["L"]=new Keybindings.Layer(2);
        keys.binds["H"]=new Keybindings.GripTwist(Axis.W,1,Axis.X,Axis.Y);
        Get<Keybindings>("Keybinds").activeKeybinds=keys;
        var progress=Get<ToolStripProgressBar>("pb_ClickStatus");
        scene.SceneChanged=false;
        Key(Keys.V,true); Key(Keys.V,false);
        Check(!scene.SceneChanged && cube.Gripped[0]==-1,"Unavailable 4D grip");
        Key(Keys.L,true);
        Key(Keys.A,true); Key(Keys.A,false);
        Check(progress.Value==55 && cube.partialTwist3c.gripLayerMask==2,"Twist3c grip");
        Key(Keys.L,false);
        Key(Keys.B,true); Key(Keys.B,false);
        Check(progress.Value==95 && !scene.SceneChanged,"Twist3c preview");
        Key(Keys.C,true); Key(Keys.C,false);
        Check(progress.Value==12 && scene.SceneChanged && cube.NTwists==1,"Twist3c completion");
        scene.SceneChanged=false;
        Key(Keys.A,true); Key(Keys.A,false);
        Key(Keys.D,true); Key(Keys.D,false);
        Check(progress.Value==12 && !scene.SceneChanged && cube.NTwists==1,"Twist3c cancellation");
        Key(Keys.G,true);
        var held=(BitArray)cube.HighLighted.Clone();
        scene.SceneChanged=false;
        Key(Keys.G,true);
        Check(!scene.SceneChanged,"Repeated grip redrew scene");
        TrackPiece();
        Key(Keys.G,true);
        Check(!scene.SceneChanged && TrackingPiece(),"Repeated grip disturbed tracking");
        for(int i=0;i<held.Length;i++) Check(held[i]==cube.HighLighted[i],"Grip must take priority");
        Key(Keys.V,true); Key(Keys.V,false);
        Check(cube.Gripped[0]==Axis.W.idx,"Unavailable grip displaced held grip");
        layer.Value=2;
        Check(scene.SceneChanged && !TrackingPiece(),"Filter edit did not stop tracking");
        for(int i=0;i<held.Length;i++) Check(held[i]==cube.HighLighted[i],"Lost grip highlight");
        scene.SceneChanged=false;
        Key(Keys.L,true);
        Check(scene.SceneChanged && cube.GetLayerMask()==2,"Layer under grip");
        scene.SceneChanged=false;
        Key(Keys.L,true);
        Check(!scene.SceneChanged,"Repeated layer redrew scene");
        TrackPiece();
        Key(Keys.L,true);
        Check(!scene.SceneChanged && TrackingPiece(),"Repeated layer disturbed tracking");
        Key(Keys.H,true);
        Call("ReleaseAllKeyboardState");
        Check(cube.NTwists==2 && cube.Gripped[0]==-1 && cube.LayerOverrides.Count==0,"Batch key release");
        Check(TrackingPiece(),"Batch key release lost tracked piece");
        scene.SceneChanged=false;
        Key(Keys.L,true); Key(Keys.L,false);
        Check(!scene.SceneChanged && TrackingPiece(),"Standalone layer disturbed tracking");
        Call("btn_ResetHighlightSelection_Click",null,EventArgs.Empty);
        Check(!TrackingPiece(),"Reset filters did not stop tracking");
    }

    static void CheckReference() {
        var bindings=Get<Keybindings>("Keybinds");
        bindings.activeKeybinds.binds["ShiftKey"]=new Keybindings.Layer(1);
        using(var reference=new KeybindsReference(bindings,Get<MenuStrip>("menuStrip1")) {
            ShowInTaskbar=false, Opacity=0
        }) {
            typeof(Form1).GetField("KeybindsRef",Private).SetValue(form,reference);
            reference.Show(form);
            Application.DoEvents();
            int requests=0;
            reference.Invalidated+=delegate { requests++; };
            var shift=new IntPtr((int)Keys.ShiftKey);
            var down=Message.Create(Get<DXControl>("dxControl2").Handle,0x100,shift,IntPtr.Zero);
            Check(!Application.FilterMessage(ref down),"Viewport key intercepted");
            Key(Keys.ShiftKey,true);
            Check(requests==1 && reference.ConsumedModifiers==Keys.Shift,"Viewport modifier refresh");
            reference.Update();
            requests=0;
            var up=Message.Create(Get<CheckBox>("cb_Show1C").Handle,0x101,shift,IntPtr.Zero);
            Check(Application.FilterMessage(ref up) && requests==1 &&
                reference.ConsumedModifiers==Keys.None,"Sidebar modifier release");
            reference.Update();
            requests=0;
            down.HWnd=Get<NumericUpDown>("nud_GripLayer1").Handle;
            Check(!Application.FilterMessage(ref down) && requests==1 &&
                reference.ConsumedModifiers==Keys.None,"Numeric input should only refresh the reference");
            Key(Keys.ShiftKey,true);
            Call("ReleaseAllKeyboardState");
            Check(reference.ConsumedModifiers==Keys.None,"Stale modifier after focus loss");
            typeof(Form1).GetField("KeybindsRef",Private).SetValue(form,null);
        }
    }

    static void CheckResize() {
        var side=Get<Panel>("panel1");
        var host=Get<Panel>("_statusScrollHost");
        var strip=Get<StatusStrip>("statusStrip1");
        var overflow=Get<ToolStripMenuItem>("_menuOverflowItem");
        var menus=Get<List<ToolStripMenuItem>>("_topMenuItems");
        // Check before the deferred layout as well as after it: a stale scroll
        // extent can briefly show a scrollbar on every pixel of a wide resize.
        Application.DoEvents();
        for(int i=0;i<10;i++) {
            form.Width--;
            Check(!host.HorizontalScroll.Visible,"Transient scrollbar while shrinking wide window");
            Application.DoEvents();
            Check(!host.HorizontalScroll.Visible && strip.Width==host.ClientSize.Width,
                "Wide status strip did not fill the host");
        }
        int narrow=side.Width+130;
        form.ClientSize=new Size(narrow,700);
        Application.DoEvents();
        Check(overflow.Visible && overflow.DropDownItems.Count>0 && host.HorizontalScroll.Visible,
            "Missing narrow-window overflow");
        var last=overflow.DropDownItems[overflow.DropDownItems.Count-1];
        int layouts=0;
        strip.Layout+=delegate { layouts++; };
        form.Height+=10;
        Application.DoEvents();
        Check(layouts==0,"Height change remeasured the status strip");
        for(int i=1;i<=15;i++) form.Width++;
        Application.DoEvents();
        Check(overflow.DropDownItems[overflow.DropDownItems.Count-1]==last,"Rebuilt unchanged menu");
        Check(layouts==1,"Repeated status layout during narrow resize: "+layouts);
        Call("SetPanelCollapsed",true);
        Application.DoEvents();
        Check(!side.Visible && host.Width==form.ClientSize.Width,"Collapsed sidebar width");
        Call("SetPanelCollapsed",false);
        Application.DoEvents();
        Check(side.Visible && host.Width==form.ClientSize.Width-side.Width,"Expanded sidebar width");
        int start=menus.Count-overflow.DropDownItems.Count;
        for(int i=0;i<menus.Count;i++) {
            Check(menus[i].Available==(i<start),"Top-level menu visibility");
            if(i>=start) Check(overflow.DropDownItems[i-start].Tag==menus[i],"Overflow order");
        }
        form.ClientSize=new Size(1350,720);
        Application.DoEvents();
        Check(!overflow.Visible && overflow.DropDownItems.Count==0 && !host.HorizontalScroll.Visible,
            "Stale overflow after widening");
    }

    sealed class FrameCounter : IDXObject {
        public int frames;
        public void Render(S3DirectX scene) {
            frames++;
            // Check the mask seen by the renderer, before the final highlight sync can fix it.
            byte[] cells; int[] map; float[][] coords; BitArray mask;
            Get<Cube7D>("Cube").GetStickers(out cells,out map,out coords,out mask);
            for(int i=0;i<cells.Length;i++) Check(mask[i]==(cells[i]==2),"Stale replay color");
        }
        public bool NeedLightning { get { return false; } }
        public bool GetBounds(out RPoint min,out RPoint max) { min=max=RPoint.Zero; return false; }
        public void CleanUp() {}
    }

    static void CheckReplay() {
        var dx=Get<DXControl>("dxControl2");
        var cube=Get<Cube7D>("Cube");
        var skip=Get<NumericUpDown>("nudUndoFrameSkip");
        var rate=Get<TrackBar>("m_trkFullUndoSpeed");
        rate.Value=rate.Maximum;
        while(cube.NTwists<6) cube.Twist(1,2,3,1);
        Get<CheckBox>("cb_Col2").CheckState=CheckState.Checked;
        var mode=Get<CheckBox>("cb_HighlightByColors");
        mode.CheckState=CheckState.Indeterminate;
        var counter=new FrameCounter();
        dx.AddMesh(counter);
        Application.DoEvents();
        dx.ForceUpdate();
        counter.frames=0;
        skip.Value=2;
        Call("mi_FullUndo_Click",null,EventArgs.Empty);
        Check(cube.NTwists==0 && counter.frames==3 && !dx.Scene.SceneChanged,"Exact replay");
        counter.frames=0;
        skip.Value=4;
        Call("mi_FullRedo_Click",null,EventArgs.Empty);
        Check(cube.NTwists==6 && counter.frames==2 && !dx.Scene.SceneChanged,"Replay catch-up");
        counter.frames=0;
        form.BeginInvoke((MethodInvoker)delegate { Call("stopToolStripMenuItem_Click",null,EventArgs.Empty); });
        Call("mi_FullUndo_Click",null,EventArgs.Empty);
        Check(cube.NTwists==5 && counter.frames==1 && !dx.Scene.SceneChanged,"Interrupted replay");
        dx.RemoveMesh(counter);
        mode.CheckState=CheckState.Unchecked;
        TrackPiece();
        Check((bool)Call("NeedsReplayHighlight"),"Tracking requires replay updates even with filters off");
        skip.Value=1;
        Call("mi_FullRedo_Click",null,EventArgs.Empty);
        Check(TrackingPiece() && !dx.Scene.SceneChanged,"Replay lost tracking or requested an extra frame");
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
        Check(Get<string>("m_FileName")=="progress.log","Save did not bind path");
        Check((bool)Call("OpenPuzzle","progress.log") && !timer.Enabled,"Loaded clock running");
        Check(Get<Cube7D>("Cube").CTime==cube.CTime/10000*10000,"Saved time changed");
        Call("TestBuild");
        Check(timer.Enabled,"Clock did not resume");
        Call("mi_Reset_Click",null,EventArgs.Empty);
        Check(!timer.Enabled && time.Text.EndsWith("0:00:00.000"),"Reset clock");
        Check(Get<string>("m_FileName")==null && form.Text=="MC7D","Reset kept save path");
    }

    static void CheckPuzzleChanges() {
        var axis=Get<CheckBox>("cb_GripAxis5");
        var layer=Get<NumericUpDown>("nud_GripLayer5");
        foreach(string action in new[]{"mi_Scramble1_Click","mi_PuzzleSize2_Click","mi_Puzzle5D_Click"}) {
            Check((bool)Call("OpenPuzzle","progress.log") && Get<string>("m_FileName")=="progress.log",
                "Open did not bind path");
            Call(action,null,EventArgs.Empty);
            Check(Get<string>("m_FileName")==null && form.Text=="MC7D",action+" kept save path");
        }
        axis.CheckState=CheckState.Checked;
        layer.Value=2;
        Call("mi_Puzzle4D_Click",null,EventArgs.Empty);
        Call("mi_Puzzle5D_Click",null,EventArgs.Empty);
        Check(axis.Checked && Get<int[]>("GripAxisMask")[5]==1 && layer.Value==2 &&
            Get<int[]>("GripLayerNum")[5]==2,"Axis state lost across dimension changes");
        Call("btn_ResetHighlightSelection_Click",null,EventArgs.Empty);
        Call("mi_Puzzle4D_Click",null,EventArgs.Empty);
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
                CheckPuzzleChanges();
                CheckResize();
                CheckInput();
                CheckReference();
                CheckReplay();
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
