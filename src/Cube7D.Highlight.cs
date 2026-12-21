using System;
using System.Collections;
using System.Collections.Generic;

namespace _3dedit {

    public partial class Cube7D {
        // Absolute piece centers in the padded lattice; zero is never a center.
        // The displayed position can lag behind during a macro or skipped frames.
        int _trackedPiece, _displayedPiece;
        internal bool IsTrackingPiece { get { return _trackedPiece != 0; } }
        internal bool ShowPieceOnly { get { return IsTrackingPiece && Gripped[0] == -1; } }

        // Keep both caches independent of the renderer's HighLighted array,
        // which can also be overwritten by the tracked piece.
        BitArray _filteredMask;
        int _cachedCounts;
        Dictionary<int,int> _cachedOrbits;
        readonly int[] _cachedLayers = new int[7];
        readonly int[] _allowedLayers = new int[7];
        bool[] _allowedOrbits;
        readonly int[] _stickerOffsets = new int[7];
        BitArray _colorMask;
        bool _colorMaskValid, _cachedByPiece;
        int _cachedIncluded, _cachedExcluded;
        int _pendingLayers, _pendingGrip, _pendingDx, _pendingDy;

        // Only bits 1..D are meaningful. Ignore absent dimensions before deciding
        // whether a filter has inclusions or only exclusions.
        int ActiveDimensionBits { get { return (1 << (D + 1)) - 2; } }

        // Masks are indexed from 1. A positive entry includes, a negative one excludes.
        // Null disables that filter. The held grip applies even with the sidebar off.
        public void UpdateHighlights(int[] colors, bool byPiece, int[] cubies,
            Dictionary<int,int> orbits, int[] gripAxes, int[] gripLayers) {
            // A held grip temporarily shows the normal filtered layer instead.
            if (ShowPieceOnly) {
                ShowTrackedPiece();
                return;
            }
            _displayedPiece = 0;
            BitArray positions = GetPositionMask(cubies, orbits, gripAxes, gripLayers);
            int included, excluded;
            SelectionBits(colors, out included, out excluded);
            // Opposite face colors are seven slots apart, even on smaller puzzles.
            int validColors = ActiveDimensionBits | (ActiveDimensionBits << 7);
            included &= validColors;
            excluded &= validColors;

            HighLighted.SetAll(false);
            if ((included | excluded) == 0) {
                _colorMaskValid = false;
                HighLighted.Or(positions ?? AllStickers());
                return;
            }

            UpdateColorMask(included, excluded, byPiece);
            HighLighted.Or(_colorMask);
            if (positions != null) HighLighted.And(positions);
        }

        void UpdateColorMask(int included, int excluded, bool byPiece) {
            if (!_colorMaskValid || _cachedByPiece != byPiece ||
                _cachedIncluded != included || _cachedExcluded != excluded) {
                if (_colorMask == null) _colorMask = new BitArray(NC);
                else _colorMask.SetAll(false);
                // With exclusions alone, start from all stickers, not the current grip.
                bool light = included != 0;
                if (!light) _colorMask.Or(AllStickers());
                if (byPiece) HighlightPieces(D - 1, 0, NC / N2, 0, included, excluded, light);
                else HighlightStickers(light ? included : excluded, light);
                _cachedIncluded = included;
                _cachedExcluded = excluded;
                _cachedByPiece = byPiece;
                _colorMaskValid = true;
            } else if (_pendingLayers != 0) {
                RotateLayers(_pendingGrip, _pendingDx, _pendingDy, _pendingLayers, _colorMask);
            }
            _pendingLayers = 0;
        }

        // Defer one small twist. For macros, skipped frames or wide moves it's
        // cheaper to rebuild once at the next display than to move every bit.
        void RememberColorTwist(int grip, int dx, int dy, int layers) {
            if (!_colorMaskValid) return;
            int count = 0;
            for (int bits = layers; bits != 0; bits &= bits - 1) count++;
            // An outer layer counts twice (its adjacent sticker plane moves too).
            if (_pendingLayers != 0 || count > 3) {
                _colorMaskValid = false;
                return;
            }
            _pendingGrip = grip;
            _pendingDx = dx;
            _pendingDy = dy;
            _pendingLayers = layers;
        }

