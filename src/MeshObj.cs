using System;
using System.Drawing;
using System.Collections;
using System.Runtime.InteropServices;
using Microsoft.DirectX;
using Microsoft.DirectX.Direct3D;

namespace _3dedit {
    public class CubeObj:IDXObject {
        const int BatchSize=5000; // 8 vertices per sticker, with 16-bit indices
        // Use split geometry/color streams instead of Mesh above 256 MiB (7^7 and up).
        const int MaxMeshStickers=(256*1024*1024)/(8*28+36*2);
        GeometryCache cache;
        bool cacheDisabled;
        internal bool UsesLargeBatches { get { return nstk>MaxMeshStickers; } }
        MYVERTEX[] vertices;
        ushort[] indices;
        ArrayList Meshes;
        public static uint[] Colors=new uint[]{0xffffffff,
            0xff804000,0xff800040,0xff400080,0xff004080,0xff00C040,0xff408000,0xff404040,
            0xff8080ff,0xff00ffff,0xff80ff80,0xffffff00,0xffff8080,0xffff00ff,0xffc0c0c0};
        public static int Transparency=32;
        static readonly int[] cver=new int[] { 0,1,2,2,1,3, 0,4,1,1,4,5, 0,2,4,4,2,6, 5,4,6,5,6,7, 6,2,3,6,3,7,3,1,5,3,5,7 };

        byte[] col;
        float[][] coord;
        int[] map;
        int nstk;
        BitArray hmask;
        int[] ncolMask;
        bool maskStickers;
        public bool MaskStickers { get { return maskStickers; } set { maskStickers = value; } }

        public CubeObj() { }

        public void InvalidateMesh() {
            if(Meshes!=null) foreach(Mesh m in Meshes) m.Dispose();
            Meshes=null;
        }

        public void InvalidateGeometry() {
            InvalidateMesh();
            if(cache!=null) cache.Dirty=true;
        }

        void ReleaseCache() {
            if(cache!=null) cache.Dispose();
            cache=null;
        }

        public void Dispose() {
            CleanUp();
            vertices=null;
            indices=null;
            col=null;
            map=null;
            coord=null;
            hmask=null;
            ncolMask=null;
        }

        public void SetCoords(byte[] _col,int[] _map,float[][] _coord,BitArray _hmask,int []_ncmask,int _nstk) {
            InvalidateMesh();
            if(coord!=_coord || nstk!=_nstk) {
                ReleaseCache();
                cacheDisabled=false;
            }
            col=_col;
            map=_map;
            coord=_coord;
            nstk=_nstk;
            hmask=_hmask;
            ncolMask=_ncmask;
        }

        void SubmitBatch(Device dev,int count) {
            if(Meshes==null) {
                dev.DrawIndexedUserPrimitives(PrimitiveType.TriangleList,0,count*8,count*12,indices,true,vertices);
            } else {
                Meshes.Add(S3DirectX.Create3DMesh(dev,count*8,vertices,count*36,indices));
            }
        }

        // Stream 0 is fixed until the appearance sliders change. Stream 1 is
        // rewritten per batch; masked stickers are left out of the index buffer.
        struct GeometryVertex {
            public Vector3 Position,Normal;
        }

        sealed class GeometryCache : IDisposable {
            const int IndexBytes=36*sizeof(ushort);
            const ulong AddressReserve=768UL*1024*1024;
            VertexDeclaration declaration;
            VertexBuffer[] batches;
            VertexBuffer colors;
            IndexBuffer allIndices,visibleIndices;
            readonly int[] colorData=new int[BatchSize*8];
            readonly ushort[] visible=new ushort[BatchSize*36];
            public bool Dirty=true;

            public void Dispose() {
                if(batches!=null)
                    foreach(VertexBuffer batch in batches) if(batch!=null) batch.Dispose();
                if(colors!=null) colors.Dispose();
                if(allIndices!=null) allIndices.Dispose();
                if(visibleIndices!=null) visibleIndices.Dispose();
                if(declaration!=null) declaration.Dispose();
            }

