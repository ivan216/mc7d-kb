// After building Release x86, run from the repository root in a VS Developer Command Prompt:
// csc /nologo /platform:x86 /out:bin\x86\Release\TwistRegression.exe /r:bin\x86\Release\mc7d.exe tests\TwistRegression.cs
// bin\x86\Release\TwistRegression.exe
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using _3dedit;
using Axis=_3dedit.Keybindings.Axis;

static class TwistRegression {
    static byte[] Cells(Cube7D cube) {
        byte[] cells;
        int[] map;
        float[][] coords;
        BitArray highlights;
        cube.GetStickers(out cells,out map,out coords,out highlights);
        return cells;
    }

    static int Check(int n,int dim) {
        var cube=new Cube7D();
        cube.Init(n,dim);
        byte[] cells=Cells(cube);
        // Distinguish misplaced cells even where a solved puzzle has zeroes or uniform colors.
        new Random(42).NextBytes(cells);
        byte[] before=new byte[cells.Length];
        int size=n+2, all=(1<<n)-1, count=0;
        int[] stride=new int[dim];
        stride[0]=1;
        for(int i=1;i<dim;i++) stride[i]=stride[i-1]*size;

        for(int g=0;g<dim;g++)
        for(int x=0;x<dim;x++)
        for(int y=0;y<dim;y++) {
            if(g==x || g==y || x==y) continue;
            foreach(int mask in new int[]{1,1<<(n-1),1<<(n/2),all&0x55,all}) {
                cells.CopyTo(before,0);
                cube.MakeTwist(g,x,y,mask);
                // Check each source cell against its destination independently of the cycle walk.
                for(int i=0;i<cells.Length;i++) {
                    int layer=Math.Max(1,Math.Min(n,(i/stride[g])%size));
                    int dest=i;
                    if((mask&(1<<(layer-1)))!=0) {
                        int u=(i/stride[x])%size, v=(i/stride[y])%size;
                        dest+=(size-1-v-u)*stride[x]+(u-v)*stride[y];
                    }
                    if(cells[dest]!=before[i])
                        throw new Exception(string.Format("{0}^{1} axes ({2},{3},{4}) mask {5}, cell {6}",n,dim,g,x,y,mask,i));
                }
                count++;
            }
        }
        if(Cells(cube)!=cells) throw new Exception("Renderer lost its reference to the cube");
        return count;
    }

    static void CheckSolved(Cube7D cube,int n,int dim) {
        cube.Init(n,dim);
        if(!cube.CheckCube()) throw new Exception("New puzzle not solved");
        cube.MakeTwist(0,1,2,(1<<n)-1);
        if(!cube.CheckCube()) throw new Exception("Whole-cube rotation changed solved state");

        // Move a single error through every sticker, including each face's reference.
        // Each repair must invalidate the previous mismatch, not prove the cube solved.
        byte[] cells=Cells(cube);
        for(int i=0;i<cells.Length;i++) {
            byte color=cells[i];
            if(color==0) continue;
            cells[i]=(byte)(color==1 ? 2 : 1);
            if(cube.CheckCube() || cube.CheckCube())
                throw new Exception(string.Format("Missed sticker {0} on {1}^{2}",i,n,dim));
            cells[i]=color;
        }
        if(!cube.CheckCube()) throw new Exception("Repaired puzzle not solved");
        cube.Twist(1,2,3,1);
        if(cube.CheckCube() || !cube.Undo() || !cube.CheckCube() || !cube.Redo() || cube.CheckCube())
            throw new Exception("Incorrect solved state after twist, undo or redo");
    }

    static void CheckScramble(int n,int dim) {
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var scramble=typeof(Cube7D).GetMethod("Scramble",flags);
        var recalculate=typeof(Cube7D).GetMethod("Recalculate",flags);
        var cube=new Cube7D();
        cube.Init(n,dim);
        var cells=Cells(cube);
        var map=(int[])cube.StkMap.Clone();
        var orient=(int[])cube.Orient.Clone();
        int events=0;
        cube.TwistExecuted+=delegate { events++; };

        // Recenter to -dim swaps the first and last digits and flips the new last one.
        cube.RotateCubeByFacet(-dim);
        int size=n+2, last=cells.Length/size;
        for(int i=0;i<map.Length;i++) {
            int firstDigit=map[i]%size, lastDigit=map[i]/last;
            int expected=map[i]+lastDigit-firstDigit+(size-1-firstDigit-lastDigit)*last;
            if(cells[map[i]]==0 || cube.StkMap[i]!=expected)
                throw new Exception("Incorrect recentered sticker "+i+" on "+n+"^"+dim);
        }
        cube.RotateCubeByFacet(1);

        foreach(int turns in new int[]{-1,1,2,3,4,5}) {
            if(turns!=1) cube.RotateCubeByFacet(-dim);
            cube.Grip(2,1);
            cube.partialTwist3c.step=2;
            cube.CTime=12345;
            events=0;
            scramble.Invoke(cube,new object[]{turns});
            int end=turns<0 ? 2*dim*(dim-1)*n : turns;
            if(events!=0 || cube.NTwists!=0 || cube.LPtr!=end || cube.LSeq!=end ||
               cube.LShuffle!=end || cube.Undo() || cube.Redo())
                throw new Exception("Scramble recorded as player moves or left redo history");
            if(cube.CTime!=0 || cube.Gripped[0]!=-1 || cube.partialTwist3c.step!=0 ||
               !orient.SequenceEqual(cube.Orient) || !map.SequenceEqual(cube.StkMap) || cells!=Cells(cube))
                throw new Exception("Scramble reset or renderer bindings");

            var scrambled=(byte[])cells.Clone();
            recalculate.Invoke(cube,null);
            if(!scrambled.SequenceEqual(cells)) throw new Exception("Scramble differs from log replay");

            cube.Twist(1,2,3,1);
            cube.StartMacro();
            cube.Twist(2,3,4,2);
            cube.StopMacro();
            if(events!=2 || !cube.Undo() || !cube.Undo() || cube.Undo() || cube.LPtr!=end ||
               cube.NTwists!=0 || !scrambled.SequenceEqual(cells))
                throw new Exception("Full undo did not stop at the scrambled position");
        }
    }

