using System;
using System.Collections.Generic;
using System.Collections;
using System.Text;
using System.IO;
using System.Linq;


namespace _3dedit {
    
    public partial class Cube7D {
        public int N,D;
        public const int MaxN = 9;
        int NC,N2;
        byte[] Cube,Cube2;
        int _mismatchA=-1,_mismatchB;
        public BitArray HighLighted;
        BitArray _stickerMask; // Occupied positions stay fixed across twists.
        public ushort[] OrbitSig;
        public byte[] OrbitKind; // Null when all orbits are non-chiral.
        int[] _cachedOrbitKeys;

        const int OrbitSigMask = 0x7FFF;
        const int OrbitKindShift = 15;
        const int OrbitKindMask = 0x3 << OrbitKindShift;
        const int OrbitKindNormal = 0;
        const int OrbitKindPositive = 1;
        const int OrbitKindNegative = 2;

        int NStk;
        int NStk0,NStk1;
        float[][] Coord;
        public int[] StkMap; // sticker to Cube
        public static double FSep=0.5,FExt=1,BSize=0.8,SSize=0.6;

        public int[] Orient;  // +-side
        int[] DimStat; // 0 - center, 1 - main, 2 - secondary

        public int[] Gripped;
        public Keybindings.Twist partialTwist;
        public PartialTwist3c partialTwist3c;
        public HashSet<Keybindings.Layer> LayerOverrides;
        public event Action<int,int,int,int> TwistExecuted;

        public int[] Seq;
        public int LSeq,LPtr,LShuffle;
        public int NTwists;
        public long CTime;

        public Cube7D() { }

        static int Digit(int v,int p,int n) {
            while(--n>=0) v/=p;
            return v%p;
        }

        public void Init(int n,int d) {
            Init(n,d,null);
        }

        internal void Init(int n,int d,Cube7D previous) {
            // Only the active UI hands off its geometry. A normal public Init
            // always creates an independent set of coordinates.
            bool reuse=previous!=null && previous.N==n && previous.D==d;
            Coord=reuse ? previous.Coord : null;
            D=d; N=n; N2=N+2;
            NC=Pow(N2,d);
            Cube=new byte[NC];
            Cube2=new byte[NC];

            NStk0=Pow(N,D-4)+2*(D-4)*Pow(N,D-5);
            NStk1=NStk0*N*N*N;
            NStk=NStk1*7;

            if(Coord==null) {
                Coord=new float[NStk][];
                for(int i=0;i<NStk;i++) Coord[i]=new float[28];
                SetCoords();
            }
            StkMap=new int[NStk];
            HighLighted=new BitArray(NC);
            _stickerMask=null;
            _filteredMask=null;
            _colorMask=null;
            OrbitSig=new ushort[NC];
            OrbitKind=D<=N/2 ? new byte[NC] : null;
            _cachedOrbitKeys=null;

            Orient=new int[7];
            DimStat=new int[7];
            ResetPuzzleState();
        }

        // Scramble keeps the same lattice, geometry and position-based masks.
        void ResetPuzzleState() {
            // A new model starts with zero axes; a recentered one needs its map restored.
            bool rebuildMap=false;
            for(int i=0;i<D;i++) {
                if(Orient[i]!=i+1) rebuildMap=true;
                Orient[i]=i+1;
            }
            if(rebuildMap) InitStkMap();

            Gripped = new int[2] { -1, 1 };
            partialTwist = new Keybindings.Twist();
            partialTwist.fromAxis = null;
            partialTwist.toAxis = null;
            partialTwist3c = new PartialTwist3c();
            LayerOverrides = new HashSet<Keybindings.Layer>();

            _mismatchA=-1;
            InitCube();
            LSeq=LPtr=LShuffle=NTwists=0;
            Seq=new int[10000];
            CTime=0;
        }

        int dnorm(int v) { return v==0 ? 1 : v==N+1 ? N : v; }

        public bool CheckCube() {
            // Twists move colors, not positions. These two cells still share a face.
            if(_mismatchA>=0 && Cube[_mismatchA]!=Cube[_mismatchB]) return false;
            if(NC==0) return true;

            // (1,1,...,1) in base N2. Offsetting one digit to 0 or N+1
            // gives a reference sticker for that face, regardless of orientation.
            int corner=(NC-1)/(N2-1);
            return CheckRows(0,NC/N2,corner,-1);
        }

        // A sticker has exactly one boundary digit. Once a face is selected,
        // only descend through interior digits on the remaining axes.
        bool CheckRows(int start,int stride,int corner,int first) {
            if(stride>1) {
                int next=stride/N2;
                if(first<0 && !CheckRows(start,next,corner,corner-stride)) return false;
                for(int k=1;k<=N;k++)
                    if(!CheckRows(start+k*stride,next,corner,first)) return false;
                return first>=0 || CheckRows(start+(N+1)*stride,next,corner,corner+N*stride);
            }

            // The innermost row has either two end stickers or N contiguous ones.
            if(first<0) {
                if(Cube[start]!=Cube[corner-1]) return RecordMismatch(corner-1,start);
                if(Cube[start+N+1]!=Cube[corner+N]) return RecordMismatch(corner+N,start+N+1);
            } else {
                byte color=Cube[first];
                for(int i=start+1;i<=start+N;i++)
                    if(Cube[i]!=color) return RecordMismatch(first,i);
            }
            return true;
        }

        bool RecordMismatch(int a,int b) {
            _mismatchA=a;
            _mismatchB=b;
            return false;
        }

    }
}
