using System;
using System.IO;
using System.Windows.Forms;

namespace _3dedit
{
    public partial class Form1
    {
        string m_FileName=null;
        bool SettingsSaved=false;

        void SetPuzzlePath(string path) {
            m_FileName=path;
            Text=path==null ? "MC7D" : path+" - MC7D";
        }

        private void mi_Open_Click(object sender,EventArgs e) {
            using(OpenFileDialog sf=new OpenFileDialog()) {
                sf.DefaultExt=".log";
                sf.Filter="MC7D Log file (*.log)|*.log";
                sf.RestoreDirectory=true;
                if(sf.ShowDialog()==DialogResult.OK) OpenPuzzle(sf.FileName);
            }
        }

        void BeforePuzzleResize() {
            // Only discard rebuildable data: a bad log must leave the old puzzle playable.
            if(CubeView!=null) CubeView.CleanUp();
        }

        bool OpenPuzzle(string path) {
            Cube7D loaded;
            string error;
            if(!Cube7D.TryLoad(path,Cube,BeforePuzzleResize,out loaded,out error)) {
                MessageBox.Show("Cannot open file "+path+"\r\n\r\n"+error,"MC7D",
                    MessageBoxButtons.OK,MessageBoxIcon.Error);
                return false;
            }

            // ShowCube rebinds the new state and keeps buffers for identical coordinates.
            bool reclaim=HasLargePuzzle;
            Cube=loaded;
            BindCube(Cube);
            SetPuzzlePath(path);
            RecordingMacroStatus=OldRecMacroStatus=REC_MACRO_NONE;
            ClearPendingStructuredMacroState();
            StructuredRecorder.Cancel();
            NClicks=0; ClickQual=true;
            LRevStack=0;
            qSolved=Cube.CheckCube();
            SetDim(Cube.D);
            SetSize(Cube.N);
            UpdateOrbitChips();
            ShowCube(reclaim);
            dxControl2.ParkCamera(true);

            // On startup the constructor initializes Macros after loading settings.
            if(Macros!=null && !Macros.CheckSize(Cube.D,Cube.N)) {
                Macros=new CMacroFile(Cube.D,Cube.N);
                InitMacroList();
            }
            EnsureStructuredMacrosMatchCurrentSize();
            return true;
        }

        private void mi_Save_Click(object sender,EventArgs e) {
            if(m_FileName==null) SavePuzzleAs(false);
            else SavePuzzle(m_FileName,false);
        }

        private void mi_SaveAs_Click(object sender,EventArgs e) {
            SavePuzzleAs(false);
        }

        private void mi_SaveStripMarkersAs_Click(object sender,EventArgs e) {
            SavePuzzleAs(true);
        }

        void SavePuzzleAs(bool stripMarkers) {
            using(SaveFileDialog sf=new SaveFileDialog()) {
                sf.RestoreDirectory=true;
                sf.DefaultExt=".log";
                sf.Filter="MC7D Log file (*.log)|*.log";
                if(sf.ShowDialog()==DialogResult.OK) SavePuzzle(sf.FileName,stripMarkers);
            }
        }

        void SavePuzzle(string path,bool stripMarkers) {
            if(m_Timer.Enabled) Cube.CTime=DateTime.Now.Ticks-m_TStart;
            string error;
            if(!Cube.TrySave(path,stripMarkers,out error)) {
                MessageBox.Show("Cannot save file "+path+"\r\n\r\n"+error,"MC7D",
                    MessageBoxButtons.OK,MessageBoxIcon.Error);
                return;
            }
            // A stripped log is an export, not the new save target.
            if(!stripMarkers) SetPuzzlePath(path);
        }

        private void mi_Exit_Click(object sender,EventArgs e) {
            if(!SettingsSaved) {
                SaveSettings("MC7D_settings.txt");
                SaveKeybinds("MC7D_keybinds.txt");
                SettingsSaved =true;
            }
            Application.Exit();
        }

        private void Form1_FormClosing(object sender,FormClosingEventArgs e) {
            if(!SettingsSaved) {
                SaveSettings("MC7D_settings.txt");
                SaveKeybinds("MC7D_keybinds.txt");
                SettingsSaved =true;
            }
            Keybindings.ExecuteMacroById = null;
        }

