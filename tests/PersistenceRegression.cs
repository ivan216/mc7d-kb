// After building Release x86, run from the repository root in a VS Developer Command Prompt:
// csc /nologo /platform:x86 /out:bin\x86\Release\PersistenceRegression.exe /r:bin\x86\Release\mc7d.exe tests\PersistenceRegression.cs
// bin\x86\Release\PersistenceRegression.exe
using System;
using System.IO;
using System.Reflection;
using _3dedit;

static class PersistenceRegression {
    static void Check(bool ok,string message) {
        if(!ok) throw new Exception(message);
    }

    static Cube7D Load(string path) {
        string error;
        Cube7D loaded;
        Check(Cube7D.TryLoad(path,out loaded,out error),error);
        Check(error==null,"Error returned for a valid log");
        return loaded;
    }

    static void Reject(string path) {
        string error;
        Cube7D loaded;
        Check(!Cube7D.TryLoad(path,out loaded,out error) && loaded==null && !String.IsNullOrEmpty(error),
            "Invalid log accepted or missing error");
    }

    // Include the scramble, reversed ranges and markers beyond the undo cursor.
    static void CheckCounts(Cube7D cube) {
        for(int from=0;from<=cube.LSeq+1;from++)
        for(int to=0;to<=cube.LSeq+1;to++) {
            int expected=0;
            for(int i=from;i<to && i<cube.LPtr;i++) if(cube.Seq[i]>=0) expected++;
            Check(cube.GetNTwists(from,to)==expected,"Twist count for ["+from+","+to+")");
        }
    }

