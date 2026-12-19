using System;
using System.Drawing;
using System.Collections;
using Microsoft.DirectX;
using Microsoft.DirectX.Direct3D;

namespace _3dedit {
    public class CubeObj:IDXObject {
        const int BatchSize=5000; // 8 vertices per sticker, with 16-bit indices
        // A 256 MiB geometry budget keeps 6^7 and 9^6 cached, but streams 7^7 and up.
        const int MaxCachedStickers=(256*1024*1024)/(8*28+36*2);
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

        public void Dispose() {
            InvalidateMesh();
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

        void BuildBatches(Device dev) {
            int capacity=Math.Min(nstk,BatchSize);
            if(vertices==null || vertices.Length<capacity*8) {
                vertices=new MYVERTEX[capacity*8];
                indices=new ushort[capacity*36];
                for(int s=0;s<capacity;s++)
                    for(int i=0;i<36;i++) indices[36*s+i]=(ushort)(8*s+cver[i]);
            }
            MYVERTEX[] vert=vertices;
            int smask=(Transparency<<24)|0xffffff;

            int p=0;
            for(int a=0;a<nstk;a++) {
                int mm=map[a];

                bool highlighted=hmask[mm];
                if(maskStickers && !highlighted) continue;

                int c=(int)Colors[col[mm]];
                if(!highlighted) c&=smask;

                float[] pos=coord[a];
                for(int i=0;i<8;i++) {
                    float x=pos[3*i];
                    float y=pos[3*i+1];
                    float z=pos[3*i+2];
                    vert[8*p+i].p.X=x;
                    vert[8*p+i].p.Y=y;
                    vert[8*p+i].p.Z=z;
                    float dx=x-pos[24];
                    float dy=y-pos[25];
                    float dz=z-pos[26];
                    double dd=MyMath.pyth(dx,dy,dz);
                    vert[8*p+i].n.X=(float)(dx/dd);
                    vert[8*p+i].n.Y=(float)(dy/dd);
                    vert[8*p+i].n.Z=(float)(dz/dd);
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
            if(nstk>MaxCachedStickers) {
                // Leave Meshes null so each batch draws immediately, even on camera-only frames.
                dev.VertexFormat=MYVERTEX.Format;
                BuildBatches(dev);
                return;
            }
            if(Meshes==null) {
                Meshes=new ArrayList();
                BuildBatches(dev);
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
            Dispose();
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
