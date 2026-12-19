// After building Release x86, run from the repository root in a VS Developer Command Prompt:
// csc /nologo /platform:x86 /out:bin\x86\Release\TwistRegression.exe /r:bin\x86\Release\mc7d.exe tests\TwistRegression.cs
// bin\x86\Release\TwistRegression.exe
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using _3dedit;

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

    static void Main() {
        int count=Check(9,4)+Check(4,5)+Check(3,6)+Check(2,7)+Check(3,7);
        CheckScramble(9,4);
        CheckScramble(4,5);
        CheckScramble(3,6);
        CheckScramble(2,7);
        Console.WriteLine("Passed {0} twists and 24 scrambles",count);
    }
}
