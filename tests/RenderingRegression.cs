// Requires the DirectX runtime and a desktop session. From bin\x86\Release after building:
// C:\Windows\Microsoft.NET\Framework\v3.5\csc /nologo /platform:x86 /r:mc7d.exe /r:Microsoft.DirectX.dll /r:Microsoft.DirectX.Direct3D.dll /r:Microsoft.DirectX.Direct3DX.dll ..\..\..\tests\RenderingRegression.cs
// powershell -ExecutionPolicy Bypass -File ..\..\..\SetLAA.ps1 -TargetPath .\RenderingRegression.exe
// No arguments: switch between small, multi-batch and large puzzles.
// RenderingRegression.exe 9 7   (size and optional dimension, defaults to 7D)
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.DirectX;
using Microsoft.DirectX.Direct3D;
using _3dedit;

static class RenderingRegression {
    [DllImport("kernel32.dll")] static extern uint SetErrorMode(uint mode);
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static FieldInfo cache=typeof(CubeObj).GetField("cache",Private);

    static byte[] Frame(DXControl dx,CubeObj view) {
        dx.AddMesh(view);
        dx.Scene.Render();
        dx.RemoveMesh(view);
        using(Surface back=dx.Scene.DxDevice.GetBackBuffer(0,0,BackBufferType.Mono))
        using(Stream bitmap=SurfaceLoader.SaveToStream(ImageFileFormat.Bmp,back)) {
            bitmap.Position=0;
            return new BinaryReader(bitmap).ReadBytes((int)bitmap.Length);
        }
    }

    static void Compare(DXControl dx,CubeObj cached,CubeObj streamed,string label) {
        byte[] a=Frame(dx,cached);
        if(cache.GetValue(cached)==null) throw new Exception("Geometry cache unavailable: "+label);
        byte[] b=Frame(dx,streamed);
        if(a.Length!=b.Length) throw new Exception("Frame size: "+label);
        for(int i=0;i<a.Length;i++) if(a[i]!=b[i])
            throw new Exception("Pixel mismatch: "+label+" byte "+i);
        Console.WriteLine("Passed "+label);
    }

    static void CheckLength(object owner,string field,int expected) {
        Array array=(Array)owner.GetType().GetField(field,Private).GetValue(owner);
        if(array.Length!=expected) throw new Exception("Wrong buffer length: "+field);
    }

    static void Run(DXControl dx,CubeObj cached,CubeObj streamed,int n,int d) {
        Console.WriteLine("Testing {0}^{1}",n,d);
        Cube7D.FExt=1;
        Cube7D cube=new Cube7D();
        cube.Init(n,d);
        byte[] cells;
        float[][] coords;
        int[] map;
        BitArray highlights;
        int count=cube.GetStickers(out cells,out map,out coords,out highlights);
        cached.MaskStickers=streamed.MaskStickers=false;
        cached.SetCoords(cells,map,coords,highlights,count);
        streamed.SetCoords(cells,map,coords,highlights,count);
        if(cache.GetValue(cached)!=null) throw new Exception("Old geometry retained on switch");
        typeof(CubeObj).GetField("cacheDisabled",Private).SetValue(streamed,true);
        dx.AddMesh(cached);
        dx.ParkCamera(true);
        dx.RemoveMesh(cached);
        Compare(dx,cached,streamed,"full");
        object initial=cache.GetValue(cached);
        int capacity=Math.Min(count,5000);
        CheckLength(initial,"colorData",capacity*8);
        CheckLength(initial,"visible",capacity*36);
        CheckLength(cached,"indices",capacity*36);
        CheckLength(streamed,"vertices",capacity*8);
        cube.MakeTwist(1,0,2,3);
        Compare(dx,cached,streamed,"twist");
        cached.SetCoords(cells,map,coords,highlights,count);
        dx.Scene.Camera.CameraPosition=new Vector3(-4,6,-4);
        dx.Scene.Camera.UpVector=new Vector3(0,1,0);
        for(int i=0;i<count;i+=3) highlights[map[i]]=false;
        Compare(dx,cached,streamed,"angle and translucency");
        cached.MaskStickers=streamed.MaskStickers=true;
        Compare(dx,cached,streamed,"alternating mask");
        cube.RotateCubeByFacet(Math.Min(5,d));
        Compare(dx,cached,streamed,"recenter");
        highlights.SetAll(false);
        Compare(dx,cached,streamed,"empty mask");
        int prefix=count>5001 ? 5001 : count/2;
        for(int i=0;i<prefix;i++) highlights[map[i]]=true;
        highlights[map[count-1]]=true;
        Compare(dx,cached,streamed,"prefix, gap and tail");
        highlights.SetAll(true);
        Compare(dx,cached,streamed,"full mask");
        if(cache.GetValue(cached)!=initial) throw new Exception("Unnecessary geometry rebuild");
        Cube7D.FExt=1.5;
        cube.SetCoords();
        cached.InvalidateGeometry();
        Compare(dx,cached,streamed,"geometry refresh");
        dx.AddMesh(cached);
        if(dx.Scene.Resize3DEnvironment()!=0 || cache.GetValue(cached)!=null)
            throw new Exception("Device reset did not release cache");
        dx.RemoveMesh(cached);
        Compare(dx,cached,streamed,"after reset");
    }

    [STAThread] static void Main(string[] args) {
        SetErrorMode(0x8003);
        using(Form window=new Form())
        using(DXControl dx=new DXControl()) {
            window.Controls.Add(dx);
            dx.Size=new System.Drawing.Size(640,480);
            IntPtr handle=window.Handle;
            handle=dx.Handle;
            if(!dx.ForceInit()) throw new Exception("DirectX initialization failed");
            CubeObj cached=new CubeObj(),streamed=new CubeObj();
            try {
                if(args.Length>0) Run(dx,cached,streamed,int.Parse(args[0]),args.Length>1 ? int.Parse(args[1]) : 7);
                else {
                    Run(dx,cached,streamed,3,4);
                    Run(dx,cached,streamed,9,4); // 5,103 stickers, just over one batch.
                    Run(dx,cached,streamed,2,4); // Rebind to a smaller capacity.
                    Run(dx,cached,streamed,5,7);
                    Run(dx,cached,streamed,7,7);
                }
            } finally {
                cached.Dispose();
                streamed.Dispose();
            }
        }
    }
}
