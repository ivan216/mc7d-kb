// Build Release x86, then run from the repository root in a VS Developer Command Prompt:
// csc /nologo /platform:x86 /out:bin\x86\Release\HighlightRegression.exe /r:bin\x86\Release\mc7d.exe tests\HighlightRegression.cs
// bin\x86\Release\HighlightRegression.exe
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using _3dedit;

class HighlightRegression {
    readonly Cube7D cube = new Cube7D();
    readonly int[] colors = new int[15], cubies = new int[8], axes = new int[8], layers = new int[8];
    readonly Dictionary<int,int> orbits = new Dictionary<int,int>();
    readonly int[] stride = new int[7];
    BitArray rendered;
    byte[] cells;
    int checks;

    // Independent reference: start at a sticker, find its piece and inspect both
    // neighbors on every axis. No traversal order, lookup tables or cached masks.
    bool MatchesColors(int i, bool byPiece) {
        if (!byPiece) {
            if (colors[cells[i]] != 0) return colors[cells[i]] > 0;
            for (int a = 1; a <= cube.D; a++)
                if (colors[a] > 0 || colors[a + 7] > 0) return false;
            return true;
        }
        int center = i;
        for (int a = 0; a < cube.D; a++) {
            int x = i / stride[a] % (cube.N + 2);
            if (x == 0) center += stride[a];
            if (x == cube.N + 1) center -= stride[a];
        }
        for (int c = 1; c <= 14; c++) {
            if (colors[c] == 0 || (c - 1) % 7 >= cube.D) continue;
            bool found = false;
            for (int a = 0; a < cube.D; a++)
                if (cells[center - stride[a]] == c || cells[center + stride[a]] == c) found = true;
            if (found != (colors[c] > 0)) return false;
        }
        return true;
    }

    int Kind(int i) {
        return cube.OrbitKind == null ? 0 : cube.OrbitKind[i];
    }

    bool MatchesOrbit(int i) {
        int key = Cube7D.BuildOrbitKey(cube.OrbitSig[i], Kind(i));
        int count = key & 7;
        if (cubies[count] < 0) return false;
        bool limited = Array.IndexOf(cubies, 1, 1, cube.D) >= 0;
        bool selectedSibling = false;
        foreach (var item in orbits) {
            if (item.Value < 0 && item.Key == key) return false;
            if (item.Value <= 0 || cubies[item.Key & 7] < 0) continue;
            if (item.Key == key) return true;
            if ((item.Key & 7) == count) selectedSibling = true;
            limited = true;
        }
        return !selectedSibling && (!limited || cubies[count] > 0);
    }

    int Layer(int i, int axis) {
        int x = i / stride[axis - 1] % (cube.N + 2);
        return Math.Max(1, Math.Min(cube.N, x));
    }

    bool MatchesGrip(int i) {
        for (int a = 1; a <= cube.D; a++) {
            if (axes[a] == 0 || layers[a] == 0) continue;
            int absolute = cube.Orient[a - 1];
            int x = Layer(i, Math.Abs(absolute));
            bool flip = (absolute > 0) ^ (a == 2 || a == 5) ^ (layers[a] < 0);
            int bit = flip ? cube.N - x : x - 1;
            bool selected = (Math.Abs(layers[a]) & (1 << bit)) != 0;
            if (selected != (axes[a] > 0)) return false;
        }
        int held, mask;
        cube.NormGrip(out held, out mask);
        return held == -1 || (mask & (1 << (Layer(i, held) - 1))) != 0;
    }

    void Check() {
        Check(false);
        Check(true);
    }

    void Check(bool byPiece) {
        // Simulate temporary mouse highlighting replacing the renderer's contents.
        rendered.SetAll(byPiece);
        cube.UpdateHighlights(colors, byPiece, cubies, orbits.Count == 0 ? null : orbits, axes, layers);
        if (rendered != cube.HighLighted) throw new Exception("Lost renderer reference");
        for (int i = 0; i < cells.Length; i++) {
            bool expected = cells[i] != 0 && MatchesOrbit(i) && MatchesGrip(i) && MatchesColors(i, byPiece);
            if (rendered[i] != expected)
                throw new Exception(string.Format("{0}^{1}, check {2}, piece={3}, cell {4}", cube.N, cube.D, checks, byPiece, i));
        }
        checks++;
    }