        void HighlightStickers(int colors, bool light) {
            byte[] cells = Cube;
            for (int i = 0; i < cells.Length; i++)
                if ((colors & (1 << cells[i])) != 0) _colorMask[i] = light;
        }

        static void SelectionBits(int[] mask, out int included, out int excluded) {
            included = excluded = 0;
            if (mask == null) return;
            for (int i = 1; i < mask.Length; i++) {
                if (mask[i] > 0) included |= 1 << i;
                if (mask[i] < 0) excluded |= 1 << i;
            }
        }

        BitArray AllStickers() {
            if (_stickerMask == null) {
                _stickerMask = new BitArray(NC);
                for (int i = 0; i < NC; i++)
                    if (Cube[i] != 0) _stickerMask[i] = true;
            }
            return _stickerMask;
        }

        BitArray GetPositionMask(int[] cubies, Dictionary<int,int> orbits, int[] gripAxes, int[] gripLayers) {
            int included, excluded;
            SelectionBits(cubies, out included, out excluded);
            // An included orbit also selects its count unless explicitly excluded.
            int orbitCounts = 0;
            if (orbits != null) {
                foreach (var entry in orbits)
                    if (entry.Value > 0) orbitCounts |= 1 << GetStkNColsFromOrbitKey(entry.Key);
                included |= orbitCounts & ~excluded;
            }
            included &= ActiveDimensionBits;
            excluded &= ActiveDimensionBits;
            int counts = included != 0 ? included : ~excluded;
            bool hasGrip = SetAllowedLayers(gripAxes, gripLayers);
            if (!hasGrip && counts == -1 && orbits == null) return null;

            if (_filteredMask != null && MatchesPositionFilter(counts, orbits))
                return _filteredMask;

            // The form reuses and mutates its orbit dictionary, so snapshot its values.
            _cachedOrbits = orbits == null ? null : new Dictionary<int,int>(orbits);
            _cachedCounts = counts;
            _allowedLayers.CopyTo(_cachedLayers, 0);
            if (_filteredMask == null) _filteredMask = new BitArray(NC);
            else _filteredMask.SetAll(false);

            if (orbits != null) BuildOrbitLookup(orbits, counts, orbitCounts);
            FillPositions(D - 1, 0, NC / N2, orbits == null ? null : _allowedOrbits);
            return _filteredMask;
        }

        void BuildOrbitLookup(Dictionary<int,int> orbits, int counts, int orbitCounts) {
            if (_allowedOrbits == null) _allowedOrbits = new bool[(OrbitKindMask | OrbitSigMask) + 1];
            foreach (int key in GetAllOrbitKeys()) {
                int bit = 1 << GetStkNColsFromOrbitKey(key);
                int value;
                orbits.TryGetValue(key, out value);
                // Within a count with positive orbit selections, omit unselected siblings.
                bool selected = (orbitCounts & bit) != 0 ? value > 0 : value >= 0;
                _allowedOrbits[key] = (counts & bit) != 0 && selected;
            }
        }

        bool MatchesPositionFilter(int counts, Dictionary<int,int> orbits) {
            if (counts != _cachedCounts) return false;
            for (int axis = 0; axis < D; axis++)
                if (_allowedLayers[axis] != _cachedLayers[axis]) return false;

            if (orbits == null || _cachedOrbits == null) return orbits == _cachedOrbits;
            if (orbits.Count != _cachedOrbits.Count) return false;
            foreach (var entry in orbits) {
                int value;
                if (!_cachedOrbits.TryGetValue(entry.Key, out value) || value != entry.Value) return false;
            }
            return true;
        }

        bool SetAllowedLayers(int[] axes, int[] layers) {
            int all = (1 << N2) - 1;
            for (int i = 0; i < D; i++) _allowedLayers[i] = all;
            if (axes != null) {
                for (int axis = 1; axis <= D; axis++) {
                    if (axes[axis] == 0 || layers[axis] == 0) continue;
                    int mask = NormGripMask(layers[axis]);
                    if (axis == 2 || axis == 5) mask = reverse(mask);
                    int oriented = Orient[axis - 1];
                    if (oriented > 0) mask = reverse(mask);
                    int padded = PaddedLayers(mask);
                    _allowedLayers[Math.Abs(oriented) - 1] &= axes[axis] < 0 ? ~padded : padded;
                }
            }
            int held, heldLayers;
            NormGrip(out held, out heldLayers);
            if (held != -1) _allowedLayers[held - 1] &= PaddedLayers(heldLayers);
            for (int i = 0; i < D; i++)
                if (_allowedLayers[i] != all) return true;
            return false;
        }

