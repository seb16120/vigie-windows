using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace VeilleExplorateur {
// Only cached Windows mappings are queried here. No volume is opened for identification.
sealed class VolumeId {
    internal string Letter,Volume,Partition,Disk,Model;
    internal bool Denied;
    internal string Rule(bool deny){
        return String.Join(" ",deny?"-":"+",Letter,Volume,Partition,Disk);
    }
    internal bool Conflicts(VolumeId b){
        return Letter==b.Letter||Volume==b.Volume||Partition==b.Partition||Disk==b.Disk;
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
    static extern uint QueryDosDevice(string name,IntPtr buffer,uint count);
    static string[] Names(string s){
        IntPtr p=Marshal.AllocHGlobal(131072);
        try{
            uint n=QueryDosDevice(s,p,65536);
            if(n==0)return new string[0];
            return Marshal.PtrToStringUni(p,(int)n).Split(new[]{'\0'},StringSplitOptions.RemoveEmptyEntries);
        }finally{Marshal.FreeHGlobal(p);}
    }
    internal bool Current(){
        string target=Names(Letter).FirstOrDefault();
        return target!=null&&Regex.IsMatch(target,@"^\\Device\\HarddiskVolume[0-9]+$")&&
            Names("Volume{"+Volume+"}").FirstOrDefault()==target;
    }
    static string Hash(byte[] bytes){
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
    }
    // Cached Windows x64 drive layout. Unknown formats must never grant access.
    static bool ContainsPartition(byte[] table,byte[] id){
        if(table==null||table.Length<48)return false;
        int style=BitConverter.ToInt32(table,0),count=BitConverter.ToInt32(table,4);
        const int stride=144;
        if(count<=0||table.Length!=48L+(long)stride*count)return false;
        bool gpt=style==1&&id.Length==24&&Encoding.ASCII.GetString(id,0,8)=="DMIO:ID:";
        bool mbr=style==0&&id.Length==12&&id.Take(4).SequenceEqual(table.Skip(8).Take(4));
        for(int i=0;i<count;i++){
            int pos=48+stride*i;
            if(gpt&&id.Skip(8).SequenceEqual(table.Skip(pos+48).Take(16)))return true;
            if(mbr&&id.Skip(4).SequenceEqual(table.Skip(pos+8).Take(8)))return true;
        }
        return false;
    }
    static void FindDisk(VolumeId v,byte[] id){
        using(var disks=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\SCSI")){
            if(disks==null)return;
            foreach(string model in disks.GetSubKeyNames())
            using(var m=disks.OpenSubKey(model)){
                foreach(string device in m.GetSubKeyNames())
                using(var part=m.OpenSubKey(device+@"\Device Parameters\Partmgr")){
                    if(part==null||!ContainsPartition(part.GetValue("PartitionTableCache") as byte[],id))continue;
                    Guid disk;
                    if(v.Disk!=null||!Guid.TryParse(part.GetValue("DiskId") as string,out disk)||disk==Guid.Empty)
                        throw new InvalidDataException();
                    v.Disk=Hash(disk.ToByteArray());v.Model=model;
                }
            }
        }
    }
    internal static List<VolumeId> Snapshot(){
        var result=new List<VolumeId>();
        var devices=Names(null).Where(n=>Regex.IsMatch(n,@"^Volume\{[0-9A-Fa-f-]{36}\}$"))
            .ToLookup(n=>Names(n).FirstOrDefault());
        using(var cache=Registry.LocalMachine.OpenSubKey(@"SYSTEM\MountedDevices")){
            foreach(var name in cache.GetValueNames().Where(n=>Regex.IsMatch(n,@"^\\DosDevices\\[A-Z]:$"))){
                try{
                    string letter=name.Substring(name.Length-2),target=Names(letter).FirstOrDefault();
                    if(target==null||!Regex.IsMatch(target,@"^\\Device\\HarddiskVolume[0-9]+$"))continue;
                    string vol=devices[target].Single();
                    var id=cache.GetValue(name) as byte[];
                    if(id==null||(id.Length!=12&&id.Length!=24))continue;
                    var v=new VolumeId{Letter=letter,Volume=Guid.Parse(vol.Substring(6)).ToString("D"),Partition=Hash(id)};
                    FindDisk(v,id);
                    if(v.Disk!=null&&v.Current())result.Add(v);
                }catch(Exception){/* ambiguous, virtual, unavailable or unsupported */}
            }
        }
        return result.OrderBy(x=>x.Letter).ToList();
    }
    internal static int Describe(){
        var ids=Snapshot();
        Console.WriteLine("# Vigie 1 | - exclure, + autoriser | lettre, volume, partition, disque");
        foreach(var v in ids){Console.WriteLine("# "+v.Model);Console.WriteLine(v.Rule(true));}
        return ids.Count==0?1:0;
    }
}
sealed class Volumes {
    readonly Dictionary<string,VolumeId> allowed=new Dictionary<string,VolumeId>();
    internal string Summary="Recherche suspendue • vérifier Volumes.txt";
    internal bool Active{get{return allowed.Count!=0;}}
    internal int Refused,Links,Errors,Opened;
    readonly HashSet<string> openedLetters=new HashSet<string>();
    internal string Audit{get{return Summary+" • refus "+Refused+" • liens ignorés "+Links+" • ouvertures "+Opened+" ["+String.Join(" ",openedLetters.OrderBy(x=>x))+"]";}}
    // The configuration lives alongside the executable. Never resolve a
    // redirected configuration through a junction or a DOS drive alias.
    internal static Volumes Home(string dir,List<VolumeId> ids){
        var home=new Volumes();
        if(!Local(dir))return home;
        var id=ids.SingleOrDefault(x=>x.Letter==dir.Substring(0,2).ToUpperInvariant());
        if(id!=null)home.allowed.Add(id.Letter,id);
        return home;
    }
    internal static Volumes Load(string dir){
        Volumes home;
        return Load(dir,out home);
    }
    internal static Volumes Load(string dir,out Volumes home){
        home=new Volumes();
        try{
            var ids=VolumeId.Snapshot();
            home=Home(dir,ids);
            string data=home.Read(Path.Combine(dir,"Volumes.txt"),65536);
            if(data==null)return new Volumes();
            var parsed=Parse(data.Split('\n'),ids);
            return parsed.Permits(dir)?parsed:new Volumes();
        }catch(Exception){return new Volumes();}
    }
    internal static List<VolumeId> Rules(IEnumerable<string> lines){
        var rules=new List<VolumeId>();
        foreach(string raw in lines){
            string line=raw.Trim();
            if(line==""||line.StartsWith("#"))continue;
            string[] f=Regex.Split(line,@"\s+");
            Guid guid;
            if(f.Length!=5||(f[0]!="+"&&f[0]!="-")||!Regex.IsMatch(f[1],"^[A-Z]:$")||
               !Guid.TryParseExact(f[2],"D",out guid)||guid==Guid.Empty||
               !Regex.IsMatch(f[3],"^[0-9A-F]{64}$")||!Regex.IsMatch(f[4],"^[0-9A-F]{64}$"))return null;
            rules.Add(new VolumeId{Letter=f[1],Volume=guid.ToString("D"),Partition=f[3],Disk=f[4],Denied=f[0]=="-"});
        }
        return rules;
    }
    internal bool VerifiedDirectory(string dir){
        using(var handle=Open(dir,true))return handle!=null;
    }
    internal static Volumes Parse(IEnumerable<string> lines,List<VolumeId> ids){
        var rules=Rules(lines);
        var result=new Volumes();
        if(rules==null)return result;
        var blocked=rules.Where(r=>r.Denied).ToList();
        foreach(var id in ids){
            if(blocked.Any(r=>r.Conflicts(id)))continue;
            if(ids.Count(v=>v.Volume==id.Volume||v.Partition==id.Partition||v.Letter==id.Letter)!=1)continue;
            if(rules.Count(r=>r.Rule(false)==id.Rule(false))==1)result.allowed.Add(id.Letter,id);
        }
        if(result.Active)result.Summary="Autorisés  "+String.Join("  ",result.allowed.Keys)+"   •   Exclus  "+
            String.Join("  ",blocked.Select(x=>x.Letter).Concat(ids.Where(v=>!result.allowed.ContainsKey(v.Letter)).Select(v=>v.Letter)).Distinct())+"   •   Autres refusés";
        return result;
    }
    internal static bool Local(string path){
        if(String.IsNullOrEmpty(path)||path.Length<=3||!Regex.IsMatch(path,@"^[A-Za-z]:[\\/]"))return false;
        foreach(string part in path.Substring(3).Replace('/','\\').TrimEnd('\\').Split('\\')){
            if(part.Length==0||part.EndsWith(".")||part.EndsWith(" ")||part.IndexOfAny(Path.GetInvalidFileNameChars())>=0)return false;
        }
        return path.Length<32000;
    }
    internal bool Permits(string path){
        return Local(path)&&allowed.ContainsKey(path.Substring(0,2).ToUpperInvariant());
    }

    // Open only a verified volume root. Resolve the whole relative path in one
    // kernel operation, never following intermediate or final reparse points.
    [StructLayout(LayoutKind.Sequential)] struct UnicodeName{internal ushort Length,Capacity;internal IntPtr Data;}
    [StructLayout(LayoutKind.Sequential)] struct Attributes{internal int Size;internal IntPtr Root,Name;internal uint Flags;internal IntPtr Security,Qos;}
    [StructLayout(LayoutKind.Sequential)] struct Status{internal IntPtr Code,Info;}
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr security,uint disposition,uint flags,IntPtr template);
    [DllImport("ntdll.dll")]
    static extern int NtOpenFile(out SafeFileHandle h,uint access,ref Attributes attributes,out Status status,uint share,uint options);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool GetFileInformationByHandleEx(SafeFileHandle h,int kind,IntPtr output,uint bytes);
    const uint CaseInsensitive=0x40,DontReparse=0x1000,OpenReparsePoint=0x200000,Synchronous=0x20;
    const uint DirectoryOnly=1,FileOnly=64,ReadAttributes=0x80,ReadData=1,Synchronize=0x100000;
    const int FileAttributeTagInfo=9,FileFullDirectoryInfo=14;
    const int ReparsePoint=(int)FileAttributes.ReparsePoint;
    SafeFileHandle Open(string path,bool directory){
        if(!Permits(path)){Refused++;return null;}
        var id=allowed[path.Substring(0,2).ToUpperInvariant()];
        if(!id.Current()){Refused++;return null;}
        string relative=path.Substring(3).Replace('/','\\').TrimEnd('\\');
        using(var root=CreateFile(@"\\?\Volume{"+id.Volume+@"}\",ReadAttributes,7,IntPtr.Zero,3,0x02000000|OpenReparsePoint,IntPtr.Zero)){
            if(root.IsInvalid){Errors++;return null;}
            var name=new UnicodeName{Length=(ushort)(relative.Length*2),Capacity=(ushort)(relative.Length*2+2)};
            var attr=new Attributes{Size=Marshal.SizeOf(typeof(Attributes)),Root=root.DangerousGetHandle(),Flags=CaseInsensitive|DontReparse};
            name.Data=Marshal.StringToHGlobalUni(relative);
            attr.Name=Marshal.AllocHGlobal(Marshal.SizeOf(name));
            try{
                Marshal.StructureToPtr(name,attr.Name,false);
                Status status;SafeFileHandle handle;
                int rc=NtOpenFile(out handle,ReadAttributes|ReadData|Synchronize,ref attr,out status,7,
                    Synchronous|OpenReparsePoint|(directory?DirectoryOnly:FileOnly));
                if(rc!=0||handle==null||handle.IsInvalid){
                    if(handle!=null)handle.Dispose();
                    if((uint)rc==0xc000050b||(uint)rc==0xc0000279)Links++;
                    else if((uint)rc!=0xc0000034&&(uint)rc!=0xc000003a&&(uint)rc!=0xc0000103)Errors++;
                    return null;
                }
                if(!GetFileInformationByHandleEx(handle,FileAttributeTagInfo,attr.Name,8)){
                    Errors++;handle.Dispose();return null;
                }
                if((Marshal.ReadInt32(attr.Name)&ReparsePoint)!=0){Links++;handle.Dispose();return null;}
                Opened++;openedLetters.Add(id.Letter);return handle;
            }finally{Marshal.FreeHGlobal(attr.Name);Marshal.FreeHGlobal(name.Data);}
        }
    }
    [DllImport("kernel32.dll")]
    static extern bool GetFileTime(SafeFileHandle h,out long created,IntPtr access,IntPtr write);
    internal string Read(string path,int max=16777216){
        DateTime ignored;
        return Read(path,max,out ignored,false);
    }
    internal string Read(string path,int max,out DateTime created,bool needTime=true){
        created=DateTime.MinValue;
        using(var file=Open(path,false)){
            if(file==null)return null;
            long timestamp;
            if(needTime){
                if(!GetFileTime(file,out timestamp,IntPtr.Zero,IntPtr.Zero)||timestamp<=0)return null;
                try{created=DateTime.FromFileTimeUtc(timestamp);}catch(ArgumentOutOfRangeException){return null;}
            }
            using(var stream=new FileStream(file,FileAccess.Read)){
                if(stream.Length>max){Errors++;return null;}
                using(var reader=new StreamReader(stream,true))return reader.ReadToEnd();
            }
        }
    }
    // FILE_FULL_DIR_INFO contains byte lengths and a variable-length UTF-16 name.
    internal IEnumerable<string> Children(string path,bool dirs,string suffix="",string prefix=""){
        using(var directory=Open(path,true)){
            if(directory==null)yield break;
            const int size=65536;
            IntPtr data=Marshal.AllocHGlobal(size);
            try{
                while(true){
                    if(!GetFileInformationByHandleEx(directory,FileFullDirectoryInfo,data,size)){
                        if(Marshal.GetLastWin32Error()!=18)Errors++;
                        yield break;
                    }
                    int offset=0;
                    while(true){
                        int next=Marshal.ReadInt32(data,offset),attrs=Marshal.ReadInt32(data,offset+56);
                        int bytes=Marshal.ReadInt32(data,offset+60);
                        if(bytes<=0||bytes>size-offset-68||bytes%2!=0)throw new InvalidDataException();
                        string leaf=Marshal.PtrToStringUni(IntPtr.Add(data,offset+68),bytes/2);
                        if((attrs&ReparsePoint)!=0)Links++;
                        else if(leaf!="."&&leaf!=".."&&dirs==((attrs&16)!=0)&&
                            (dirs||Marshal.ReadInt64(data,offset+40)>0)&&
                            leaf.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)&&leaf.EndsWith(suffix,StringComparison.OrdinalIgnoreCase)){
                            string child=Path.Combine(path,leaf);
                            if(Local(child))yield return child;
                        }
                        if(next==0)break;
                        if(next<68+bytes||next>size-offset-68)throw new InvalidDataException();
                        offset+=next;
                    }
                }
            }finally{Marshal.FreeHGlobal(data);}
        }
    }
}
}