            // DirectX allocations can exhaust the x86 address space even with
            // plenty of video memory. Leave room for loading and history growth.
            [StructLayout(LayoutKind.Explicit,Size=64)]
            struct MemoryStatus {
                [FieldOffset(0)] public int Length;
                [FieldOffset(48)] public ulong AvailableVirtual;
            }
            [DllImport("kernel32.dll")]
            static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

            public void Upload(Device dev,CubeObj cube) {
                bool create=batches==null;
                MemoryStatus status=new MemoryStatus();
                status.Length=Marshal.SizeOf(typeof(MemoryStatus));
                if(create) {
                    batches=new VertexBuffer[(cube.nstk+BatchSize-1)/BatchSize];
                    declaration=new VertexDeclaration(dev,new VertexElement[]{
                        new VertexElement(0,0,DeclarationType.Float3,DeclarationMethod.Default,DeclarationUsage.Position,0),
                        new VertexElement(0,12,DeclarationType.Float3,DeclarationMethod.Default,DeclarationUsage.Normal,0),
                        new VertexElement(1,0,DeclarationType.Color,DeclarationMethod.Default,DeclarationUsage.Color,0),
                        new VertexElement(255,0,DeclarationType.Unused,DeclarationMethod.Default,0,0)}); // D3DDECL_END
                    colors=new VertexBuffer(typeof(int),colorData.Length,dev,Usage.Dynamic|Usage.WriteOnly,VertexFormats.None,Pool.Default);
                    allIndices=new IndexBuffer(typeof(short),cube.indices.Length,dev,Usage.WriteOnly,Pool.Default);
                    allIndices.SetData(cube.indices,0,LockFlags.None);
                    visibleIndices=new IndexBuffer(typeof(short),visible.Length,dev,Usage.Dynamic|Usage.WriteOnly,Pool.Default);
                }
                GeometryVertex[] data=new GeometryVertex[BatchSize*8];
                for(int b=0;b<batches.Length;b++) {
                    if(create) {
                        if(b%32==0 && (!GlobalMemoryStatusEx(ref status) || status.AvailableVirtual<AddressReserve))
                            throw new OutOfMemoryException("Insufficient address space for geometry cache.");
                        batches[b]=new VertexBuffer(typeof(GeometryVertex),data.Length,dev,Usage.WriteOnly,VertexFormats.None,Pool.Default);
                    }
                    int start=b*BatchSize;
                    int count=Math.Min(BatchSize,cube.nstk-start);
                    for(int s=0;s<count;s++) {
                        float[] pos=cube.coord[start+s];
                        for(int i=0;i<8;i++) {
                            int v=s*8+i;
                            SetVertex(pos,i,out data[v].Position,out data[v].Normal);
                        }
                    }
                    batches[b].SetData(data,0,LockFlags.None);
                }
                Dirty=false;
            }

            int FillBatch(CubeObj cube,int start,int count,int smask) {
                int used=0,run=0;
                for(int s=0;s<count;s++) {
                    int mm=cube.map[start+s];
                    bool highlighted=cube.hmask[mm];
                    if(cube.maskStickers && !highlighted) {
                        // Copy whole runs of visible stickers, keeping the original vertex offsets.
                        if(s>run) {
                            Buffer.BlockCopy(cube.indices,run*IndexBytes,visible,used*IndexBytes,(s-run)*IndexBytes);
                            used+=s-run;
                        }
                        run=s+1;
                        continue;
                    }
                    int c=(int)Colors[cube.col[mm]];
                    if(!highlighted) c&=smask;
                    int k=s*8;
                    colorData[k]=colorData[k+1]=colorData[k+2]=colorData[k+3]=
                        colorData[k+4]=colorData[k+5]=colorData[k+6]=colorData[k+7]=c;
                }
                if(run==0) return count; // No gaps: use the shared static index buffer.
                if(run<count)
                    Buffer.BlockCopy(cube.indices,run*IndexBytes,visible,used*IndexBytes,(count-run)*IndexBytes);
                return used+count-run;
            }

