// Diagnostic local des jeux. Aucune lecture mémoire, injection, capture ou action sur le jeu.
using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Drawing;
using System.Xml.Linq;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Reflection;
[assembly:AssemblyVersion("2.1.0.0")]
[assembly:AssemblyFileVersion("2.1.0.0")]
[assembly:AssemblyProduct("Vigie pour Windows")]
[assembly:AssemblyTitle("Vigie pour Windows 2.1.0")]

namespace VeilleExplorateur {
static class ProcessNames {
    [StructLayout(LayoutKind.Sequential)]
    struct Item {public int Session,Id; public IntPtr Name,Sid;}
    [DllImport("wtsapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool WTSEnumerateProcesses(IntPtr server,int reserved,int version,out IntPtr items,out int count);
    [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr items);
    internal static Dictionary<int,string> Snapshot(){
        var names=new Dictionary<int,string>();
        IntPtr items; int count;
        if(!WTSEnumerateProcesses(IntPtr.Zero,0,1,out items,out count))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        try{
            int size=Marshal.SizeOf(typeof(Item));
            for(int i=0;i<count;i++){
                var p=(Item)Marshal.PtrToStructure(IntPtr.Add(items,size*i),typeof(Item));
                if(p.Session==Win.Session && p.Name!=IntPtr.Zero && p.Id>0)
                    names[p.Id]=Marshal.PtrToStringUni(p.Name);
            }
        }finally{WTSFreeMemory(items);}
        return names;
    }
}
class GameEvent {
    internal const string Stutter="Saccades";
    internal LeagueFrames.Drop Drop;
    internal string NearbyOverlay;
    internal bool Software;
    internal string ReportPath,Note,BrowserName;
    internal DateTime At;
    internal string App,Kind,Source,Module="",Code="";
    internal long Record;
    internal const string Crash="Plantage", Hang="Blocage", Slow="Sans réponse", Back="Reprise", Left="Fin après blocage";
    internal static bool Valid(string s){
        return !String.IsNullOrWhiteSpace(s)&&s.Length>4&&s.Length<=180&&s.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)
            &&s.IndexOfAny(Path.GetInvalidFileNameChars())<0&&!s.Any(Char.IsControl);
    }
    static string Base(string s){
        if(String.IsNullOrWhiteSpace(s))return "";
        string name=s.Substring(Math.Max(s.LastIndexOf('\\'),s.LastIndexOf('/'))+1).Trim();
        return name.Length<=180 && name.IndexOfAny(Path.GetInvalidFileNameChars())<0 && !name.Any(Char.IsControl)?name:"";
    }
    internal static GameEvent Parse(int id,string provider,string xml,DateTime time,long record){
        var fields=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        var doc=XElement.Parse(xml);
        foreach(var f in doc.Descendants().Where(x=>x.Name.LocalName=="Data" && x.Attribute("Name")!=null))
            fields[(string)f.Attribute("Name")]=f.Value;
        Func<string,string> get=key=>fields.ContainsKey(key)?fields[key]:"";
        var e=new GameEvent{At=time.ToUniversalTime(),Record=record,Source="Windows "+id};
        string app=get("AppName"),module=get("ModuleName"),code=get("ExceptionCode");
        if(id==1000 && provider=="Application Error")e.Kind=Crash;
        else if(id==1002 && provider=="Application Hang")e.Kind=Hang;
        else if(id==1001 && provider=="Windows Error Reporting"){
            string type=get("EventName").ToUpperInvariant();
            if(type=="APPCRASH"||type=="BEX"||type=="BEX64"||type=="CLR20R3")e.Kind=Crash;
            else if(type.StartsWith("APPHANG",StringComparison.Ordinal))e.Kind=Hang;
            else return null;
            app=get("P1");
            if(type=="APPCRASH"){module=get("P4");code=get("P7");}
        }else return null;
        e.App=Base(app);
        if(!Valid(e.App))return null;
        if(Browser.NameFor(e.App)!=null){
            string path=get("AppPath");
            if(String.IsNullOrEmpty(path)&&Path.IsPathRooted(app))path=app;
            if(!String.IsNullOrEmpty(path)){
                var browser=Browser.Identify(path);
                if(browser==null||!String.Equals(browser.Exe,e.App,StringComparison.OrdinalIgnoreCase))return null;
                e.BrowserName=browser.Name;
            }
        }
        e.Module=Base(module);
        if(Regex.IsMatch(code,@"^(?:0[xX])?[a-fA-F0-9]{8}$"))e.Code="0x"+code.Substring(code.Length-8).ToUpperInvariant();
        return e;
    }
    internal bool Same(GameEvent other){
        if(Kind!=other.Kind||!String.Equals(App,other.App,StringComparison.OrdinalIgnoreCase)||Record==0||other.Record==0)return false;
        if(BrowserName!=null&&other.BrowserName!=null&&BrowserName!=other.BrowserName)return false;
        if(Record==other.Record && At==other.At)return true;
        return Source!=other.Source && (Source=="Windows 1001"||other.Source=="Windows 1001")
            && Math.Abs((At-other.At).TotalSeconds)<=15 && (Code==""||other.Code==""||Code==other.Code);
    }
    internal string Pack(){
        return String.Join("\t",At.ToString("o",CultureInfo.InvariantCulture),App,Kind,Source,Module,Code,Record.ToString(CultureInfo.InvariantCulture));
    }
    internal static GameEvent Unpack(string s){
        string[] v=s.Split('\t'); DateTime dt;long n;
        if(v.Length!=7||!Valid(v[1])||!DateTime.TryParseExact(v[0],"o",CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out dt)||!long.TryParse(v[6],out n))return null;
        return new GameEvent{At=dt.ToUniversalTime(),App=v[1],Kind=v[2],Source=v[3],Module=v[4],Code=v[5],Record=n};
    }
}
class GameState {
    internal string Name;internal long Since=-1;internal bool Warned;
    internal string Step(bool exists,bool stuck,long now){
        if(!exists||!stuck){
            Since=-1;if(!Warned)return null;
            Warned=false;return exists?GameEvent.Back:GameEvent.Left;
        }
        if(Since<0)Since=now;
        if(Warned||now-Since<30000)return null;
        Warned=true;return GameEvent.Slow;
    }
}
struct GameRule {
    internal bool? Track, Mute;
    internal bool Custom{get{return Track.HasValue||Mute.HasValue;}}
    static string Tag(bool? v){return !v.HasValue?"-":(v.Value?"1":"0");}
    internal string Line(string title){return "#rule\t"+Tag(Track)+"\t"+Tag(Mute)+"\t"+title;}
    static bool? Choice(string s){return s=="-"?(bool?)null:s=="1";}
    internal static void Load(string line,Dictionary<string,GameRule> rules){
        var f=line.Split('\t');
        if(f.Length!=4||f[0]!="#rule"||f[3].Length==0)return;
        if(!new[]{"-","1","0"}.Contains(f[1])||!new[]{"-","1","0"}.Contains(f[2]))return;
        var rule=new GameRule{Track=Choice(f[1]),Mute=Choice(f[2])};
        if(rule.Custom)rules[f[3]]=rule;
    }
}
partial class Games : IDisposable {
    static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
    readonly Dictionary<string,string> labels=new Dictionary<string,string>(CI);
    internal string Label(string exe){
        string title;return labels.TryGetValue(exe,out title)?title:exe;
    }
    internal int Count{get{return Names.Select(Label).Distinct(CI).Count();}}
    internal int TrackedCount{get{return tracked.Select(Label).Distinct(CI).Count();}}
    internal IEnumerable<string> Titles{
        get{return Names.Concat(Rows.Select(r=>r.App)).Select(Label).Distinct(CI).OrderBy(n=>n,StringComparer.CurrentCultureIgnoreCase);}
    }
    void ReadCatalogue(string file,Volumes home){
        string data=home.Read(file);
        if(data==null)return;
        foreach(var line in data.Split('\n').Skip(1)){
            var x=line.TrimEnd('\r').Split('\t');
            if(x.Length!=4||!GameEvent.Valid(x[2])||String.IsNullOrWhiteSpace(x[1])||
                !x[3].EndsWith("\\"+x[2],StringComparison.OrdinalIgnoreCase))continue;
            string label=x[1]+"  ·  "+x[0];
            string prior;
            if(labels.TryGetValue(x[2],out prior)&&prior!=label)throw new InvalidDataException("Nom ambigu");
            labels[x[2]]=label;
            locations[x[2]]=x[3];
        }
    }
    const string EventFilter="*[System[(EventID=1000 and Provider[@Name='Application Error']) or (EventID=1002 and Provider[@Name='Application Hang']) or (EventID=1001 and Provider[@Name='Windows Error Reporting'])]]";
    readonly string config,history;
    readonly Action<string> log;
    internal readonly List<GameEvent> Rows=new List<GameEvent>();
    internal readonly Dictionary<int,GameState> Live=new Dictionary<int,GameState>();
    readonly ConcurrentQueue<GameEvent> inbox=new ConcurrentQueue<GameEvent>();
    internal void ShellDelay(Watch window,string chain){
        if(inbox.Count<256)inbox.Enqueue(new GameEvent{App=window.App,BrowserName=window.Web==null?null:window.Web.App.Name,
            At=DateTime.UtcNow,Kind=GameEvent.Slow,Source="Fenêtre • "+window.Role,Note=chain});
    }
    internal volatile HashSet<string> Names;
    internal bool Enabled=true,Silent=true,DiskError,ScanError;
    internal volatile bool ReaderError;
    internal Dictionary<string,GameRule> Rules=new Dictionary<string,GameRule>(CI);
    volatile HashSet<string> tracked=new HashSet<string>(CI);
    HashSet<string> muted=new HashSet<string>(CI);
    internal bool SuppressNotifications{get;private set;}
    internal bool Playing{get{return Live.Count>0||SuppressNotifications;}}
    internal bool Tracks(string name){return tracked.Contains(name);}
    internal bool Mutes(string name){return muted.Contains(name);}
    void Resolve(){
        var active=new HashSet<string>(CI);
        var quiet=new HashSet<string>(CI);
        foreach(string name in Names){
            GameRule r;Rules.TryGetValue(Label(name),out r);
            if(r.Track??Enabled)active.Add(name);
            if(r.Mute??Silent)quiet.Add(name);
        }
        tracked=active;muted=quiet;
        ResolveSoftware();
    }
    internal int Revision;
    volatile EventLogWatcher watcher;
    long retry;
    internal Games(string dir,Action<string> logger){
        Dir=dir;
        Volumes home;
        Filter=Volumes.Load(dir,out home);
        config=Path.Combine(dir,"Jeux.txt");history=Path.Combine(dir,"Incidents-jeux.tsv");log=logger;
        Names=new HashSet<string>(CI);
        try{
            ReadCatalogue(Path.Combine(dir,"Catalogue.tsv"),home);
            ReadCatalogue(Path.Combine(dir,"Decouvertes.tsv"),home);
            string options=Path.Combine(dir,"Preferences.txt");
            if(File.Exists(options)){
                var opt=File.ReadAllLines(options);
                Auto=!opt.Contains("validation");Reports=!opt.Contains("sans-rapports");
                BlockWinG=opt.Contains("bloquer-win-g");
                CloseAfterWinG=opt.Contains("fermer-apres-win-g");
                Plan=SearchPlan.Read(opt);
            }
            ReadLastSearch();
            Names.UnionWith(labels.Keys);
            if(File.Exists(config)){
                var lines=File.ReadAllLines(config);
                Enabled=!lines.Contains("#off");Silent=!lines.Contains("#sound");
                Names=new HashSet<string>(lines.Where(GameEvent.Valid),CI);
                foreach(string line in lines){
                    GameRule.Load(line,Rules);
                    var fields=line.Split('\t');
                    if(fields.Length==3&&fields[0]=="#category"&&Category.All.Contains(fields[1]))Categories[fields[2]]=fields[1];
                }
            }
            if(File.Exists(history)){
                foreach(string s in File.ReadLines(history)){
                    var row=GameEvent.Unpack(s); if(row!=null && Rows.Count<500)Rows.Add(row);
                }
            }
        }catch(Exception ex){DiskError=true;log("Lecture jeux impossible : "+ex.GetType().Name);}
        LoadSoftware();
        Resolve();
    }
    static void Save(string path,IEnumerable<string> lines){
        string temp=path+".tmp";
        File.WriteAllLines(temp,lines,Encoding.UTF8);
        if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
    }
    internal void Configure(IEnumerable<string> names,bool on,bool silent,Dictionary<string,GameRule> choices=null,Dictionary<string,string> categories=null){
        var set=new HashSet<string>(names.Where(GameEvent.Valid),CI);
        var titles=new HashSet<string>(set.Select(Label),CI);
        var rules=(choices??Rules).Where(kv=>titles.Contains(kv.Key)&&kv.Value.Custom).ToDictionary(kv=>kv.Key,kv=>kv.Value,CI);
        var kinds=new Dictionary<string,string>(categories??Categories,CI);
        Save(config,new[]{on?"#on":"#off",silent?"#silent":"#sound"}.Concat(set.OrderBy(s=>s,CI))
            .Concat(rules.OrderBy(kv=>kv.Key,CI).Select(kv=>kv.Value.Line(kv.Key)))
            .Concat(kinds.OrderBy(kv=>kv.Key,CI).Select(kv=>"#category\t"+kv.Value+"\t"+kv.Key)));
        Categories.Clear();foreach(var kv in kinds)Categories[kv.Key]=kv.Value;
        Reset();Enabled=on;Silent=silent;Names=set;Rules=rules;Resolve();Revision++;
    }
    void Read(object sender,EventRecordWrittenEventArgs a){
        using(var rec=a.EventRecord){
            if(sender!=watcher)return;
            if(a.EventException!=null||rec==null){ReaderError=true;return;}
            try{
                var e=GameEvent.Parse(rec.Id,rec.ProviderName,rec.ToXml(),rec.TimeCreated??DateTime.Now,rec.RecordId??0);
                if(e==null||inbox.Count>=256)return;
                e.Software=activeSoftware.Contains(e.App);
                if((e.Software||Tracks(e.App)||IsShell(e.App))&&sender==watcher)inbox.Enqueue(e);
            }catch(Exception){ReaderError=true;}
        }
    }
    void CloseReader(){
        var old=watcher;watcher=null;
        if(old!=null)try{old.EventRecordWritten-=Read;old.Dispose();}catch(Exception){}
    }
    void Subscribe(long now){
        if(watcher!=null&&!ReaderError||now<retry)return;
        CloseReader();
        try{
            watcher=new EventLogWatcher(new EventLogQuery("Application",PathType.LogName,EventFilter));
            watcher.EventRecordWritten+=Read;ReaderError=false;
            watcher.Enabled=true;retry=now+60000;
            int n=TrackedCount;
            log("Jeux • "+n+(n==1?" titre suivi sur ":" titres suivis sur ")+Count+". Écoute Windows 1000, 1001 et 1002 active.");
        }catch(Exception ex){CloseReader();ReaderError=true;retry=now+60000;log("Événements jeux indisponibles : "+ex.GetType().Name);}
    }
    internal void Reset(){
        ClearPerformance();
        ResetSoftware();
        CloseReader();Live.Clear();GameEvent ignored;while(inbox.TryDequeue(out ignored)){}
        ReaderError=false;retry=0;ScanError=false;SuppressNotifications=false;
    }
    public void Dispose(){SetFilter(false);Reset();}
    static bool IsShell(string app){return CI.Equals(app,"explorer.exe")||Browser.NameFor(app)!=null;}
    readonly List<GameEvent> shellEvents=new List<GameEvent>();
    internal bool Add(GameEvent e){
        if(e.Software){AddSoftware(e);return false;}
        if(IsShell(e.App)){
            var old=shellEvents.FirstOrDefault(x=>x.Same(e));
            if(old!=null&&(old.Source==e.Source||e.Source=="Windows 1001"))return false;
            if(old!=null)shellEvents.Remove(old);
            shellEvents.Insert(0,e);if(shellEvents.Count>100)shellEvents.RemoveAt(100);AdviceRevision++;
            Report(e,old==null?null:old.ReportPath);return false;
        }
        if(!Tracks(e.App))return false;
        var prior=Rows.FirstOrDefault(x=>x.Same(e));
        if(prior!=null){
            if(e.Source=="Windows 1001"||e.Source==prior.Source)return false;
            Rows.Remove(prior);
        }
        Rows.Insert(0,e);if(Rows.Count>500)Rows.RemoveAt(500);Revision++;
        Report(e,prior==null?null:prior.ReportPath);
        return true;
    }
    internal void Poll(long now){
        bool software=activeSoftware.Count>0;
        if(tracked.Count>0||Reports||software)Subscribe(now);
        else if(watcher!=null)CloseReader();
        bool changed=false;GameEvent e;
        if(tracked.Count==0&&muted.Count==0&&!software){
            while(inbox.TryDequeue(out e))Add(e);
            return;
        }
        try{
            var snapshot=ProcessNames.Snapshot();
            var present=new Dictionary<int,string>();
            SuppressNotifications=snapshot.Values.Any(Mutes);
            foreach(var pair in snapshot)if(Tracks(pair.Value))present[pair.Key]=pair.Value;
            var hung=new HashSet<int>();
            var visible=new HashSet<int>();
            var applications=software?snapshot.Where(p=>activeSoftware.Contains(p.Value)).ToDictionary(p=>p.Key,p=>p.Value):null;
            var windows=software?new Dictionary<IntPtr,SoftwareWindow>():null;
            if((present.Count>0||(software&&applications.Count>0))&&!Win.EnumWindows(delegate(IntPtr h,IntPtr unused){
                int id=Win.Owner(h);
                if(!Win.IsWindowVisible(h))return true;
                if(software&&applications.ContainsKey(id)){
                    windows[h]=new SoftwareWindow(id,Win.IsHungAppWindow(h));
                }else if(present.ContainsKey(id)&&Win.IsHungAppWindow(h))hung.Add(id);
                string exe;
                if(present.Count>0&&Reports&&snapshot.TryGetValue(id,out exe)&&OverlayHistory.Known(exe)&&OverlayHistory.Visible(h))visible.Add(id);
                return true;
            },IntPtr.Zero))throw new InvalidOperationException();
            if(software)ObserveSoftware(now,applications,windows);
            changed|=ObservePlay(DateTime.UtcNow,present,snapshot,visible);
            foreach(var pair in present)if(!Live.ContainsKey(pair.Key)||!CI.Equals(Live[pair.Key].Name,pair.Value))
                Live[pair.Key]=new GameState{Name=pair.Value};
            foreach(var pair in Live.ToList()){
                bool exists=present.ContainsKey(pair.Key);
                string kind=pair.Value.Step(exists,hung.Contains(pair.Key),now);
                if(kind!=null)changed|=Add(new GameEvent{At=DateTime.UtcNow,App=pair.Value.Name,Kind=kind,Source="Fenêtre"});
                if(!exists)Live.Remove(pair.Key);
            }
            ScanError=false;
        }catch(Exception ex){
            if(!ScanError)log("Détection jeux limitée : "+ex.GetType().Name);
            ScanError=true;Live.Clear();ResetSoftware();SuppressNotifications=false;
        }
        while(inbox.TryDequeue(out e))changed|=Add(e);
        if(changed)SaveHistory();
        if(softwareDirty)SaveSoftwareHistory();
    }
    void SaveHistory(){
        try{Save(history,Rows.Select(x=>x.Pack()));DiskError=false;}
        catch(Exception ex){DiskError=true;log("Écriture incidents jeux impossible : "+ex.GetType().Name);}
    }
    internal string Status(){
        if(ReaderError||ScanError||DiskError)return "Suivi des jeux limité • voir le journal";
        if(Live.Count==0&&SuppressNotifications)return "Notifications masquées pendant le jeu";
        if(tracked.Count==0)return "Suivi des incidents désactivé";
        if(!Playing)return "En attente de jeu";
        return String.Join(", ",Live.Values.Select(a=>Label(a.Name)).Distinct())+(SuppressNotifications?" • silencieux":"");
    }
    internal static void Test(){
        Action<bool> check=ok=>{if(!ok)throw new Exception("Échec du test Jeux");};
        string game="League of Legends.exe";
        var s=new GameState();
        check(s.Step(true,false,0)==null&&s.Step(false,false,5000)==null);
        check(s.Step(true,true,6000)==null&&s.Step(true,true,35999)==null&&s.Step(true,true,36000)==GameEvent.Slow);
        check(s.Step(true,true,40000)==null&&s.Step(true,false,41000)==GameEvent.Back);
        s.Step(true,true,50000);s.Step(true,true,81000);check(s.Step(false,false,85000)==GameEvent.Left);
        DateTime dt=DateTime.UtcNow;
        string data=@"<Event xmlns='urn:test'><EventData><Data Name='AppName'>D:\Test\League of Legends.exe</Data><Data Name='ModuleName'>C:\Test\module.dll</Data><Data Name='ExceptionCode'>c0000005</Data></EventData></Event>";
        var a=GameEvent.Parse(1000,"Application Error",data,dt,51);
        check(a.App==game&&a.Module=="module.dll"&&a.Code=="0xC0000005"&&!a.Pack().Contains(@"\Test"));
        check(GameEvent.Unpack(a.Pack()).Same(a)&&GameEvent.Unpack("invalide")==null);
        check(GameEvent.Parse(1002,"Application Hang",data,dt,52).Kind==GameEvent.Hang);
        check(GameEvent.Parse(1000,"Autre",data,dt,51)==null);
        var b=GameEvent.Parse(1001,"Windows Error Reporting","<Event><Data Name='EventName'>APPCRASH</Data><Data Name='P1'>League of Legends.exe</Data></Event>",dt.AddSeconds(5),53);
        check(a.Same(b));b.At=dt.AddMinutes(2);check(!a.Same(b));
        check(GameEvent.Parse(1001,"Windows Error Reporting",data,dt,54)==null);
        check(!GameEvent.Valid(@"C:\jeu.exe")&&GameEvent.Valid(game));
        var scratch=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        using(var g=new Games(scratch,delegate{})){
            check(g.Names.Count==0);
            g.Reports=false;g.Names.Add(game);g.Resolve();
            check(g.Add(a)&&!g.Add(a));check(!g.Add(new GameEvent{App="inconnu.exe"}));
            for(int i=0;i<510;i++)g.Add(new GameEvent{App=game,At=dt,Kind=GameEvent.Back,Source="Fenêtre"});
            check(g.Rows.Count==500);
        }
        Console.WriteLine("OK jeux : sortie normale, gel, reprise, arrêt, 1000/1001/1002, doublons, confidentialité, limite 500.");
    }
    internal static int Verify(){
        using(var g=new Games(AppDomain.CurrentDomain.BaseDirectory,Console.WriteLine)){
            if(g.TrackedCount>0)g.Subscribe(0);
            var snapshot=ProcessNames.Snapshot();
            if(!snapshot.ContainsKey(Process.GetCurrentProcess().Id))return 1;
            Console.WriteLine(g.Filter.Summary);
            Console.WriteLine("Titres hors découverte : "+g.Names.Where(n=>g.locations.ContainsKey(n)&&!g.Filter.Permits(g.locations[n])).Select(g.Label).Distinct(CI).Count());
            Console.WriteLine("Jeux : "+g.Status()+" / "+g.Count+" titres / "+g.Names.Count+" noms / "+g.Rows.Count+" événements.");
            return g.ScanError||g.ReaderError||g.DiskError?1:0;
        }
    }
}
class GameView : Form {
    readonly Games g;
    readonly Action refresh;
    readonly Func<bool> paused;
    readonly ListView table=new ListView();
    readonly ComboBox filter=new ComboBox();
    readonly Label summary=new Label(), detail=new Label(), state=new Label();
    readonly Timer timer=new Timer();
    int revision=-1;
    internal static void Reliability(){
        try{using(var p=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"perfmon.exe"),"/rel"){
            UseShellExecute=true,WorkingDirectory=Environment.SystemDirectory})){}}
        catch(System.ComponentModel.Win32Exception ex){
            if(ex.NativeErrorCode!=1223)MessageBox.Show("Le Moniteur de fiabilité ne s’est pas ouvert.\n"+ex.Message+" ("+ex.NativeErrorCode+")","Fiabilité Windows");
        }
    }
    static Button ButtonFor(string caption,int width,Action run){
        var b=new Button{Text=caption,Width=width,Height=34,Margin=new Padding(0,0,9,0),BackColor=Color.White,FlatStyle=FlatStyle.Flat};
        b.FlatAppearance.BorderColor=Color.FromArgb(190,201,216);b.Click+=delegate{run();};return b;
    }
    internal GameView(Games games,Action settingsChanged,Func<bool> off,Action preferences=null,Action home=null){
        g=games;refresh=settingsChanged;paused=off;
        Text="Vigie pour Windows 2.1.0  •  Jeux";StartPosition=FormStartPosition.CenterScreen;
        AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
        Font=new Font("Segoe UI",10);ClientSize=new Size(1020,550);MinimumSize=new Size(932,470);
        BackColor=Color.FromArgb(244,247,251);ForeColor=Color.FromArgb(22,42,66);
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(20,14,20,16),ColumnCount=1,RowCount=6};
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        foreach(int px in new[]{40,40,44,0,68,44})layout.RowStyles.Add(new RowStyle(px==0?SizeType.Percent:SizeType.Absolute,px==0?100:px));
        Controls.Add(layout);
        layout.Controls.Add(new Label{Text="Incidents de jeu",Dock=DockStyle.Fill,Font=new Font("Segoe UI",17,FontStyle.Bold)},0,0);
        state.Dock=DockStyle.Fill;state.ForeColor=Color.FromArgb(0,94,105);layout.Controls.Add(state,0,1);
        var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};
        filter.DropDownStyle=ComboBoxStyle.DropDownList;filter.Width=310;filter.DropDownWidth=565;filter.AccessibleName="Filtrer par jeu";
        filter.AutoCompleteSource=AutoCompleteSource.ListItems;filter.AutoCompleteMode=AutoCompleteMode.SuggestAppend;
        filter.SelectedIndexChanged+=delegate{Render();};bar.Controls.Add(filter);
        kindFilter.DropDownStyle=ComboBoxStyle.DropDownList;kindFilter.Width=156;kindFilter.AccessibleName="Filtrer par catégorie";
        kindFilter.Items.Add("Toutes catégories");kindFilter.Items.AddRange(Category.All);kindFilter.SelectedIndex=0;
        kindFilter.SelectedIndexChanged+=delegate{Render();};bar.Controls.Add(kindFilter);
        summary.AutoSize=true;summary.Margin=new Padding(12,6,0,0);bar.Controls.Add(summary);layout.Controls.Add(bar,0,2);
        table.Dock=DockStyle.Fill;table.View=View.Details;table.FullRowSelect=true;table.MultiSelect=false;table.HideSelection=false;
        table.HeaderStyle=ColumnHeaderStyle.Nonclickable;table.BorderStyle=BorderStyle.FixedSingle;
        table.ShowItemToolTips=true;
        table.Columns.Add("Date et heure",134);table.Columns.Add("Jeu et plateforme",245);table.Columns.Add("Observation",145);
        table.Columns.Add("Source",113);table.Columns.Add("Module signalé",151);table.Columns.Add("Catégorie",137);
        table.SizeChanged+=delegate{table.Columns[1].Width=Math.Max(152,table.ClientSize.Width-134-145-113-151-137-SystemInformation.VerticalScrollBarWidth-4);};
        table.SelectedIndexChanged+=delegate{Describe();};layout.Controls.Add(table,0,3);
        detail.Dock=DockStyle.Fill;detail.Padding=new Padding(0,10,0,0);layout.Controls.Add(detail,0,4);
        var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};
        buttons.Controls.Add(ButtonFor("Jeux suivis…",140,Configure));
        buttons.Controls.Add(ButtonFor("Fiabilité Windows",170,Reliability));
        buttons.Controls.Add(ButtonFor("Rapports",111,g.OpenReports));
        buttons.Controls.Add(ButtonFor("Paramètres du logiciel",196,preferences??delegate{g.Preferences(paused);}));
        buttons.Controls.Add(ButtonFor(home==null?"Fermer":"Accueil",110,home??Close));layout.Controls.Add(buttons,0,5);
        timer.Interval=2000;timer.Tick+=delegate{UpdateView();};
        VisibleChanged+=delegate{timer.Enabled=Visible;if(Visible)UpdateView();};
        Disposed+=delegate{timer.Dispose();};
        UpdateView();
    }
    void UpdateView(){
        state.Text=paused()?"Surveillance suspendue":g.Status()+"   ·   "+g.TrackedCount+(g.TrackedCount==1?" titre suivi sur ":" titres suivis sur ")+g.Count;
        if(revision==g.Revision)return;
        revision=g.Revision;
        string selected=filter.SelectedItem as string;
        filter.BeginUpdate();filter.Items.Clear();filter.Items.Add("Tous les jeux");
        foreach(string name in g.Titles)filter.Items.Add(name);
        filter.SelectedIndex=selected!=null&&filter.Items.Contains(selected)?filter.Items.IndexOf(selected):0;
        filter.EndUpdate();Render();
    }
    void Render(){
        string chosen=filter.SelectedItem as string;
        var list=g.Rows.Where(r=>(filter.SelectedIndex<=0||String.Equals(g.Label(r.App),chosen,StringComparison.OrdinalIgnoreCase))
            &&(kindFilter.SelectedIndex<=0||g.KindOf(r.App)==(string)kindFilter.SelectedItem)).OrderByDescending(r=>r.At).ToList();
        table.BeginUpdate();table.Items.Clear();
        foreach(var r in list){
            var row=new ListViewItem(new[]{r.At.ToLocalTime().ToString("dd/MM/yy  HH:mm:ss"),g.Label(r.App),r.Kind,r.Source,r.Module,g.KindOf(r.App)}){Tag=r,ToolTipText=g.Label(r.App)+" • "+r.App};
            if(r.Kind==GameEvent.Crash)row.ForeColor=Color.FromArgb(160,47,45);
            if(r.Kind==GameEvent.Back)row.ForeColor=Color.FromArgb(0,108,76);
            table.Items.Add(row);
        }
        table.EndUpdate();
        summary.Text="Plantages   "+list.Count(x=>x.Kind==GameEvent.Crash)+"     •     Blocages Windows   "+list.Count(x=>x.Kind==GameEvent.Hang)+"     •     Gels observés   "+list.Count(x=>x.Kind==GameEvent.Slow);
        if(table.Items.Count>0)table.Items[0].Selected=true;
        Describe();
    }
    void Describe(){
        if(table.SelectedItems.Count==0){detail.Text=table.Items.Count==0?"Aucun incident enregistré pour cette sélection. Les fins de partie ordinaires ne sont pas consignées.":"Sélectionne un incident pour lire son détail.";return;}
        var r=(GameEvent)table.SelectedItems[0].Tag;
        string explanation=r.Kind==GameEvent.Stutter?(r.Source=="Signalement"?"Saccades signalées manuellement.":"Baisse de cadence estimée près d’une activité de superposition.")+
          (r.Drop==null?"":" "+r.Drop.ToString()):
          r.Kind==GameEvent.Slow?"Windows a signalé une fenêtre sans réponse pendant au moins 30 secondes. Un chargement peut suffire.":
          r.Kind==GameEvent.Back?"La fenêtre n’est plus signalée comme bloquée.":r.Kind==GameEvent.Left?"Le processus a disparu après un gel. La cause de la sortie est inconnue.":
          r.Kind==GameEvent.Hang?"Windows a consigné un blocage.":"Windows a consigné un plantage. Le module signalé ne suffit pas à en déterminer la cause.";
        detail.Text=explanation+Environment.NewLine+r.App+(r.Record>0?" • Application n° "+r.Record+(r.Code==""?"":"   •   exception "+r.Code)+(r.Module==""?"":"   •   "+r.Module):"");
    }
    readonly ComboBox kindFilter=new ComboBox();
    void Configure(){
        g.Editing=true;
        try{using(var form=new GameSettings(g)){
            if(form.ShowDialog(this)==DialogResult.OK){refresh();UpdateView();}
        }}finally{g.Editing=false;}
    }
}
sealed class GameSettings : Form {
    readonly Dictionary<string,string> kinds;
    string Kind(string key){string k;return kinds.TryGetValue(key,out k)?k:Category.Guess(key);}
    readonly Games games;
    readonly HashSet<string> selected;
    readonly Dictionary<string,GameRule> rules;
    readonly CheckBox track=new CheckBox{Text="Suivre les incidents",AutoSize=true,Name="DefaultTrack"};
    readonly CheckBox mute=new CheckBox{Text="Masquer les notifications de Vigie pendant le jeu",AutoSize=true,Name="DefaultMute"};
    readonly TextBox search=new TextBox{AccessibleName="Rechercher un jeu, une plateforme ou un fichier",Name="Search"};
    readonly Label count=new Label{TextAlign=ContentAlignment.MiddleRight};
    readonly Label info=new Label{AutoEllipsis=true,ForeColor=Color.FromArgb(65,86,109)};
    readonly ListView list=new ListView{View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false,ShowItemToolTips=true,
        BorderStyle=BorderStyle.FixedSingle,HeaderStyle=ColumnHeaderStyle.Nonclickable,Name="Titles",AccessibleName="Jeux et réglages par titre"};
    readonly ContextMenuStrip menu=new ContextMenuStrip();
    readonly Button remove=new Button{Text="Retirer le titre",Enabled=false};
    readonly ToolStripMenuItem heading=new ToolStripMenuItem{Enabled=false};
    readonly ToolStripMenuItem reset=new ToolStripMenuItem("Rétablir les deux réglages par défaut"){Name="Reset"};
    readonly ToolStripMenuItem[] choices=new ToolStripMenuItem[6];
    readonly static StringComparer CI=StringComparer.OrdinalIgnoreCase;
    string Current{get{return list.SelectedItems.Count==1?(string)list.SelectedItems[0].Tag:null;}}
    GameRule RuleFor(string key){
        GameRule r;rules.TryGetValue(key,out r);return r;
    }
    static string Value(bool? custom,bool fallback,string yes,string no){
        return ((custom??fallback)?yes:no)+(custom.HasValue?"":" (défaut)");
    }
    void PaintRule(ListViewItem row){
        var r=RuleFor((string)row.Tag);
        row.UseItemStyleForSubItems=false;
        row.SubItems[1].Text=Value(r.Track,track.Checked,"Activé","Désactivé");
        row.SubItems[2].Text=Value(r.Mute,mute.Checked,"Masquées","Autorisées");
        row.SubItems[3].Text=Kind((string)row.Tag);
        var inherit=Color.FromArgb(77,95,116);var custom=Color.FromArgb(0,103,114);
        row.SubItems[1].ForeColor=r.Track.HasValue?custom:inherit;
        row.SubItems[2].ForeColor=r.Mute.HasValue?custom:inherit;
    }
    void RefreshRules(){
        list.BeginUpdate();
        foreach(ListViewItem row in list.Items)PaintRule(row);
        list.EndUpdate();
    }
    void SelectInfo(){
        remove.Enabled=Current!=null;
        info.Text=Current==null?"Clic droit sur un jeu pour personnaliser le suivi et les notifications.":list.SelectedItems[0].ToolTipText;
    }
    void Populate(){
        string prev=Current, text=search.Text.Trim();
        var groups=selected.GroupBy(games.Label,CI).OrderBy(g=>g.Key,StringComparer.CurrentCultureIgnoreCase);
        list.BeginUpdate();list.Items.Clear();
        foreach(var group in groups){
            string key=group.Key;
            if(key.IndexOf(text,StringComparison.OrdinalIgnoreCase)<0&&Kind(key).IndexOf(text,StringComparison.OrdinalIgnoreCase)<0&&!group.Any(n=>n.IndexOf(text,StringComparison.OrdinalIgnoreCase)>=0))continue;
            string volume=String.Join(", ",group.Select(games.LocationStatus).Distinct());
            var row=new ListViewItem(new[]{key,"","","",volume}){Tag=key,ToolTipText=volume+"   —   "+key+"   —   "+String.Join(", ",group.OrderBy(s=>s))};
            PaintRule(row);list.Items.Add(row);
            if(CI.Equals(prev,key)){row.Selected=true;row.Focused=true;}
        }
        list.EndUpdate();
        if(list.SelectedItems.Count>0)list.SelectedItems[0].EnsureVisible();
        count.Text=list.Items.Count+(list.Items.Count==1?" titre affiché":" titres affichés");SelectInfo();
    }
    void SetRule(int index){
        var key=Current;if(key==null)return;
        GameRule r=RuleFor(key);
        if(index<0)r=new GameRule();
        else{
            bool? value=index%3==0?(bool?)null:index%3==1;
            if(index<3)r.Track=value;else r.Mute=value;
        }
        if(r.Custom)rules[key]=r;else rules.Remove(key);
        PaintRule(list.SelectedItems[0]);list.Invalidate();
    }
    void BuildMenu(){
        menu.Items.Add(heading);
        var type=new ToolStripMenuItem("Catégorie"){Name="Category"};
        foreach(string value in new[]{"Automatique"}.Concat(Category.All)){
            string category=value;
            type.DropDownItems.Add(value,null,delegate{
                string key=Current;if(key==null)return;
                if(category=="Automatique")kinds.Remove(key);else kinds[key]=category;
                Populate();
            });
        }
        type.DropDownOpening+=delegate{
            if(Current==null)return;
            string choice=kinds.ContainsKey(Current)?kinds[Current]:"Automatique";
            foreach(ToolStripMenuItem item in type.DropDownItems)item.Checked=item.Text==choice;
        };
        menu.Items.Add(type);
        var labels=new[]{"Par défaut","Activer le suivi","Désactiver le suivi","Par défaut","Masquer les notifications","Autoriser les notifications"};
        for(int i=0;i<6;i++){
            int choice=i;
            if(i%3==0){
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(new ToolStripMenuItem(i==0?"Suivi des incidents":"Notifications de Vigie"){Enabled=false});
            }
            choices[i]=new ToolStripMenuItem(labels[i],null,delegate{SetRule(choice);}){Name="Choice"+i};
            menu.Items.Add(choices[i]);
        }
        menu.Items.Add(new ToolStripSeparator());menu.Items.Add(reset);
        reset.Click+=delegate{SetRule(-1);};
        menu.Opening+=delegate(object sender,System.ComponentModel.CancelEventArgs e){
            var key=Current;if(key==null){e.Cancel=true;return;}
            heading.Text=(key.Length>52?key.Substring(0,49)+"…":key).Replace("&","&&");
            GameRule r=RuleFor(key);
            choices[0].Text=track.Checked?"Par défaut (activé)":"Par défaut (désactivé)";
            choices[3].Text=mute.Checked?"Par défaut (masquées)":"Par défaut (autorisées)";
            for(int i=0;i<6;i++){
                bool? v=i<3?r.Track:r.Mute;
                choices[i].Checked=i%3==(!v.HasValue?0:v.Value?1:2);
            }
            reset.Enabled=r.Custom;
        };
        list.MouseDown+=delegate(object sender,MouseEventArgs e){
            if(e.Button!=MouseButtons.Right)return;
            var hit=list.GetItemAt(e.X,e.Y);
            if(hit==null){list.SelectedItems.Clear();return;}
            hit.Selected=true;hit.Focused=true;
        };
        list.ContextMenuStrip=menu;
        list.KeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.KeyCode==Keys.F10&&e.Shift&&Current!=null){
                e.SuppressKeyPress=true;
                var row=list.SelectedItems[0];row.EnsureVisible();menu.Show(list,new Point(28,row.Bounds.Bottom));
            }
        };
    }
    void AddGame(){
        using(var dialog=new OpenFileDialog{Title="Choisir le jeu, sans le lancer",Filter="Applications (*.exe)|*.exe",Multiselect=true,RestoreDirectory=true}){
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            foreach(string filename in dialog.SafeFileNames)if(GameEvent.Valid(filename))selected.Add(filename);
            search.Clear();Populate();
        }
    }
    void SaveChoices(){
        try{
            games.Configure(selected,track.Checked,mute.Checked,rules,kinds);
            DialogResult=DialogResult.OK;Close();
        }catch(Exception){MessageBox.Show(this,"Impossible d’enregistrer la configuration locale. Les changements ne sont pas appliqués.","Jeux suivis");}
    }
    internal GameSettings(Games g){
        games=g;selected=new HashSet<string>(g.Names,CI);rules=new Dictionary<string,GameRule>(g.Rules,CI);
        kinds=new Dictionary<string,string>(g.Categories,CI);
        SuspendLayout();
        Font=new Font("Segoe UI",10);Text="Jeux suivis";StartPosition=FormStartPosition.CenterParent;
        AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
        ClientSize=new Size(1015,556);MinimumSize=new Size(805,480);MinimizeBox=false;
        BackColor=Color.FromArgb(244,247,251);ForeColor=Color.FromArgb(22,42,66);
        var stretch=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top;
        var defaults=new GroupBox{Left=18,Top=10,Width=979,Height=66,Text="Réglages par défaut",Anchor=stretch};
        track.Location=new Point(16,28);mute.Location=new Point(242,28);track.Checked=g.Enabled;mute.Checked=g.Silent;
        defaults.Controls.AddRange(new Control[]{track,mute});
        var hint=new Label{Text="Clic droit sur un titre pour régler le suivi, les notifications ou la catégorie",Left=18,Top=91,Width=810,Height=25,Anchor=stretch,ForeColor=Color.FromArgb(0,95,108)};
        var caption=new Label{Text="Rechercher",Left=18,Top=124,Width=87,Height=26};
        search.SetBounds(108,121,705,27);search.Anchor=stretch;
        count.SetBounds(816,120,181,27);count.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        list.SetBounds(18,158,979,282);list.Anchor=stretch|AnchorStyles.Bottom;
        list.Columns.Add("Jeu et plateforme",319);list.Columns.Add("Suivi des incidents",158);list.Columns.Add("Notifications de Vigie",179);list.Columns.Add("Catégorie",127);
        list.Columns.Add("Découverte",165);
        list.SizeChanged+=delegate{list.Columns[0].Width=Math.Max(220,list.ClientSize.Width-list.Columns[1].Width-list.Columns[2].Width-list.Columns[3].Width-list.Columns[4].Width-SystemInformation.VerticalScrollBarWidth-4);};
        info.SetBounds(18,452,979,40);info.Anchor=AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
        var add=new Button{Text="Ajouter un .exe…"};
        var save=new Button{Text="Enregistrer",Name="Save"};
        var cancel=new Button{Text="Annuler",DialogResult=DialogResult.Cancel};
        add.SetBounds(18,502,150,35);remove.SetBounds(178,502,139,35);
        save.SetBounds(734,502,134,35);cancel.SetBounds(878,502,119,35);
        add.Anchor=remove.Anchor=AnchorStyles.Left|AnchorStyles.Bottom;
        save.Anchor=cancel.Anchor=AnchorStyles.Right|AnchorStyles.Bottom;
        foreach(var b in new[]{add,remove,save,cancel}){
            b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderColor=Color.FromArgb(181,196,211);b.BackColor=Color.White;
        }
        save.BackColor=Color.FromArgb(16,92,155);save.ForeColor=Color.White;save.FlatAppearance.BorderSize=0;
        add.Click+=delegate{AddGame();};
        remove.Click+=delegate{
            string key=Current;if(key==null)return;
            selected.RemoveWhere(n=>CI.Equals(games.Label(n),key));rules.Remove(key);Populate();
        };
        save.Click+=delegate{SaveChoices();};
        CancelButton=cancel;
        Controls.AddRange(new Control[]{defaults,hint,caption,search,count,list,info,add,remove,save,cancel});
        search.TextChanged+=delegate{Populate();};track.CheckedChanged+=delegate{RefreshRules();};mute.CheckedChanged+=delegate{RefreshRules();};
        list.SelectedIndexChanged+=delegate{SelectInfo();};
        BuildMenu();Populate();ResumeLayout(true);
        Shown+=delegate{search.Focus();};
    }
    protected override void Dispose(bool disposing){
        if(disposing)menu.Dispose();
        base.Dispose(disposing);
    }
}
}
