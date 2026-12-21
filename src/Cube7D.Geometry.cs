using System;
using System.Collections;

namespace _3dedit {

    public partial class Cube7D {
        static int Pow(int p,int n) {
            int b=1;
            while(--n>=0) b*=p;
            return b;
        }

        public void SetCoords() {
            double b0,db,ds,ss,dS,sS;

            db=1.0/N;
            ds=db*BSize/(N2);
            ss=ds*SSize;
            b0=db*(1-BSize)/2+ds*(1-SSize)/2-0.5;
            sS=3*ss;
            dS=(db*BSize-sS)/2;

            int st0=Pow(N2,D-4),st1=st0*N*N*N,st2=st1*7;
            int u=0;
            for(int p=0;p<st2;p++) {
                int f=p/st1;
                int b=(p%st1)/st0;
                int s=p%st0;

                double x0,dx,y0,dy,z0,dz;
                x0=b0+(b%N)*db;
                y0=b0+((b/N)%N)*db;
                z0=b0+(b/N/N)*db;

                int nf=0;
                if(D<=4) {
                    x0+=dS; dx=sS;
                } else {
                    int n=s%N2;
                    x0+=n*ds; dx=ss;
                    if(n==0 || n==N+1) nf++;
                }
                if(D<=5) {
                    y0+=dS; dy=sS;
                } else {
                    int n=(s/N2)%N2;
                    y0+=n*ds; dy=ss;
                    if(n==0 || n==N+1) nf++;
                }
                if(D<=6) {
                    z0+=dS; dz=sS;
                } else {
                    int n=s/N2/N2;
                    z0+=n*ds; dz=ss;
                    if(n==0 || n==N+1) nf++;
                }

                if(nf>1) continue;
                if(nf==1) {
                    x0+=dx/8; dx*=0.75;
                    y0+=dy/8; dy*=0.75;
                    z0+=dz/8; dz*=0.75;
                } else if(D==4) {
                    x0-=dx/2; dx*=2;
                    y0-=dy/2; dy*=2;
                    z0-=dz/2; dz*=2;
                }

                float[] pos=Coord[u++];
                pos[0]=pos[6]=pos[12]=pos[18]=(float)x0;
                pos[3]=pos[9]=pos[15]=pos[21]=(float)(x0+dx);
                pos[1]=pos[4]=pos[13]=pos[16]=(float)y0;
                pos[7]=pos[10]=pos[19]=pos[22]=(float)(y0+dy);
                pos[2]=pos[5]=pos[8]=pos[11]=(float)z0;
                pos[14]=pos[17]=pos[20]=pos[23]=(float)(z0+dz);

                if(f!=0) {
                    int k=(f-1)/2,dk=2*(f&1)-1;
                    for(int i=0;i<24;i+=3) {
                        float x=pos[i+k];
                        double cf=1+(dk*x+0.5)*FExt;
                        pos[i]*=(float)cf;
                        pos[i+1]*=(float)cf;
                        pos[i+2]*=(float)cf;
                        pos[i+k]=(float)(x+dk*(1+FSep));
                    }
                }
                double xmin=pos[0],xmax=pos[0];
                double ymin=pos[1],ymax=pos[1];
                double zmin=pos[2],zmax=pos[2];
                for(int i=3;i<24;i+=3) {
                    if(pos[i]<xmin) xmin=pos[i];
                    if(pos[i]>xmax) xmax=pos[i];
                    if(pos[i+1]<ymin) ymin=pos[i+1];
                    if(pos[i+1]>ymax) ymax=pos[i+1];
                    if(pos[i+2]<zmin) zmin=pos[i+2];
                    if(pos[i+2]>zmax) zmax=pos[i+2];
                }
                pos[24]=(float)((xmax+xmin)/2);
                pos[25]=(float)((ymax+ymin)/2);
                pos[26]=(float)((zmax+zmin)/2);
                pos[27]=(float)(MyMath.pyth(zmax-zmin,ymax-ymin,xmax-xmin)/2);
            }
        }