        // A digit on axis k spans N2^k contiguous cells. Skip rejected spans as a unit.
        void FillPositions(int axis, int start, int stride, bool[] allowedOrbits) {
            int layers = _allowedLayers[axis];
            if (axis > 0) {
                for (int k = 0; k < N2; k++, start += stride)
                    if ((layers & (1 << k)) != 0) FillPositions(axis - 1, start, stride / N2, allowedOrbits);
                return;
            }
            for (int k = 0; k < N2; k++) {
                int i = start + k;
                if ((layers & (1 << k)) == 0 || Cube[i] == 0) continue;
                bool keep = allowedOrbits != null ? allowedOrbits[GetOrbitKey(i)]
                    : (_cachedCounts & (1 << (OrbitSig[i] & 7))) != 0;
                if (keep) _filteredMask[i] = true;
            }
        }

        internal void TrackPiece(int sticker) {
            int cell = StkMap[sticker];
            int face = GetStickerFace(cell);
            int stride = Pow(N2, Math.Abs(face) - 1);
            _trackedPiece = face > 0 ? cell - stride : cell + stride;
        }

        internal void ClearPieceTracking() {
            _trackedPiece = _displayedPiece = 0;
        }

        void MoveTrackedPiece(int grip, int dx, int dy, int layers) {
            int layer = _trackedPiece / grip % N2;
            if ((layers & (1 << layer)) == 0) return;
            // Same quarter-turn as RotatePlane: (x, y) -> (N + 1 - y, x).
            int x = _trackedPiece / dx % N2;
            int y = _trackedPiece / dy % N2;
            _trackedPiece += (N + 1 - y - x) * dx + (x - y) * dy;
        }

        void ShowTrackedPiece() {
            if (_displayedPiece == _trackedPiece) return;
            if (_displayedPiece == 0) HighLighted.SetAll(false);
            else SetPieceHighlight(_displayedPiece, false);
            SetPieceHighlight(_trackedPiece, true);
            _displayedPiece = _trackedPiece;
        }

        void SetPieceHighlight(int center, bool light) {
            for (int axis = 0, v = 1; axis < D; axis++, v *= N2) {
                if (Cube[center + v] != 0) HighLighted[center + v] = light;
                if (Cube[center - v] != 0) HighLighted[center - v] = light;
            }
        }

        // Highlight all stickers belonging to pieces in the same orbit as the clicked sticker
        internal void FindStickersByOrbit(int stk) {
            ClearPieceTracking();
            HighLighted.SetAll(false);
            int targetKey=GetOrbitKey(StkMap[stk]);
            for(int i=0;i<NC;i++)
                if(Cube[i]!=0 && GetOrbitKey(i)==targetKey)
                    HighLighted[i]=true;
        }

        // A piece has a sticker one stride away on each axis where it touches a face.
        // Descending through the interior coordinates collects just those offsets.
        void HighlightPieces(int axis, int start, int stride, int count, int required, int forbidden, bool light) {
            if (axis > 0) {
                for (int k = 1; k <= N; k++) {
                    int next = count;
                    if (k == 1) _stickerOffsets[next++] = -stride;
                    if (k == N) _stickerOffsets[next++] = stride;
                    HighlightPieces(axis - 1, start + k * stride, stride / N2, next, required, forbidden, light);
                }
                return;
            }

            // The innermost row is contiguous. Interior pieces have no stickers.
            for (int x = 1; x <= N; x++) {
                int n = count;
                if (x == 1) _stickerOffsets[n++] = -1;
                if (x == N) _stickerOffsets[n++] = 1;
                if (n == 0) continue;

                int center = start + x, present = 0;
                for (int j = 0; j < n; j++)
                    present |= 1 << Cube[center + _stickerOffsets[j]];
                bool match = (present & required) == required && (present & forbidden) == 0;
                if (match != light) continue;
                for (int j = 0; j < n; j++)
                    _colorMask[center + _stickerOffsets[j]] = light;
            }
        }
    }
}