        void SaveSettings(string fn) {
            try {
                StreamWriter sw=new StreamWriter(fn);
                sw.NewLine="\r\n";
                sw.WriteLine("MC7D Settings");
                sw.WriteLine("Size {0} {1}",GetDim(),GetSize());
                sw.WriteLine("BlockSize {0:F2}",Cube7D.BSize);
                sw.WriteLine("StickerSize {0:F2}",Cube7D.SSize);
                sw.WriteLine("FaceSeparation {0:F2}",Cube7D.FSep);
                sw.WriteLine("Perspective {0:F2}",Cube7D.FExt);
                string ln="Colors";
                for(int i=1;i<=14;i++) ln+=" "+CubeObj.Colors[i];
                sw.WriteLine(ln);
                sw.WriteLine("ClickMode {0}",ClickMode+1);
                sw.WriteLine("HighlightMode {0}", (int)cb_HighlightByColors.CheckState);
                sw.WriteLine("MaskStickers {0}",MaskStickers ? "T" : "F");
                sw.WriteLine("DiffLight {0}",DiffLight);
                sw.WriteLine("SpecLight {0}",SpecLight);
                sw.WriteLine("Transparency {0}",CubeObj.Transparency);
                sw.WriteLine("QuickMacro {0}",m_cbQuickMacro.Checked ? "T" : "F");
                if(m_FileName!=null) sw.WriteLine("FileName "+m_FileName);
                sw.Close();
            } catch { }
        }

        void LoadSettings(string fn) {
            string lastFile=null;
            try {
                if(File.Exists(fn))
                using(StreamReader sr=new StreamReader(fn)) {
                    // A bad header should skip the settings, not puzzle initialization.
                    bool validHeader=sr.ReadLine()=="MC7D Settings";
                    string ln;
                    while(validHeader && (ln=sr.ReadLine())!=null) {
                        string[] pars=ln.Split(' ');
                        switch(pars[0]) {
                            case "Size":
                                SetDim(int.Parse(pars[1]));
                                SetSize(int.Parse(pars[2]));
                                break;
                            case "BlockSize":
                                Cube7D.BSize=double.Parse(pars[1]); break;
                            case "StickerSize":
                                Cube7D.SSize=double.Parse(pars[1]); break;
                            case "FaceSeparation":
                                Cube7D.FSep=double.Parse(pars[1]); break;
                            case "Perspective":
                                Cube7D.FExt=double.Parse(pars[1]); break;
                            case "Colors":
                                for(int i=1;i<=14 && i<pars.Length;i++) CubeObj.Colors[i]=uint.Parse(pars[i]);
                                break;
                            case "ClickMode":
                                ClickMode=int.Parse(pars[1])-1;
                                break;
                            case "HighlightMode":
                                int highlightMode;
                                if(int.TryParse(pars[1], out highlightMode)
                                    && highlightMode >= (int)CheckState.Unchecked
                                    && highlightMode <= (int)CheckState.Indeterminate)
                                    HighlightByColorsState = (CheckState)highlightMode;
                                break;
                            case "FileName":
                                lastFile=ln.Substring(9);
                                break;
                            case "DiffLight":
                                DiffLight=int.Parse(pars[1]);
                                break;
                            case "SpecLight":
                                SpecLight=int.Parse(pars[1]);
                                break;
                            case "Transparency":
                                CubeObj.Transparency=int.Parse(pars[1]);
                                break;
                            case "MaskStickers":
                                MaskStickers = (pars[1][0]=='T');
                                break;
                            case "QuickMacro":
                                m_cbQuickMacro.Checked=(pars[1][0]=='T');
                                break;
                        }
                    }
                }
            } catch { }

            InitGeomSettings();
            SetLight();
            if(lastFile==null) NewScene();
            else if(!OpenPuzzle(lastFile)) {
                // A failed auto-open must not make Save overwrite the unreadable log.
                SetDim(7);
                SetSize(3);
                NewScene();
            }
        }

        void SaveKeybinds(string fn)
        {
            try
            {
                StreamWriter sw = new StreamWriter(fn);
                sw.NewLine = "\r\n";
                sw.WriteLine("MC7D Keybinds");
                sw.Write(Keybinds.Serialize());
                sw.WriteLine();
                sw.Close();
            }
            catch { }
        }

        void LoadKeybinds(string fn)
        {
            StreamReader sr = null;
            if (File.Exists(fn))
            {
                try
                {
                    sr = new StreamReader(fn);
                    string ln = sr.ReadLine();
                    if (ln != "MC7D Keybinds") return;

                    int idx = 1;

                    for (; ; )
                    {
                        ln = sr.ReadLine();
                        idx++;
                        if (ln == null) break;

                        Keybinds.LoadKeybindSet(ln, idx);
                    }
                }
                catch {
                }
            }
            if (sr != null)
            {
                sr.Close();
            }
        }
    }
}
