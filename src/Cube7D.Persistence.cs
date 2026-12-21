using System;
using System.IO;

namespace _3dedit {

    public partial class Cube7D {
        public void Save(string fn) {
            SaveAtomic(fn,false);
        }

        public void SaveStripMarkers(string fn) {
            SaveAtomic(fn,true);
        }

        public bool TrySave(string fn,bool stripMarkers,out string error) {
            try {
                SaveAtomic(fn,stripMarkers);
                error=null;
                return true;
            } catch(Exception ex) {
                error=ex.Message;
                return false;
            }
        }

        void SaveAtomic(string fn,bool stripMarkers) {
            if(Cube==null || Seq==null)
                throw new InvalidOperationException("No puzzle has been initialized.");
            AtomicFile.Write(fn,writer => WriteLog(writer,stripMarkers));
        }

        void WriteLog(StreamWriter sw,bool stripMarkers) {
            int length=LSeq, shuffle=LShuffle, ptr=LPtr;
            if(stripMarkers) {
                // Map history positions without allocating a second sequence.
                length=shuffle=ptr=0;
                for(int i=0;i<LSeq;i++) {
                    if(Seq[i]<0) continue;
                    if(i<LShuffle) shuffle++;
                    if(i<LPtr) ptr++;
                    length++;
                }
            }

            sw.NewLine="\r\n";
            sw.WriteLine("MC7D {0} {1} {2} {3} {4}",D,N,length,shuffle,ptr);
            char[] line=new char[256];
            int p=0;
            for(int i=0;i<NC;i++) {
                int b=Cube[i];
                if(b==0) continue;
                line[p++]=(char)(b<10 ? b+0x30 : b+0x37);
                if(p==line.Length) {
                    sw.WriteLine(line);
                    p=0;
                }
            }
            if(p!=0) sw.WriteLine(line,0,p);
            sw.WriteLine("#time {0}",CTime/10000);
            sw.WriteLine("#CRC {0}",RevBit(LogChecksum(length,shuffle,ptr,stripMarkers)));
            sw.WriteLine("*");
            int index=0;
            for(int i=0;i<LSeq;i++) {
                int code=Seq[i];
                if(stripMarkers && code<0) continue;
                if(index==shuffle) sw.Write("m| ");
                if(code==-2) sw.Write("m[ ");
                else if(code==-1) sw.Write("m] ");
                else sw.Write("{0} ",code);
                if(++index%16==0) sw.WriteLine();
            }
            if(index%16!=0) sw.WriteLine();
        }

        ulong LogChecksum(int length,int shuffle,int ptr,bool stripMarkers) {
            CSum=0;
            AddCSum(D); AddCSum(N); AddCSum(length); AddCSum(shuffle); AddCSum(ptr);
            AddCSum(CTime/10000);
            for(int i=0;i<LSeq;i++) if(!stripMarkers || Seq[i]>=0) AddCSum(Seq[i]);
            return CSum;
        }

        ulong CSum;
        void AddCSum(long m) {
            CSum=CSum*0x12345675+(ulong)m;
        }
        ulong RevBit(ulong x) {
            ulong y=0;
            for(int i=0;i<64;i++) {
                y=(y<<1)+(x&1);
                x>>=1;
            }
            return y;
        }

        // Keep the active puzzle intact until the entire file has been validated.
        public static bool TryLoad(string fn,out Cube7D loaded,out string error) {
            return TryLoad(fn,null,null,out loaded,out error);
        }

        internal static bool TryLoad(string fn,Cube7D current,Action beforeResize,out Cube7D loaded,out string error) {
            try {
                loaded=new Cube7D();
                loaded.Load(fn,current,beforeResize);
                error=null;
                return true;
            } catch(Exception ex) {
                loaded=null;
                error=ex.Message;
                return false;
            }
        }

        public void Load(string fn) {
            Load(fn,null,null);
        }