            public void Draw(Device dev,CubeObj cube,ref int start) {
                int smask=(Transparency<<24)|0xffffff;
                try {
                    dev.VertexDeclaration=declaration;
                    dev.Indices=allIndices;
                    bool usingMask=false;
                    for(;start<cube.nstk;start+=BatchSize) {
                        int count=Math.Min(BatchSize,cube.nstk-start);
                        int used=FillBatch(cube,start,count,smask);
                        if(used==0) continue;
                        if(usingMask!=(used<count)) {
                            usingMask=used<count;
                            dev.Indices=usingMask ? visibleIndices : allIndices;
                        }
                        if(usingMask) visibleIndices.SetData(visible,0,LockFlags.Discard);
                        colors.SetData(colorData,0,LockFlags.Discard);
                        dev.SetStreamSource(0,batches[start/BatchSize],0,24);
                        dev.SetStreamSource(1,colors,0,4);
                        dev.DrawIndexedPrimitives(PrimitiveType.TriangleList,0,0,count*8,0,used*12);
                    }
                } finally {
                    dev.SetStreamSource(0,null,0,0);
                    dev.SetStreamSource(1,null,0,0);
                    dev.Indices=null;
                    dev.VertexFormat=MYVERTEX.Format;
                }
            }
        }

        static void SetVertex(float[] pos,int i,out Vector3 point,out Vector3 normal) {
            point.X=pos[3*i];
            point.Y=pos[3*i+1];
            point.Z=pos[3*i+2];
            float dx=point.X-pos[24],dy=point.Y-pos[25],dz=point.Z-pos[26];
            double dd=MyMath.pyth(dx,dy,dz);
            normal.X=(float)(dx/dd);
            normal.Y=(float)(dy/dd);
            normal.Z=(float)(dz/dd);
        }

        void RenderLarge(Device dev) {
            int start=0;
            if(!cacheDisabled) {
                try {
                    if(cache==null) cache=new GeometryCache();
                    if(cache.Dirty) cache.Upload(dev,this);
                    cache.Draw(dev,this,ref start);
                    return;
                } catch(DeviceLostException) {
                    return; // The scene resets and invalidates resources on recovery.
                } catch(DirectXException ex) {
                    System.Diagnostics.Trace.WriteLine(ex.Message);
                } catch(OutOfMemoryException ex) {
                    System.Diagnostics.Trace.WriteLine(ex.Message);
                }
                // Avoid retrying a failed allocation every frame. Continue at
                // the first undrawn batch so translucent faces aren't blended twice.
                ReleaseCache();
                cacheDisabled=true;
            }
            dev.VertexFormat=MYVERTEX.Format;
            BuildBatches(dev,start);
        }

        void EnsureIndices() {
            int capacity=Math.Min(nstk,BatchSize);
            if(indices==null || indices.Length<capacity*36) {
                indices=new ushort[capacity*36];
                for(int s=0;s<capacity;s++)
                    for(int i=0;i<36;i++) indices[36*s+i]=(ushort)(8*s+cver[i]);
            }
        }

        void BuildBatches(Device dev,int start) {
            int capacity=Math.Min(nstk,BatchSize);
            if(vertices==null || vertices.Length<capacity*8) vertices=new MYVERTEX[capacity*8];
            MYVERTEX[] vert=vertices;
            int smask=(Transparency<<24)|0xffffff;

            int p=0;
            for(int a=start;a<nstk;a++) {
                int mm=map[a];

                bool highlighted=hmask[mm];
                if(maskStickers && !highlighted) continue;

                int c=(int)Colors[col[mm]];
                if(!highlighted) c&=smask;

                float[] pos=coord[a];
                for(int i=0;i<8;i++) {
                    SetVertex(pos,i,out vert[8*p+i].p,out vert[8*p+i].n);
                    vert[8*p+i].dc=c;
                }
                if(++p==capacity) {
                    SubmitBatch(dev,p);
                    p=0;
                }
            }
            if(p>0) SubmitBatch(dev,p);
        }

