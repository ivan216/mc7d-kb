using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace _3dedit
{
    public partial class Form1
    {
        bool AltHighlight=false;
        int[] NColMask;  // -1: only unhighlight, 0: normal (Indeterminate), 1: only highlight
        bool MaskStickers = false;  // true: exclude unchecked stickers from mesh (unclickable), false: only dim them
        CheckState HighlightByColorsState = CheckState.Unchecked;
        int[] FaceMask;
        Dictionary<int,CheckBox> m_orbChipMap; // orbit key -> chip checkbox
        int[] GripAxisMask = new int[8];  // index 1..7, -1=exclude, 0=neutral, 1=include
        Dictionary<int,int> m_orbitMaskCache; // reused by GetOrbitFilterMask
        int m_orbitSize, m_orbitDimension;
        int[] GripLayerNum = new int[8];  // index 1..7, layer numbers 1..N

        private bool HasSelection(int[] mask, int startIndex, int endIndex) {
            for (int i = startIndex; i <= endIndex; i++) {
                if (mask[i] != 0) return true;
            }
            return false;
        }

        private void RefreshRecenterHighlights()
        {
            // Only axis filters and the held grip depend on the current orientation.
            if (AltHighlight) return;
            if (Cube.Gripped[0] != -1 || (cb_HighlightByColors.CheckState != CheckState.Unchecked
                && HasSelection(GripAxisMask, 1, Cube.D)))
                ProcessHighLights();
        }

        private void ProcessHighLights()
        {
            AltHighlight = false;
            CheckState mode = cb_HighlightByColors.CheckState;
            bool enabled = mode != CheckState.Unchecked;
            Cube.UpdateHighlights(enabled ? FaceMask : null, mode == CheckState.Checked,
                enabled ? NColMask : null, enabled ? GetOrbitFilterMask() : null,
                enabled ? GripAxisMask : null, GripLayerNum);
        }

        private void RefreshFilterSelection()
        {
            // Disabled filters cannot change a held grip. Still dismiss a temporary mouse highlight.
            if (cb_HighlightByColors.CheckState == CheckState.Unchecked && !AltHighlight) return;
            ProcessHighLights();
            Redraw();
        }

        public void ProcessClick(MouseEventArgs e){
            dxControl2.ProcessPick(e,ETarget.TargetObject,new OnAction(mkPickObject));
        }

        int chstate(CheckState v) {
            return v==CheckState.Checked ? 1 : v==CheckState.Unchecked ? -1 : 0;
        }

        private void cb_Col1_CheckStateChanged(object sender,EventArgs e) {
            if(!m_setgeom){
                FaceMask[1]=chstate(cb_Col1.CheckState);
                FaceMask[2]=chstate(cb_Col2.CheckState);
                FaceMask[3]=chstate(cb_Col3.CheckState);
                FaceMask[4]=chstate(cb_Col4.CheckState);
                FaceMask[5]=chstate(cb_Col5.CheckState);
                FaceMask[6]=chstate(cb_Col6.CheckState);
                FaceMask[7]=chstate(cb_Col7.CheckState);
                FaceMask[8]=chstate(cb_Col8.CheckState);
                FaceMask[9]=chstate(cb_Col9.CheckState);
                FaceMask[10]=chstate(cb_Col10.CheckState);
                FaceMask[11]=chstate(cb_Col11.CheckState);
                FaceMask[12]=chstate(cb_Col12.CheckState);
                FaceMask[13]=chstate(cb_Col13.CheckState);
                FaceMask[14]=chstate(cb_Col14.CheckState);
                if(cb_HighlightByColors.CheckState!=CheckState.Unchecked){
                    ProcessHighLights();
                    Redraw();
                }
            }
        }

        private void cb_HighlightByColors_CheckedChanged(object sender,EventArgs e) {
            HighlightByColorsState = cb_HighlightByColors.CheckState;
            if(m_setgeom || Cube == null) return;
            ProcessHighLights();
            Redraw();
        }

        private void cb_MaskStickers_CheckedChanged(object sender, EventArgs e) {
            if (!m_setgeom) {
                MaskStickers = cb_MaskStickers.Checked;
                if (CubeView != null) CubeView.MaskStickers = MaskStickers;
                Redraw();
            }
        }

        private void btn_ResetHighlightSelection_Click(object sender, EventArgs e) {
            for (int i = 1; i <= 14; i++) FaceMask[i] = 0;
            for (int i = 1; i <= 7; i++) NColMask[i] = 0;
            for (int i = 1; i <= 7; i++) {
                GripAxisMask[i] = 0;
                GripLayerNum[i] = 1;
            }

            m_setgeom = true;
            cb_Col1.CheckState = CheckState.Indeterminate;
            cb_Col2.CheckState = CheckState.Indeterminate;
            cb_Col3.CheckState = CheckState.Indeterminate;
            cb_Col4.CheckState = CheckState.Indeterminate;
            cb_Col5.CheckState = CheckState.Indeterminate;
            cb_Col6.CheckState = CheckState.Indeterminate;
            cb_Col7.CheckState = CheckState.Indeterminate;
            cb_Col8.CheckState = CheckState.Indeterminate;
            cb_Col9.CheckState = CheckState.Indeterminate;
            cb_Col10.CheckState = CheckState.Indeterminate;
            cb_Col11.CheckState = CheckState.Indeterminate;
            cb_Col12.CheckState = CheckState.Indeterminate;
            cb_Col13.CheckState = CheckState.Indeterminate;
            cb_Col14.CheckState = CheckState.Indeterminate;

            cb_Show1C.CheckState = CheckState.Indeterminate;
            cb_Show2C.CheckState = CheckState.Indeterminate;
            cb_Show3C.CheckState = CheckState.Indeterminate;
            cb_Show4C.CheckState = CheckState.Indeterminate;
            cb_Show5C.CheckState = CheckState.Indeterminate;
            cb_Show6C.CheckState = CheckState.Indeterminate;
            cb_Show7C.CheckState = CheckState.Indeterminate;

            cb_GripAxis1.CheckState = CheckState.Indeterminate;
            cb_GripAxis2.CheckState = CheckState.Indeterminate;
            cb_GripAxis3.CheckState = CheckState.Indeterminate;
            cb_GripAxis4.CheckState = CheckState.Indeterminate;
            cb_GripAxis5.CheckState = CheckState.Indeterminate;
            cb_GripAxis6.CheckState = CheckState.Indeterminate;
            cb_GripAxis7.CheckState = CheckState.Indeterminate;

            nud_GripLayer1.Value = 1;
            nud_GripLayer2.Value = 1;
            nud_GripLayer3.Value = 1;
            nud_GripLayer4.Value = 1;
            nud_GripLayer5.Value = 1;
            nud_GripLayer6.Value = 1;
            nud_GripLayer7.Value = 1;

            ResetOrbitChips();

            m_setgeom = false;

            RefreshFilterSelection();
        }

        private void cb_GripAxis_CheckStateChanged(object sender, EventArgs e)
        {
            if (m_setgeom) return;
            CheckBox[] boxes = new CheckBox[] { cb_GripAxis1, cb_GripAxis2, cb_GripAxis3, cb_GripAxis4,
                                                cb_GripAxis5, cb_GripAxis6, cb_GripAxis7 };
            for (int i = 0; i < 7; i++)
                GripAxisMask[i + 1] = (boxes[i].CheckState == CheckState.Checked) ? 1
                                    : (boxes[i].CheckState == CheckState.Unchecked) ? -1 : 0;
            RefreshFilterSelection();
        }

        private void nud_GripLayer_ValueChanged(object sender, EventArgs e)
        {
            if (m_setgeom) return;
            NumericUpDown[] nuds = new NumericUpDown[] { nud_GripLayer1, nud_GripLayer2, nud_GripLayer3, nud_GripLayer4,
                                                         nud_GripLayer5, nud_GripLayer6, nud_GripLayer7 };
            for (int i = 0; i < 7; i++)
                GripLayerNum[i + 1] = (int)nuds[i].Value;
            RefreshFilterSelection();
        }

        private void cb_Show1C_CheckedChanged(object sender,EventArgs e) {
            if(!m_setgeom) {
                CheckState[] st = new CheckState[] { cb_Show1C.CheckState, cb_Show2C.CheckState, cb_Show3C.CheckState,
                                                      cb_Show4C.CheckState, cb_Show5C.CheckState, cb_Show6C.CheckState, cb_Show7C.CheckState };
                for(int i=1; i<=7; i++) {
                    NColMask[i] = (st[i-1] == CheckState.Checked) ? 1 : (st[i-1] == CheckState.Unchecked) ? -1 : 0;
                }
                RefreshFilterSelection();
            }
        }

        // Opening a log clears selections. Reset and Scramble keep the current chips.
        void UpdateOrbitChips() {
            if(m_orbChipMap==null || Cube==null) return;
            m_pnlOrbitFilters.AutoScrollPosition=Point.Empty;
            if(m_orbitSize==Cube.N && m_orbitDimension==Cube.D) {
                ResetOrbitChips();
                return;
            }

            m_pnlOrbitFilters.SuspendLayout();
            try {
                var controls=m_pnlOrbitFilters.Controls;
                while(controls.Count>0) controls[controls.Count-1].Dispose();
                m_orbChipMap.Clear();
                CreateOrbitChips();
                m_orbitSize=Cube.N;
                m_orbitDimension=Cube.D;
            } finally {
                m_pnlOrbitFilters.ResumeLayout(true);
            }
        }

        void CreateOrbitChips() {
            const int left=40, gap=8;
            int x=left, y=3, rowHeight=0, group=0;
            int panelWidth=m_pnlOrbitFilters.ClientSize.Width;
            // While layout is suspended the previous puzzle's scrollbar can still be present.
            if(m_pnlOrbitFilters.VerticalScroll.Visible) panelWidth+=SystemInformation.VerticalScrollBarWidth;
            int maxTier=(Cube.N-1)/2;
            foreach(int key in Cube.GetAllOrbitKeys()) {
                int count=Cube7D.GetStkNColsFromOrbitKey(key);
                if(count!=group) {
                    if(group!=0) y+=rowHeight+4;
                    group=count;
                    x=left;
                    rowHeight=0;
                    var label=new Label();
                    label.Text="C"+count+":";
                    label.Location=new Point(3,y);
                    label.Font=m_lblOrbitFilters.Font;
                    label.AutoSize=true;
                    label.TextAlign=ContentAlignment.MiddleLeft;
                    label.TabStop=false;
                    m_pnlOrbitFilters.Controls.Add(label);
                }

                var chip=new CheckBox();
                chip.Text=Cube7D.FormatOrbitKeyLabel(key,maxTier);
                chip.Font=m_lblOrbitFilters.Font;
                chip.ThreeState=true;
                chip.CheckState=CheckState.Indeterminate;
                chip.CheckStateChanged+=ChipOrbit_CheckStateChanged;
                chip.AutoSize=true;
                chip.TabIndex=m_orbChipMap.Count;
                m_pnlOrbitFilters.Controls.Add(chip);
                m_orbChipMap.Add(key,chip);

                // AutoSize is deferred until ResumeLayout, including on first load.
                Size size=chip.PreferredSize;
                rowHeight=Math.Max(rowHeight,size.Height+gap);
                int width=Math.Max(size.Width,30);
                if(x!=left && x+width>panelWidth) {
                    x=left;
                    y+=rowHeight;
                }
                chip.Location=new Point(x,y);
                x+=width+gap;
            }
        }

        void ChipOrbit_CheckStateChanged(object sender,EventArgs e) {
            if(m_setgeom) return;
            RefreshFilterSelection();
        }

        Dictionary<int,int> GetOrbitFilterMask() {
            if(m_orbChipMap==null || m_orbChipMap.Count==0) return null;

            m_orbitMaskCache.Clear();
            bool any=false;
            foreach(var kv in m_orbChipMap) {
                int val=0;
                switch(kv.Value.CheckState) {
                    case CheckState.Checked: val=1; any=true; break;
                    case CheckState.Unchecked: val=-1; any=true; break;
                }
                if(val!=0) m_orbitMaskCache[kv.Key]=val;
            }
            return any ? m_orbitMaskCache : null;
        }

        void ResetOrbitChips() {
            bool wasSetting=m_setgeom;
            m_setgeom=true;
            try {
                foreach(var chip in m_orbChipMap.Values)
                    chip.CheckState=CheckState.Indeterminate;
            } finally {
                m_setgeom=wasSetting;
            }
        }
    }
}