    static void CheckKeyRepeat() {
        var cube=new Cube7D();
        cube.Init(3,4);
        var grip=new Keybindings.Grip(Axis.X,1); // Inverted axis, held mask is 4.
        var layer=new Keybindings.Layer(2);
        var twist=new Keybindings.Twist(Axis.Y,Axis.Z);
        bool draw=false, turned=false;
        for(int i=0;i<3;i++) {
            draw=false;
            grip.OnKeyDown(ref cube,ref draw,ref turned);
            if(draw!=(i==0) || cube.Gripped[1]!=4) throw new Exception("Repeated grip");
            draw=false;
            layer.OnKeyDown(ref cube,ref draw,ref turned);
            if(draw!=(i==0) || cube.GetLayerMask()!=2) throw new Exception("Repeated layer");
            draw=turned=false;
            twist.OnKeyDown(ref cube,ref draw,ref turned);
            if(!draw || !turned || cube.NTwists!=i+1) throw new Exception("Suppressed repeated twist");
        }
        draw=false;
        layer.OnKeyUp(ref cube,ref draw,ref turned);
        if(!draw || cube.GetLayerMask()!=4) throw new Exception("Layer release after repeat");
        draw=false;
        grip.OnKeyUp(ref cube,ref draw,ref turned);
        if(!draw || cube.Gripped[0]!=-1) throw new Exception("Grip release after repeat");
    }

    static void CheckShortcuts() {
        var cube=new Cube7D();
        for(int dim=4;dim<=7;dim++) {
            cube.Init(2,dim);
            foreach(var axis in new[]{Axis.V,Axis.U,Axis.T}) {
                bool redraw=false, turned=false;
                var grip=new Keybindings.Grip(axis,1);
                grip.OnKeyDown(ref cube,ref redraw,ref turned);
                cube.UpdateHighlights(null,false,null,null,null,null);
                bool active=axis.idx<=dim;
                if(redraw!=active || cube.Gripped[0]!=(active ? axis.idx : -1) ||
                   cube.RotateCubeByGrip()!=active)
                    throw new Exception("Grip or recenter on "+axis.name+" in "+dim+"D");
                grip.OnKeyUp(ref cube,ref redraw,ref turned);
                if(cube.Gripped[0]!=-1) throw new Exception("Stuck grip");
            }
        }

        cube.Init(2,4);
        int events=0;
        cube.TwistExecuted+=delegate { events++; };
        var before=(byte[])Cells(cube).Clone();
        cube.Grip(Axis.W.idx,1);
        bool draw=false, didTwist=false;
        foreach(var action in new Keybindings.IAction[]{
            new Keybindings.Grip(Axis.V,1),
            new Keybindings.Grip(Axis.X,4),
            new Keybindings.GripTwist(Axis.V,1,Axis.X,Axis.Y),
            new Keybindings.GripTwist(Axis.Z,1,Axis.V,Axis.Y),
            new Keybindings.Twist(Axis.W,Axis.X), // W conflicts with grip and remaps to V
            new Keybindings.Twist2c(Axis.W,false),
            new Keybindings.Twist2c(Axis.X,false)
        }) {
            action.OnKeyDown(ref cube,ref draw,ref didTwist);
            action.OnKeyUp(ref cube,ref draw,ref didTwist);
            if(draw || didTwist || cube.Gripped[0]!=Axis.W.idx || cube.Gripped[1]!=1)
                throw new Exception("Unavailable binding changed held grip: "+action.Serialize());
        }
        cube.LayerOverrides.Add(new Keybindings.Layer(4)); // no third layer on a 2^4
        var twist=new Keybindings.Twist(Axis.X,Axis.Y);
        twist.OnKeyDown(ref cube,ref draw,ref didTwist);
        if(draw || didTwist || events!=0 || cube.LSeq!=0 || cube.NTwists!=0 || !before.SequenceEqual(Cells(cube)))
            throw new Exception("Invalid keyboard twist executed or recorded");
        cube.LayerOverrides.Add(new Keybindings.Layer(1));
        twist.OnKeyDown(ref cube,ref draw,ref didTwist);
        if(!draw || !didTwist || events!=1 || cube.GetLayerMask()!=1 || cube.NTwists!=1 ||
           !cube.Undo() || !before.SequenceEqual(Cells(cube)))
            throw new Exception("Valid layers lost after invalid keyboard input");
    }

    static void Main() {
        CheckKeyRepeat();
        CheckShortcuts();
        var cube=new Cube7D();
        for(int dim=7;dim>=4;dim--) CheckSolved(cube,2,dim);
        CheckSolved(cube,3,4);
        int count=Check(9,4)+Check(4,5)+Check(3,6)+Check(2,7)+Check(3,7);
        CheckScramble(9,4);
        CheckScramble(4,5);
        CheckScramble(3,6);
        CheckScramble(2,7);
        Console.WriteLine("Passed keyboard and solved checks, {0} twists and 24 scrambles",count);
    }
}
