// Requires the DirectX runtime and a desktop session. From bin\x86\Release after building:
// C:\Windows\Microsoft.NET\Framework\v3.5\csc /nologo /platform:x86 /r:mc7d.exe /r:Microsoft.DirectX.dll /r:Microsoft.DirectX.Direct3D.dll /r:Microsoft.DirectX.Direct3DX.dll ..\..\..\tests\RenderingRegression.cs
// powershell -ExecutionPolicy Bypass -File ..\..\..\SetLAA.ps1 -TargetPath .\RenderingRegression.exe
// RenderingRegression.exe 7   (or 8 / 9 on machines with sufficient memory)
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.DirectX;
using Microsoft.DirectX.Direct3D;
using _3dedit;

static class RenderingRegression {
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

    static void Run(DXControl dx,int n) {
        Cube7D cube=new Cube7D();
        cube.Init(n,7);
        byte[] cells;
        float[][] coords;
        int[] map;
        BitArray highlights;
        int count=cube.GetStickers(out cells,out map,out coords,out highlights);
        CubeObj cached=new CubeObj(),streamed=new CubeObj();
        cached.SetCoords(cells,map,coords,highlights,null,count);
        streamed.SetCoords(cells,map,coords,highlights,null,count);
        typeof(CubeObj).GetField("cacheDisabled",Private).SetValue(streamed,true);
        try {
            dx.AddMesh(cached);
            dx.ParkCamera(true);
            dx.RemoveMesh(cached);
            Compare(dx,cached,streamed,"full");
            object initial=cache.GetValue(cached);
            cube.MakeTwist(1,0,2,3);
            cached.InvalidateMesh();
            Compare(dx,cached,streamed,"twist");
            dx.Scene.Camera.CameraPosition=new Vector3(-4,6,-4);
            dx.Scene.Camera.UpVector=new Vector3(0,1,0);
            for(int i=0;i<count;i+=3) highlights[map[i]]=false;
            Compare(dx,cached,streamed,"angle and translucency");
            cached.MaskStickers=streamed.MaskStickers=true;
            Compare(dx,cached,streamed,"alternating mask");
            cube.RotateCubeByFacet(5);
            Compare(dx,cached,streamed,"recenter");
            highlights.SetAll(false);
            Compare(dx,cached,streamed,"empty mask");
            for(int i=0;i<5001;i++) highlights[map[i]]=true;
            highlights[map[count-1]]=true;
            Compare(dx,cached,streamed,"full batch, gaps and tail");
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
        } finally {
            cached.Dispose();
            streamed.Dispose();
        }
    }

    [STAThread] static void Main(string[] args) {
        using(Form window=new Form())
        using(DXControl dx=new DXControl()) {
            window.Controls.Add(dx);
            dx.Size=new System.Drawing.Size(640,480);
            IntPtr handle=window.Handle;
            handle=dx.Handle;
            if(!dx.ForceInit()) throw new Exception("DirectX initialization failed");
            Run(dx,args.Length==0 ? 7 : int.Parse(args[0]));
        }
    }
}