        void Load(string fn,Cube7D current,Action beforeResize) {
            using(StreamReader reader=new StreamReader(fn)) {
                string line=reader.ReadLine();
                if(line==null) throw new InvalidDataException("The log is empty.");
                string[] s=line.Split(' ');
                if(s[0]=="MagicCube4D") {
                    if(beforeResize!=null) beforeResize();
                    ImportLogMC4D(reader,line);
                    return;
                }
                if(s[0]!="MC7D" || s.Length<6)
                    throw new InvalidDataException("Invalid MC7D log header.");
                int d=int.Parse(s[1]);
                int n=int.Parse(s[2]);
                int length=int.Parse(s[3]);
                int shuffle=int.Parse(s[4]);
                int ptr=int.Parse(s[5]);
                if(d<4 || d>7 || n<2 || n>MaxN)
                    throw new InvalidDataException("Unsupported puzzle size or dimension.");
                if(shuffle<0 || ptr<shuffle || length<ptr || length>reader.BaseStream.Length)
                    throw new InvalidDataException("Invalid history length or position.");
                if(current!=null && (current.N!=n || current.D!=d) && beforeResize!=null)
                    beforeResize();
                Init(n,d,current);

                // Older logs can contain zero padding between stickers.
                int p=0;
                line=String.Empty;
                for(int i=0;i<NC;i++) {
                    if(Cube[i]==0) continue;
                    while(p==line.Length) {
                        line=reader.ReadLine();
                        if(line==null) throw new InvalidDataException("Incomplete sticker data.");
                        p=0;
                        while(p<line.Length && line[p]=='0') p++;
                    }
                    char c=line[p++];
                    if(c>='1' && c<='9') Cube[i]=(byte)(c-'0');
                    else if(c>='A' && c<='E') Cube[i]=(byte)(c-'A'+10);
                    else throw new InvalidDataException("Invalid sticker data.");
                    while(p<line.Length && line[p]=='0') p++;
                }

                ulong crc=0;
                bool hasTime=false;
                while((line=reader.ReadLine())!=null) {
                    if(line.StartsWith("#time ")) {
                        CTime=checked(long.Parse(line.Substring(6))*10000);
                        hasTime=true;
                    } else if(line.StartsWith("#CRC ")) crc=RevBit(ulong.Parse(line.Substring(5)));
                    if(line.Length>0 && line[0]!='#' && line[0]!='*') break;
                }

                if(Seq.Length<length) Seq=new int[checked(2*length)];
                for(int i=0;i<length;) {
                    if(line==null) throw new InvalidDataException("Incomplete twist history.");
                    foreach(string token in line.Split(' ')) {
                        if(token=="" || token=="m|") continue;
                        if(i==length) throw new InvalidDataException("Unexpected extra twists.");
                        if(token=="m[") Seq[i++]=-2;
                        else if(token=="m]") Seq[i++]=-1;
                        else {
                            int code;
                            if(!int.TryParse(token,out code))
                                throw new InvalidDataException("Invalid twist at history entry "+(i+1)+".");
                            Seq[i++]=code;
                        }
                    }
                    line=reader.ReadLine();
                }
                LSeq=length;
                LShuffle=shuffle;
                LPtr=ptr;
                NTwists=ScanTwists(shuffle,ptr);
                if(hasTime && crc!=RevBit(1234567890123456789L)
                    && crc!=LogChecksum(length,shuffle,ptr,false))
                    throw new InvalidDataException("MC7D log checksum mismatch.");
            }
        }

        void ImportLogMC4D(StreamReader reader,string header) {
            ImportMC4D imp=new ImportMC4D();
            if(!imp.ReadLog(reader,header))
                throw new InvalidDataException("Invalid or unsupported MagicCube4D log.");
            Init(imp.Size,4);
            Seq=imp.Seq;
            LSeq=LPtr=imp.LSeq;
            LShuffle=imp.LShuffle;
            Recalculate();
        }
    }

    internal static class AtomicFile {
        internal static void Write(string fn,Action<StreamWriter> write) {
            string target=Path.GetFullPath(fn);
            string temp=Path.Combine(Path.GetDirectoryName(target),Path.GetRandomFileName());
            // CreateNew ensures we only ever clean up a file we created ourselves.
            FileStream file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,
                65536,FileOptions.WriteThrough);
            try {
                using(file)
                using(StreamWriter writer=new StreamWriter(file)) {
                    write(writer);
                }
                // Never truncate or delete the original if replacement is unsupported.
                if(File.Exists(target)) File.Replace(temp,target,null);
                else File.Move(temp,target);
            } catch {
                try { File.Delete(temp); }
                catch(IOException) { }
                catch(UnauthorizedAccessException) { }
                throw;
            }
        }
    }
}