    void CheckColorCache(bool byPiece) {
        colors[1] = 1;
        colors[2] = -1;
        axes[1] = layers[1] = 1;
        Check(byPiece);
        cube.MakeTwist(2, 0, 1, 1);
        Check(byPiece);
        axes[1] = 0;
        Check(byPiece); // Restoring hidden positions must not lose their color matches.
        // A background click must restore the color filter at its new position,
        // even if its pending turn was hidden by the right-click selection.
        typeof(Cube7D).GetMethod("TrackPiece", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(cube, new object[] { 0 });
        cube.MakeTwist(2, 0, 1, 1);
        cube.UpdateHighlights(null, false, null, null, null, null);
        typeof(Cube7D).GetMethod("ClearPieceTracking", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(cube, null);
        Check(byPiece);
        cube.Grip(2, 1);
        Check(byPiece);
        cube.Grip(-1, 1);
        cube.MakeTwist(0, 1, 2, 2);
        Check(byPiece);
        cube.MakeTwist(1, 2, 0, 3);
        Check(byPiece);
        cube.MakeTwist(1, 2, 0, (1 << cube.N) - 1);
        Check(byPiece);
        cube.MakeTwist(2, 1, 0, 1);
        cube.MakeTwist(0, 2, 1, 1);
        Check(byPiece); // No intermediate update during a macro or skipped frame.
        cube.MakeTwist(2, 1, 0, 1);
        colors[1] = 0; // Change the filter with a twist still pending.
        Check(byPiece);
        cube.Twist(3, 1, 2, 1);
        Check(byPiece);
        if (!cube.Undo()) throw new Exception("Undo failed");
        Check(byPiece);
        if (!cube.Redo()) throw new Exception("Redo failed");
        Check(byPiece);
        // Recalculate drops the unrecorded MakeTwists, keeping only the last Twist.
        typeof(Cube7D).GetMethod("Recalculate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(cube, null);
        Check(byPiece);
        colors[2] = 0;
        Check(byPiece);
    }

    // Decode each position independently of the recursive initializer. The sign
    // product vanishes for a center coordinate or any repeated magnitude.
    void CheckInitialOrbits() {
        var keys = new HashSet<int>();
        int[] magnitudes = new int[cube.D];
        for (int i = 0; i < cells.Length; i++) {
            int faces = 0, color = 0, sig = 0, sign = 1;
            for (int a = 0; a < cube.D; a++) {
                int p = i / stride[a] % (cube.N + 2);
                if (p == 0 || p == cube.N + 1) {
                    faces++;
                    color = a + (p == 0 ? 1 : 8);
                }
                int coord = 2 * Layer(i, a + 1) - (cube.N + 1);
                magnitudes[a] = Math.Abs(coord);
                int tier = (cube.N - 1 - magnitudes[a]) / 2;
                sig += 1 << (3 * tier);
                sign *= Math.Sign(coord);
                for (int b = 0; b < a; b++) sign *= Math.Sign(magnitudes[a] - magnitudes[b]);
            }
            if (cells[i] != (faces == 1 ? color : 0) || cube.OrbitSig[i] != sig)
                throw new Exception("Initial color/signature at " + i);
            if (faces != 1) continue;
            int kind = sign == 0 ? 0 : sign > 0 ? 1 : 2;
            if (Kind(i) != kind) throw new Exception("Chirality at " + i);
            keys.Add(Cube7D.BuildOrbitKey((ushort)sig, kind));
        }
        int[] actual = cube.GetAllOrbitKeys();
        if (keys.Count != actual.Length || !keys.SetEquals(actual))
            throw new Exception("Missing, duplicate or unexpected orbit");
    }

    void CheckClickedOrbit(int[] map) {
        int sticker = cube.OrbitKind == null ? 0 : Array.FindIndex(map, i => Kind(i) != 0);
        if (sticker < 0) throw new Exception("No visible chiral sticker");
        int target = map[sticker];
        typeof(Cube7D).GetMethod("FindStickersByOrbit", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(cube, new object[] { sticker });
        for (int i = 0; i < cells.Length; i++) {
            bool expected = cells[i] != 0 && cube.OrbitSig[i] == cube.OrbitSig[target] && Kind(i) == Kind(target);
            if (rendered[i] != expected) throw new Exception("Clicked orbit at " + i);
        }
        checks++;
    }

    // Mark the selected stickers in the real lattice. RotatePlane moves these
    // labels independently of the center-coordinate shortcut used by tracking.
    void MarkPiece(int sticker) {
        int target = cube.StkMap[sticker];
        for (int i = 0; i < cells.Length; i++) {
            if (cells[i] == 0) continue;
            if (cells[i] == 15) cells[i] = 1;
            int axis = 1;
            while (axis <= cube.D && Layer(i, axis) == Layer(target, axis)) axis++;
            if (axis > cube.D) cells[i] = 15;
        }
        typeof(Cube7D).GetMethod("TrackPiece", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(cube, new object[] { sticker });
        CheckTrackedPiece();
    }

    void CheckTrackedPiece() {
        cube.UpdateHighlights(colors, true, cubies, null, axes, layers);
        for (int i = 0; i < cells.Length; i++)
            if (rendered[i] != (cells[i] == 15))
                throw new Exception(string.Format("Tracked piece {0}^{1}, step {2}, cell {3}", cube.N, cube.D, checks, i));
        checks++;
    }

    void CheckTracking() {
        MarkPiece(0);
        int all = (1 << cube.N) - 1;
        cube.Twist(1, 2, cube.D, all);
        CheckTrackedPiece();
        cube.Undo();
        CheckTrackedPiece();
        cube.Redo();
        CheckTrackedPiece();
        cube.RotateCubeByFacet(-2);
        CheckTrackedPiece();
        MarkPiece(cube.StkMap.Length / 2);
        cube.Grip(2, 1);
        Check(); // Held grip and sidebar filters take priority.
        cube.Twist(-2, 1, 3, all);
        cube.Grip(-1, 1);
        CheckTrackedPiece();
        cube.Twist(-1, cube.D, 2, all);
        CheckTrackedPiece();

        int start = cube.LPtr;
        cube.StartMacro();
        cube.Twist(-1, 2, 3, 1);
        cube.Twist(2, 3, 4, all & 5);
        cube.Twist(3, 4, 1, all);
        cube.StopMacro();
        CheckTrackedPiece();
        cube.Undo();
        CheckTrackedPiece();
        cube.Redo();
        CheckTrackedPiece();
        cube.ApplySeqReverse(start, cube.LPtr);
        CheckTrackedPiece();
        while (cube.Undo()) {}
        CheckTrackedPiece();
        while (cube.Redo()) {}
        CheckTrackedPiece();
        typeof(Cube7D).GetMethod("Scramble", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(cube, new object[] { 1 });
        Check(); // No tracking across a new scramble.
    }

    void Run(int n, int d) {
        cube.Init(n, d);
        if ((cube.OrbitKind != null) != (d == 4 && (n == 8 || n == 9)))
            throw new Exception("Unexpected OrbitKind allocation for " + n + "^" + d);
        int[] map;
        float[][] coords;
        cube.GetStickers(out cells, out map, out coords, out rendered);
        stride[0] = 1;
        for (int a = 1; a < d; a++) stride[a] = stride[a - 1] * (n + 2);
        CheckInitialOrbits();
        CheckClickedOrbit(map);
        // The previous puzzle ended with the same filter. Init must drop its mask.
        cubies[2] = 1;
        Check();
        cubies[2] = 0;
        Check();
        if (d < 7) {
            // Higher-dimensional selections must not turn a neutral or exclusion-only
            // filter into an inclusion filter, in either piece or sticker mode.
            cubies[d + 1] = 1;
            Check();
            cubies[d + 1] = 0;
            colors[d + 1] = colors[d + 8] = 1;
            Check();
            cubies[7] = 1;
            colors[1] = cubies[1] = -1;
            Check();
            colors[d + 7] = cubies[d] = 1;
            Check();
            colors[d + 1] = colors[d + 8] = colors[1] = colors[d + 7] = 0;
            cubies[7] = cubies[1] = cubies[d] = 0;
        }
        cube.MakeTwist(0, 1, 2, 1);
        foreach (int key in cube.GetAllOrbitKeys()) {
            int c = key & 7;
            orbits[key] = 1;
            Check();
            // Mutate the dictionary in place without changing the effective count.
            cubies[c] = 1;
            orbits[key] = -1;
            Check();
            orbits[key] = 1;
            cubies[c] = -1;
            Check();
            cubies[c] = 0;
            orbits[key] = -1;
            Check();
            orbits.Clear();
        }
        int[] keys = cube.GetAllOrbitKeys();
        for (int i = 0; i < keys.Length; i++) {
            orbits[keys[i]] = 1;
            if (i + 1 < keys.Length) orbits[keys[i + 1]] = -1;
            Check();
        }
        orbits.Clear();
        colors[1] = colors[2] = 1;
        colors[8] = -1;
        Check();
        cube.MakeTwist(2, 0, 1, 3);
        Check();
        colors[1] = colors[2] = 0;
        Check();
        cubies[2] = 1;
        orbits[keys[0]] = 1;
        Check();
        cube.Grip(2, 1);
        Check();
        cube.LayerOverrides.Add(new Keybindings.Layer(-1));
        Check();
        cube.Grip(-1, 1);
        cube.LayerOverrides.Clear();
        orbits.Clear();
        cubies[2] = colors[8] = 0;
        CheckColorCache(false);
        CheckColorCache(true);
        for (int a = 1; a <= d; a++) {
            axes[a] = 1;
            layers[a] = -1;
            Check();
            cube.RotateCubeByFacet(a == 1 ? -2 : a);
            Check();
            axes[a] = -1;
            layers[a] = 3;
            Check();
            axes[a] = 0;
        }
        Check();
        cubies[2] = 1;
        Check();
        CheckTracking();
    }

    static void Main() {
        var test = new HighlightRegression();
        test.Run(2, 4);
        test.Run(5, 4);
        test.Run(8, 4); // Includes chiral orbit pairs.
        test.Run(9, 4); // Also has a center tier, which cannot split.
        test.Run(4, 5);
        test.Run(3, 6);
        test.Run(3, 7);
        Console.WriteLine("Passed {0} highlight checks", test.checks);
    }
}