    static void CheckMacroFile(string dir) {
        string path=Path.Combine(dir,"moves.dat"), copy=Path.Combine(dir,"copy.dat");
        // Older versions wrote raw spaces on rename. Preserve both entries on reload.
        File.WriteAllText(path,"MC7D Macro File\r\n4 3 2\r\nold name 1 1\r\n1 \r\n49 \r\nother 1 1\r\n2 \r\n73 \r\n");
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        Type type=typeof(Cube7D).Assembly.GetType("_3dedit.CMacroFile",true);
        var load=type.GetConstructor(flags,null,new Type[]{typeof(string)},null);
        var rename=type.GetMethod("Rename",flags);
        var save=type.GetMethod("SaveAs",flags);
        object file=load.Invoke(new object[]{path});
        Check(!(bool)rename.Invoke(file,new object[]{"other","old name"}),"Normalized name collision");
        Check((bool)rename.Invoke(file,new object[]{"old_name","new name"}),"Rename failed");
        save.Invoke(file,new object[]{copy});
        object reloaded=load.Invoke(new object[]{copy});
        var names=(string[])type.GetMethod("GetNamesList",flags).Invoke(reloaded,null);
        Check(names.Length==2 && Array.IndexOf(names,"new_name")>=0 && Array.IndexOf(names,"other")>=0,
            "Renamed macro file did not round trip");

        string original=File.ReadAllText(path);
        using(File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None)) {
            try {
                save.Invoke(file,new object[]{path});
                throw new Exception("Locked macro save succeeded");
            } catch(TargetInvocationException ex) {
                Check(ex.InnerException is IOException,"Wrong macro save error");
            }
        }
        Check(File.ReadAllText(path)==original && (string)type.GetField("FileName",flags).GetValue(file)==copy,
            "Failed macro save changed the original or the save target");
        File.WriteAllText(copy,"MC7D Macro File\r\n4 3 1\r\n");
        try {
            load.Invoke(new object[]{copy});
            throw new Exception("Truncated macro file accepted");
        } catch(TargetInvocationException ex) {
            Check(ex.InnerException is InvalidDataException,"Wrong macro load error");
        }
        File.Delete(path);
        File.Delete(copy);
    }

    static void Run(string dir) {
        CheckMacroFile(dir);
        string path=Path.Combine(dir,"progress.log");
        string copy=Path.Combine(dir,"copy.log");
        string error;
        Cube7D cube=new Cube7D();
        cube.Init(3,5);
        Check(cube.TrySave(path,false,out error),error);
        Check(Load(path).LSeq==0,"Empty history");

        cube.StartMacro();
        cube.Twist(1,2,3,1);
        cube.StopMacro();
        cube.LShuffle=cube.LPtr;
        cube.NTwists=0;
        cube.Twist(2,3,4,2);
        cube.StartMacro();
        cube.Twist(3,4,5,4);
        cube.StopMacro();
        cube.Undo();
        cube.CTime=1234567890000L;
        Check(cube.TrySave(path,false,out error),error);
        string original=File.ReadAllText(path);
        Check(!new Cube7D().TrySave(path,false,out error) && !String.IsNullOrEmpty(error),
            "Uninitialized puzzle overwrote a valid log");
        Cube7D loaded=Load(path);
        loaded.Save(copy);
        Check(File.ReadAllText(copy)==original,"Full log round trip");
        CheckCounts(loaded);
        Check(loaded.Redo(),"Macro redo");
        CheckCounts(loaded);
        Check(loaded.Undo() && loaded.LPtr==cube.LPtr,"Macro undo");
        Check(loaded.Undo() && !loaded.Undo() && loaded.LPtr==loaded.LShuffle &&
            loaded.NTwists==0,"Undo crossed the saved scramble boundary");
        CheckCounts(loaded);
        loaded.StartMacro();
        loaded.StartMacro();
        loaded.Twist(1,2,3,1);
        loaded.StopMacro();
        loaded.StopMacro();
        loaded.Twist(2,3,4,2);
        CheckCounts(loaded);

        cube.SaveStripMarkers(copy);
        Cube7D flat=Load(copy);
        Check(flat.LShuffle==1 && flat.LPtr==2 && flat.LSeq==3 && flat.CTime==cube.CTime,
            "Stripped history positions or time");
        Check(flat.Seq[0]==cube.Seq[1] && flat.Seq[1]==cube.Seq[3] && flat.Seq[2]==cube.Seq[5],
            "Stripped history");
        File.Delete(copy);

        // A sharing violation blocks replacement after the temporary log is complete.
        cube.Redo();
        using(File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None)) {
            foreach(bool strip in new bool[]{false,true})
                Check(!cube.TrySave(path,strip,out error) && !String.IsNullOrEmpty(error),
                    "Locked save did not fail with a reason");
        }
        Check(File.ReadAllText(path)==original,"Replacement failure changed old file");
        // Simulate a failure during serialization, before replacement.
        cube.LSeq=cube.Seq.Length+1;
        Check(!cube.TrySave(path,false,out error) && !String.IsNullOrEmpty(error),"Write failure");
        Check(Directory.GetFiles(dir).Length==1 && File.ReadAllText(path)==original,"Cleanup or old file");
        Check(Load(path).LPtr==4,"Old log no longer readable");

        Reject(copy);
        File.WriteAllText(copy,"MC7D 7 3 0 0 0\r\n123");
        Reject(copy);
        File.WriteAllText(copy,original.Replace("#time 123456789","#time 123456788"));
        Reject(copy);
        File.WriteAllText(copy,original.Substring(0,original.IndexOf("*")+1));
        Reject(copy);
        File.WriteAllText(copy,original.Replace("m[ ","bad "));
        Reject(copy);
        File.WriteAllText(copy,"MagicCube4D 1 0 1 {4,3,3} 3\r\n*\r\n0,1,1.\r\n");
        Cube7D imported=Load(copy);
        Check(imported.D==4 && imported.NTwists==imported.LPtr,"MC4D import");
        File.WriteAllText(copy,"MagicCube4D invalid\r\n");
        Reject(copy);
        File.Delete(copy);
        File.Delete(path);
    }

    static void Main() {
        string dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        Run(dir);
        Directory.Delete(dir);
        Console.WriteLine("Passed persistence checks");
    }
}