        public void Render(S3DirectX d3dDevice) {
            if(col==null || nstk==0) return;
            d3dDevice.SetupObjectMaterial(Color.FromArgb(unchecked((int)0x10404040)));
            d3dDevice.Renderer.SetTransform(TransformType.World,Matrix.Identity);

            Device dev=d3dDevice.DxDevice;
            EnsureIndices();
            if(UsesLargeBatches) {
                RenderLarge(dev);
                return;
            }
            if(Meshes==null) {
                Meshes=new ArrayList();
                BuildBatches(dev,0);
            }
            foreach(Mesh bm in Meshes) {
                bm.DrawSubset(0);
            }
        }

        public bool GetBounds(out RPoint min,out RPoint max) {
            min=new RPoint(-1.5,-1.5,-1.5);
            max=new RPoint(1.5,1.5,1.5);
            return true;
        }

        public void CleanUp() {
            InvalidateMesh();
            ReleaseCache();
        }

        public bool NeedLightning {
            get { return true; }
        }


        int[,] c_edges=new int[,] { { 0,1 },{ 0,2 },{ 1,3 },{ 2,3 },{ 0,4 },{ 1,5 },{ 2,6 },{ 3,7 },{ 4,5 },{ 4,6 },{ 5,7 },{ 6,7 } };
        public int FindSticker(ref Vector3 pt,ref Vector3 dir) {
            if(coord==null) return -1;
            double dmin=double.MaxValue;
            int res=-1;
            double[,] M=new double[8,3];
            bool[] S=new bool[12];
            for(int i=0;i<nstk;i++) {
                int mm=map[i];
                if(maskStickers && !hmask[mm]) continue;
                double dx=coord[i][24]-pt.X,dy=coord[i][25]-pt.Y,dz=coord[i][26]-pt.Z;
                double l=dx*dir.X+dy*dir.Y+dz*dir.Z;
                if(l<0 || l>dmin) continue;
                if(MyMath.sqr(l*dir.X-dx)+MyMath.sqr(l*dir.Y-dy)+MyMath.sqr(l*dir.Z-dz)>MyMath.sqr(coord[i][27])) continue;
                for(int j=0;j<8;j++) {
                    M[j,0]=coord[i][3*j]-pt.X;
                    M[j,1]=coord[i][3*j+1]-pt.Y;
                    M[j,2]=coord[i][3*j+2]-pt.Z;
                }
                for(int j=0;j<12;j++) {
                    int a=c_edges[j,0],b=c_edges[j,1];
                    S[j]=(M[a,0]*(M[b,1]*dir.Z-M[b,2]*dir.Y)+M[a,1]*(M[b,2]*dir.X-M[b,0]*dir.Z)+M[a,2]*(M[b,0]*dir.Y-M[b,1]*dir.X))>0;
                }
                if((S[0]&&S[2]&&!S[3]&&!S[1]) || (S[0]&&S[5]&&!S[8]&&!S[4]) || (S[1]&&S[6]&&!S[9]&&!S[4])||
                    (S[8]&&S[10]&&!S[11]&&!S[9]) || (S[3]&&S[7]&&!S[11]&&!S[6]) || (S[2]&&S[7]&&!S[10]&&!S[5])||
                    (!S[0]&&!S[2]&&S[3]&&S[1]) || (!S[0]&&!S[5]&&S[8]&&S[4]) || (!S[1]&&!S[6]&&S[9]&&S[4])||
                    (!S[8]&&!S[10]&&S[11]&&S[9]) || (!S[3]&&!S[7]&&S[11]&&S[6]) || (!S[2]&&!S[7]&&S[10]&&S[5])) {
                    res=i; dmin=l;
                }
            }
            return res;
        }

    }

}