        void InitCube() {
            ClearPieceTracking();
            _colorMaskValid=false; // Includes scramble and history recalculation.
            // Three bits per tier: up to seven axes can contribute without a carry.
            int[] tierBits=new int[N+1];
            for(int p=1;p<=N;p++) tierBits[p]=1 << (3*Math.Min(p-1,N-p));
            FillCube(D,0,0,0,tierBits);
            if(OrbitKind!=null) InitOrbitKinds();
            HighLighted.SetAll(true);
        }

        // Visit the padded lattice in storage order, sharing the higher axes' totals.
        // Color: 0 = no sticker axis yet, -1 = multiple (empty), positive = face.
        int FillCube(int axis,int start,int color,int sig,int[] tierBits) {
            if(axis>1) {
                start=FillCube(axis-1,start,color==0 ? axis : -1,sig+1,tierBits);
                for(int p=1;p<=N;p++)
                    start=FillCube(axis-1,start,color,sig+tierBits[p],tierBits);
                return FillCube(axis-1,start,color==0 ? axis+7 : -1,sig+1,tierBits);
            }

            // Write the innermost row without a recursive call per cell.
            Cube[start]=(byte)(color==0 ? 1 : 0);
            OrbitSig[start++]=(ushort)(sig+1);
            byte face=(byte)Math.Max(color,0);
            for(int p=1;p<=N;p++) {
                Cube[start]=face;
                OrbitSig[start++]=(ushort)(sig+tierBits[p]);
            }
            Cube[start]=(byte)(color==0 ? 8 : 0);
            OrbitSig[start++]=(ushort)(sig+1);
            return start;
        }

        void InitStkMap() {
            int st0=Pow(N2,D-4),st1=st0*N*N*N,st2=st1*7;
            int u=0;

            int[] buf=new int[D],disp=new int[D+1];

            for(int i=0;i<D;i++) {
                int p=Orient[i];
                if(p>0) {
                    disp[i]=Pow(N2,p-1);
                } else {
                    disp[i]=-Pow(N2,-1-p);
                    disp[D]-=disp[i]*(N+1);
                }
                DimStat[Math.Abs(p)-1]=(i+2)/3;
            }

            for(int p=0;p<st2;p++) {
                buf[0]=N+1;
                int a=p;
                if(D>4) { buf[4]=a%N2; a/=N2; }
                if(D>5) { buf[5]=a%N2; a/=N2; }
                if(D>6) { buf[6]=a%N2; a/=N2; }
                buf[1]=a%N+1; a/=N;
                buf[2]=a%N+1; a/=N;
                buf[3]=a%N+1; a/=N;

                int nf=0;
                for(int i=4;i<D;i++) {
                    if(buf[i]==0 || buf[i]==N+1) {
                        nf++; buf[0]=N;
                    }
                }
                if(nf>1) continue;

                if(a>0) {
                    int f=(a+1)/2;
                    if(a%2==0) {
                        int w=buf[f];
                        buf[f]=N+1-buf[0];
                        buf[0]=w;
                    } else {
                        int w=buf[f];
                        buf[f]=buf[0];
                        buf[0]=N+1-w;
                    }
                }
                int m=disp[D];
                for(int i=0;i<D;i++) m+=disp[i]*buf[i];
                // Blocks on the same display face differ only by a constant offset.
                // Decode the first block in full, then just the first valid sticker of each.
                int faceStart=a*NStk1;
                if(u<faceStart+NStk0) {
                    StkMap[u++]=m;
                    continue;
                }
                int delta=m-StkMap[faceStart];
                for(int i=0;i<NStk0;i++) StkMap[u++]=StkMap[faceStart+i]+delta;
                p+=st0-1-p%st0; // Skip the rest of this padded block, including holes.
            }
        }
        public int GetStickers(out byte[] col,out int[] map,out float[][] coord,out BitArray hlight) {
            col=Cube;
            map=StkMap;
            coord=Coord;
            hlight=HighLighted;
            return NStk;
        }
    }
}
