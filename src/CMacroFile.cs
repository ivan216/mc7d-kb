using System;
using System.Collections;
using System.IO;

namespace _3dedit {
    class CMacro {
        internal string Name;
        internal int NStickers;
        internal int[] Stickers;
        internal int LMacro;
        internal int[] Code;
        internal double[] Vectors;
        internal int[] Orient;
        internal static string NormalizeName(string name) {
            return name.Replace(' ','_');
        }

        internal CMacro(string name,int nstk,int[] stk,int lcode,int[] code,int from) {
            Name=NormalizeName(name);
            NStickers=nstk;
            Stickers=new int[nstk];
            Buffer.BlockCopy(stk,0,Stickers,0,nstk*4);
            int lm=0;
            for(int i=0;i<lcode;i++) if(code[from+i]>=0) lm++;
            LMacro=lm;
            Code=new int[lm];
            lm=0;
            for(int i=0;i<lcode;i++) if(code[from+i]>=0) Code[lm++]=code[from+i];
        }

    }

    class CMacroFile {
        Hashtable m_htbl;
        int Dim,Size;
        internal string FileName;

        internal CMacroFile(int d,int s) {
            m_htbl=new Hashtable();
            FileName=null;
            Dim=d; Size=s;
        }

        internal bool CheckSize(int d,int s) {
            return d==Dim && s==Size;
        }


        internal void AddMacro(CMacro x) {
            if(m_htbl.ContainsKey(x.Name)) m_htbl[x.Name]=x;
            else m_htbl.Add(x.Name,x);
        }
        internal string[] GetNamesList() {
            return (string[])(new ArrayList(m_htbl.Keys).ToArray(typeof(string)));
        }
        internal CMacro GetMacro(string name) { return (CMacro)m_htbl[name]; }

        internal void Delete(string name) {
            m_htbl.Remove(name);
        }
        internal bool Rename(string oldname,string newname) {
            newname=CMacro.NormalizeName(newname);
            if(oldname==newname) return true;
            if(m_htbl.ContainsKey(newname)) return false;
            CMacro m=(CMacro)m_htbl[oldname];
            m.Name=newname;
            m_htbl.Remove(oldname);
            m_htbl.Add(newname,m);
            return true;
        }

        internal void SaveAs(string fn) {
            AtomicFile.Write(fn,WriteMacros);
            FileName=fn;
        }

        void WriteMacros(StreamWriter sw) {
            sw.NewLine="\r\n";
            sw.WriteLine("MC7D Macro File");
            sw.WriteLine("{0} {1} {2}",Dim,Size,m_htbl.Count);
            foreach(CMacro m in m_htbl.Values) {
                sw.WriteLine("{0} {1} {2}",m.Name,m.NStickers,m.LMacro);
                if(m.Vectors!=null) {
                    string sv="#Dir";
                    for(int i=0;i<9;i++) sv+=string.Format(" {0:F4}",m.Vectors[i]);
                    for(int i=0;i<Dim;i++) sv+=string.Format(" {0}",m.Orient[i]);
                    sw.WriteLine(sv);
                }
                for(int i=0;i<m.NStickers;i++) sw.Write("{0} ",m.Stickers[i]);
                sw.WriteLine();
                for(int j=0;j<m.LMacro;j++) {
                    sw.Write("{0} ",m.Code[j]);
                    if(j%16==15 || j==m.LMacro-1) sw.WriteLine();
                }
            }
        }

        static string ReadRequiredLine(StreamReader sr) {
            string line=sr.ReadLine();
            if(line==null) throw new InvalidDataException("Incomplete macro file.");
            return line;
        }

        internal CMacroFile(string fn){
            using(StreamReader sr=new StreamReader(fn)) {
                if(sr.ReadLine()!="MC7D Macro File")
                    throw new InvalidDataException("Invalid MC7D macro file header.");
                string ln=ReadRequiredLine(sr);
                string[] ss=ln.Split(' ');
                if(ss.Length<3) throw new InvalidDataException("Missing macro file dimensions or count.");
                Dim=int.Parse(ss[0]);
                Size=int.Parse(ss[1]);
                int nm=int.Parse(ss[2]);
                if(nm<0) throw new InvalidDataException("Invalid macro count.");
                m_htbl=new Hashtable();
                for(int i=0;i<nm;i++) {
                    ln=ReadRequiredLine(sr);
                    // Older versions allowed spaces when renaming. Read both counts from the end.
                    ss=ln.TrimEnd().Split(' ');
                    if(ss.Length<3) throw new InvalidDataException("Invalid macro header.");
                    string name=string.Join(" ",ss,0,ss.Length-2);
                    int nstk=int.Parse(ss[ss.Length-2]);
                    int lm=int.Parse(ss[ss.Length-1]);
                    int[] stk=new int[nstk];
                    int[] code=new int[lm];
                    double[] V=null;
                    int[] Or=null;
                    ln=ReadRequiredLine(sr);
                    ss=ln.Split(' ');
                    if(ss[0]=="#Dir") {
                        V=new double[9];
                        for(int j=0;j<9;j++) V[j]=double.Parse(ss[j+1]);
                        Or=new int[7];
                        for(int j=0;j<Dim;j++) Or[j]=int.Parse(ss[j+10]);
                        ln=ReadRequiredLine(sr);
                        ss=ln.Split(' ');
                    }
                    for(int j=0;j<nstk;j++) stk[j]=int.Parse(ss[j]);
                    int p=0;
                    while(p<lm) {
                        ln=ReadRequiredLine(sr);
                        ss=ln.Split(' ');
                        for(int j=0;j<ss.Length;j++) {
                            if(p==lm) break;
                            if(ss[j]!="") code[p++]=int.Parse(ss[j]);
                        }
                    }
                    CMacro mm=new CMacro(name,nstk,stk,lm,code,0);
                    mm.Vectors=V;
                    mm.Orient=Or;
                    if(m_htbl.ContainsKey(mm.Name))
                        throw new InvalidDataException("Duplicate macro name: "+mm.Name);
                    m_htbl.Add(mm.Name,mm);
                }
            }
            FileName=fn;
        }
    }
}
