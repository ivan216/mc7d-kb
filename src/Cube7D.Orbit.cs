using System;
using System.Collections.Generic;

namespace _3dedit {

    public partial class Cube7D {
        // A repeated absolute coordinate or a zero allows either parity. There
        // are only N/2 distinct nonzero magnitudes, including the outer layer.
        bool IsChiralOrbit(int sig) {
            if(OrbitKind==null || (sig&7)!=1) return false;
            for(int tier=1;tier<N/2;tier++)
                if(((sig>>(3*tier))&7)>1) return false;
            // On odd cubes the deepest tier is the center (coordinate zero).
            return N%2==0 || (sig>>(3*(N/2)))==0;
        }

        void InitOrbitKinds() {
            int[] magnitudes=new int[D];
            for(int i=0;i<NC;i++) {
                if(!IsChiralOrbit(OrbitSig[i])) continue;
                // The sign of the signed permutation is invariant under twists.
                int parity=0, index=i;
                for(int axis=0;axis<D;axis++) {
                    int coord=2*(index%N2)-(N+1);
                    index/=N2;
                    if(coord<0) parity^=1;
                    int abs=Math.Abs(coord);
                    for(int prev=0;prev<axis;prev++)
                        if(magnitudes[prev]>abs) parity^=1;
                    magnitudes[axis]=abs;
                }
                OrbitKind[i]=(byte)(parity==0 ? OrbitKindPositive : OrbitKindNegative);
            }
        }

        // Distribute the D axes between sticker and inner tiers. Ascending counts
        // give the sidebar order directly: C1..CD, then tier counts, then +/-.
        public int[] GetAllOrbitKeys() {
            if(_cachedOrbitKeys==null) {
                var keys=new List<int>();
                for(int count=1;count<=D;count++)
                    AddOrbitKeys(keys,1,D-count,count);
                _cachedOrbitKeys=keys.ToArray();
            }
            return _cachedOrbitKeys;
        }

        void AddOrbitKeys(List<int> keys,int tier,int remaining,int sig) {
            if(remaining==0) {
                if(IsChiralOrbit(sig)) {
                    keys.Add(BuildOrbitKey((ushort)sig,OrbitKindPositive));
                    keys.Add(BuildOrbitKey((ushort)sig,OrbitKindNegative));
                } else keys.Add(sig);
                return;
            }
            if(tier>(N-1)/2) return;
            for(int count=0;count<=remaining;count++)
                AddOrbitKeys(keys,tier+1,remaining-count,sig+(count<<(3*tier)));
        }

        private int GetOrbitKey(int cellIndex) {
            if(OrbitKind==null) return OrbitSig[cellIndex];
            return BuildOrbitKey(OrbitSig[cellIndex], OrbitKind[cellIndex]);
        }

        public static int BuildOrbitKey(ushort orbitSig,int orbitKind) {
            return (orbitSig & OrbitSigMask) | ((orbitKind & 0x3) << OrbitKindShift);
        }

        public static ushort GetTierSigFromOrbitKey(int orbitKey) {
            return (ushort)(orbitKey & OrbitSigMask);
        }

        public static int GetOrbitKind(int orbitKey) {
            return (orbitKey & OrbitKindMask) >> OrbitKindShift;
        }

        public static int GetStkNColsFromOrbitKey(int orbitKey) {
            return orbitKey&7;
        }

        public static string FormatOrbitKeyLabel(int orbitKey, int maxTier) {
            ushort sig = GetTierSigFromOrbitKey(orbitKey);
            int[] tiers = DecodeNonStickerTiers(sig, maxTier);
            string label = "[" + string.Join(",", Array.ConvertAll(tiers, t => t.ToString())) + "]";
            int kind = GetOrbitKind(orbitKey);
            if(kind == OrbitKindPositive) return "+" + label;
            if(kind == OrbitKindNegative) return "-" + label;
            return label;
        }

        // Decode non-sticker tier counts for display: [count_1, count_2, ...]
        public static int[] DecodeNonStickerTiers(ushort sig,int maxTier) {
            int[] r=new int[maxTier];
            for(int k=1;k<=maxTier;k++) r[k-1]=(sig>>(k*3))&7;
            return r;
        }
    }
}
