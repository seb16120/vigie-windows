using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace VeilleExplorateur {
static class Category {
    internal static readonly string[] All={"Jeu complet","Démo","Playtest","Émulateur","Logiciel Steam"};
    internal static string Guess(string title){
        string s=title.Split(new[]{"  ·  "},StringSplitOptions.None)[0].Replace('_',' ');
        if(Regex.IsMatch(s,@"^(pcsx2|rpcs3|np21nt|Neko Project 21|retroarch|dolphin|ppsspp|cemu|xenia|duckstation|desmume|snes9x|mgba|project64|romstation)(?:\b|[0-9])",RegexOptions.IgnoreCase))return All[3];
        if(Regex.IsMatch(s,@"^(001 Game Creator|Pixel Studio|ePic Character Generator|Wallpaper Engine|RPG Maker|Aseprite|Lossless Scaling|Soundpad|VRoid Studio|3DMark|Blender\b)",RegexOptions.IgnoreCase))return All[4];
        if(Regex.IsMatch(s,@"\b(play\s?test|closed beta|open beta|beta test|technical test|test technique)\b",RegexOptions.IgnoreCase))return All[2];
        if(Regex.IsMatch(s,@"\b(d[ée]mo|trial|prologue|prelude|preview|sample)\b|试玩|体験版",RegexOptions.IgnoreCase))return All[1];
        return All[0];
    }
}
sealed class FoundTitle {
    internal string Title,Store,Root;
    internal string[] Files;
    internal string Key{get{return Title+"  ·  "+Store;}}
    public override string ToString(){return Key+"    —    "+String.Join(", ",Files.Select(Path.GetFileName));}
}
sealed class Library {
    static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
    readonly HashSet<string> roots=new HashSet<string>(CI);
    readonly HashSet<string> known=new HashSet<string>(CI);
    readonly HashSet<string> paths=new HashSet<string>(CI);
    readonly HashSet<string> names=new HashSet<string>(CI);
    internal List<FoundTitle> Items=new List<FoundTitle>();
    internal readonly Volumes Filter;
    int failures;
    internal int Errors{get{return failures+Filter.Errors;}}
    internal Library(string dir,IEnumerable<string> exeNames,Volumes filter=null){
        Filter=filter??Volumes.Load(dir);
        names.UnionWith(exeNames);
        foreach(var file in new[]{"Catalogue.tsv","Decouvertes.tsv"}){
            string path=Path.Combine(dir,file);
            string data=Filter.Read(path);
            if(data!=null)foreach(string line in data.Split('\n').Skip(1)){
                var f=line.TrimEnd('\r').Split('\t'); if(f.Length!=4||!Filter.Permits(f[3]))continue;
                string d=f[3].Replace('/','\\');
                for(int pos=d.LastIndexOf('\\');pos>3;pos=d.LastIndexOf('\\',pos-1))known.Add(d.Substring(0,pos));
                paths.Add(f[3]);
            }
        }
    }
    static string Norm(string text){return Regex.Replace(text.ToLowerInvariant(),@"[^\p{L}\d]","");}
    static bool Eligible(string name){
        if(Browser.NameFor(name)!=null)return false;
        if(Regex.IsMatch(name,@"setup|dxweb|(?:msvc|directx|runtime|webview|installer|ue4prereq|unpack|service|redistributable|dependenc|vcredist|cleanup|repair|\.tmp\.exe)|^(?:7za|curl|cmd|steamcmd|powershell|msiexec|regsvr32|regedit|rundll32|explorer|taskkill|pythonw|node|git|java|dotnet|werfault|elevate)\.exe$",RegexOptions.IgnoreCase))return false;
        return GameEvent.Valid(name)&&!Regex.IsMatch(name,@"^(?:game|nw|javaw?|play|main|start|client|server|launcher\d*|UE[45]Game.*|test|setup.*|unins.*|python.*|dotnet|msiexec|explorer|msedge|cmd|powershell|rundll32|7z|chrome|ffmpeg|elevate|notification_helper|start_protected_game|steam|steamwebhelper|unity.*|vc_redist.*|dxsetup|unrealcef.*|EOS.*|RiotClient.*|Epic.*Launcher.*)\.exe$|crash|helper|bootstrap|anti.?cheat|battl.?eye|install|redist|prereq|updat|repair|unins|launcher|config|editor|benchmark|server|reporter|patcher|overlay|unrealengine|shadercompile|_BE\.exe",RegexOptions.IgnoreCase);
    }
    // Only inspect a new game's root and a bounded set of usual binary directories.
    IEnumerable<string> Executables(string root){
        var q=new Queue<Tuple<string,int>>();q.Enqueue(Tuple.Create(root,0));
        int left=64;
        while(q.Count>0&&left-->0){
            var pair=q.Dequeue();
            foreach(string path in Filter.Children(pair.Item1,false,".exe").Take(120)){
                if(Eligible(Path.GetFileName(path)))yield return path;
            }
            if(pair.Item2>=5)continue;
            foreach(string sub in Filter.Children(pair.Item1,true).Take(100)){
                string n=Path.GetFileName(sub);
                if(n.StartsWith(".")||Regex.IsMatch(n,@"(_Data$|^Engine$|^support$|redist|^tools?$|^extras$|anti.?cheat|installer|battl.?eye|^content$|^assets$|^data$|^logs$|^dlc$|^localization$|^cache$|^movies$|^audio$|^resources$|^node_modules$|^jre$)",RegexOptions.IgnoreCase))continue;
                q.Enqueue(Tuple.Create(sub,pair.Item2+1));
            }
        }
    }
    internal void Consider(string store,string title,string dir,string preferred=null){
        if(!Filter.Permits(dir)){Filter.Refused++;return;}
        try{
            dir=dir.Replace('/','\\').TrimEnd('\\');
            if(known.Contains(dir)||!roots.Add(dir))return;
            string folder=Path.GetFileName(dir);
            if(String.IsNullOrWhiteSpace(title))title=folder;
            title=Regex.Replace(title,@"[\p{C}\s]+"," ").Trim();
            if(title.Length<2||title.Length>175||Regex.IsMatch(title,@"^(?:Steamworks Shared|Steamworks Common Redistributables|launcher|Riot Client|downloads|itch|manette|GameSave|DirectXRedist|Legacy Games Launcher)$|soundtrack",RegexOptions.IgnoreCase))return;
            var files=Executables(dir).ToList();
            var unique=files.GroupBy(Path.GetFileName,CI).Select(x=>x.First()).ToList();
            if(unique.Count==0)return;
            string norm=Norm(title),baseName=Norm(folder);
            var choices=unique.Where(p=>{
                string stem=Path.GetFileNameWithoutExtension(p);
                string key=Norm(stem);
                return CI.Equals(Path.GetFileName(p),preferred)||key==norm||key==baseName||
                    (key.Length>=4&&(norm.StartsWith(key)||baseName.StartsWith(key)))||
                    Regex.IsMatch(stem,"-Win(32|64)-Shipping$",RegexOptions.IgnoreCase);
            }).ToList();
            if(choices.Count==0&&unique.Count==1&&Category.Guess(unique[0].Split('\\').Last())=="Émulateur")choices=unique;
            if(choices.Count==0||choices.Count>5||choices.Any(p=>names.Contains(Path.GetFileName(p))||paths.Contains(p)))return;
            if(CI.Equals(Path.GetFileName(choices[0]),"np21nt.exe"))title="Neko Project 21";
            foreach(string file in choices)names.Add(Path.GetFileName(file));
            Items.Add(new FoundTitle{Title=title,Store=store,Root=dir,Files=choices.ToArray()});
        }catch(Exception){failures++;}
    }
    internal void Steam(string steam){
        if(!Filter.Permits(steam)){Filter.Refused++;return;}
        string sd=Path.Combine(steam,"steamapps");
        foreach(string acf in Filter.Children(sd,false,".acf","appmanifest_")){
            try{
                string content=Filter.Read(acf,4194304);if(content==null)continue;
                Func<string,string> find=k=>Regex.Match(content,"\""+k+"\"\\s*\"([^\"\\r\\n]*)\"",RegexOptions.IgnoreCase).Groups[1].Value;
                int flags;if(!int.TryParse(find("StateFlags"),out flags)||(flags&4)==0)continue;
                string leaf=find("installdir");
                if(String.IsNullOrEmpty(leaf)||leaf.IndexOfAny(Path.GetInvalidFileNameChars())>=0||leaf=="."||leaf=="..")continue;
                Consider("Steam",find("name"),Path.Combine(sd,"common",leaf),find("name").StartsWith("001 Game Creator",StringComparison.OrdinalIgnoreCase)?"Steam001.exe":null);
            }catch(Exception){failures++;}
        }
    }
    void Try(Action a){try{a();}catch(Exception){failures++;}}
    void Installed(string store,string keyPath,string field){
        using(var key=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\"+keyPath)){
            if(key==null)return;
            foreach(string name in key.GetSubKeyNames())Try(delegate{
                using(var k=key.OpenSubKey(name)){
                    if(k==null)return;
                    string path=k.GetValue(field) as string;
                    string exe=k.GetValue("exe") as string;
                    Consider(store,null,path,String.IsNullOrEmpty(exe)?null:Path.GetFileName(exe));
                }
            });
        }
    }
    void Epic(string json){
        var data=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);
        Func<string,string> get=k=>data.ContainsKey(k)?Convert.ToString(data[k]):"";
        if(get("complete")=="False"||get("bIsIncompleteInstall")=="True")return;
        string exe=get("launchExecutable")+get("LaunchExecutable");
        if(!exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))return;
        Consider("Epic Games",get("DisplayName"),data.ContainsKey("dir")?get("dir"):get("InstallLocation"),Path.GetFileName(exe));
    }
    internal void Root(string store,string root){
        foreach(var d in Filter.Children(root,true).Take(1000))Consider(store,null,d);
    }
    internal Library Find(string dir,bool launchers=true){
        if(!Filter.Active)return this;
        if(launchers)FindLaunchers();
        string source=Filter.Read(Path.Combine(dir,"Bibliotheques.tsv"));
        if(source!=null)foreach(string line in source.Split('\n')){
            string[] f=line.TrimEnd('\r').Split('\t');
            if(f.Length==2&&f[0].Length>0)Try(()=>Root(f[0],f[1]));
        }
        return this;
    }
    static string Folder(Environment.SpecialFolder folder){
        return Environment.GetFolderPath(folder,Environment.SpecialFolderOption.DoNotVerify);
    }
    void FindLaunchers(){
        var steam=new HashSet<string>(CI);
        Try(delegate{
            string s=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;
            if(!Filter.Permits(s)){Filter.Refused++;return;}steam.Add(s);
            var lib=Path.Combine(s,"steamapps","libraryfolders.vdf");
            string listing=Filter.Read(lib);
            if(listing!=null)foreach(Match m in Regex.Matches(listing,"\"path\"\\s*\"([^\"\\r\\n]+)\""))steam.Add(m.Groups[1].Value.Replace(@"\\",@"\"));
        });
        foreach(var s in steam)Try(()=>Steam(s));
        Try(delegate{
            var jsonl=Filter.Read(Path.Combine(Folder(Environment.SpecialFolder.LocalApplicationData),@"com.epicgames.eglv2\installations.jsonl"));
            if(jsonl!=null)foreach(string row in jsonl.Split('\n').Where(x=>x.Contains("launchExecutable")))Try(()=>Epic(row));
        });
        Try(delegate{
            var path=Path.Combine(Folder(Environment.SpecialFolder.CommonApplicationData),@"Epic\EpicGamesLauncher\Data\Manifests");
            foreach(var f in Filter.Children(path,false,".item"))Try(()=>{string json=Filter.Read(f);if(json!=null)Epic(json);});
        });
        Try(()=>Installed("GOG",@"GOG.com\Games","path"));
        Try(()=>Installed("Ubisoft",@"Ubisoft\Launcher\Installs","InstallDir"));
        Try(()=>Installed("EA","EA Games","Install Dir"));
        Try(()=>Root("itch.io",Path.Combine(Folder(Environment.SpecialFolder.ApplicationData),@"itch\apps")));
        Try(()=>Root("Riot",Path.Combine(Path.GetPathRoot(Environment.SystemDirectory),"Riot Games")));
        foreach(var pf in new[]{Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.ProgramFiles}){
            var ps=Path.Combine(Folder(pf),"PCSX2");
            Consider("Autres","PCSX2",ps,"pcsx2.exe");
        }
    }
}
enum SearchMode { Interval, Windows, Launch, Manual }
class SearchPlan {
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern ulong GetTickCount64();
    internal readonly SearchMode Mode;
    internal readonly int Amount,Unit;
    internal static int Maximum(int unit){
        switch(unit){
            case 0:return 59;
            case 1:return 23;
            case 2:return 365;
            default:throw new ArgumentOutOfRangeException("unit");
        }
    }
    internal SearchPlan(SearchMode mode=SearchMode.Interval,int amount=30,int unit=0){
        if(!Enum.IsDefined(typeof(SearchMode),mode)||amount<1||amount>Maximum(unit))
            throw new ArgumentOutOfRangeException();
        Mode=mode;Amount=amount;Unit=unit;
    }
    internal TimeSpan Delay{get{return TimeSpan.FromMinutes(Amount*(Unit==0?1:Unit==1?60:1440));}}
    internal string Encode(){return "recherche="+Mode+","+Amount+","+Unit;}
    internal static SearchPlan Read(string[] lines){
        foreach(string s in lines.Where(x=>x.StartsWith("recherche=",StringComparison.Ordinal))){
            var f=s.Substring("recherche=".Length).Split(',');
            SearchMode mode;int n,u;
            if(f.Length==3&&Enum.TryParse(f[0],out mode)&&Enum.IsDefined(typeof(SearchMode),mode)){
                if(Int32.TryParse(f[1],out n)&&Int32.TryParse(f[2],out u)&&u>=0&&u<=2)
                    return new SearchPlan(mode,Math.Max(1,Math.Min(n,Maximum(u))),u);
                return new SearchPlan(mode);
            }
        }
        return new SearchPlan();
    }
    internal bool Due(DateTime utc,DateTime last,bool searchedThisRun,TimeSpan uptime){
        if(Mode==SearchMode.Manual)return false;
        if(Mode==SearchMode.Launch)return !searchedThisRun;
        if(Mode==SearchMode.Windows)return !searchedThisRun&&(last>utc||utc-last>uptime);
        return last>utc||utc-last>=Delay;
    }
    internal static TimeSpan Uptime(){return TimeSpan.FromMilliseconds(GetTickCount64());}
}
partial class Games {
    internal static int Inventory(){
        using(var g=new Games(AppDomain.CurrentDomain.BaseDirectory,Console.WriteLine)){
            var scan=new Library(g.Dir,g.labels.Keys.Concat(g.Names)).Find(g.Dir);
            Console.WriteLine(scan.Filter.Audit);
            if(!scan.Filter.Active)return 2;
            foreach(var x in scan.Items)Console.WriteLine(x+" • "+Category.Guess(x.Key));
            Console.WriteLine("Candidats : "+scan.Items.Count+" / Erreurs : "+scan.Errors);
            foreach(var c in g.Titles.GroupBy(Category.Guess))Console.WriteLine(c.Key+" : "+c.Count());
            return scan.Errors>0?1:0;
        }
    }
    internal string Dir;
    internal bool Auto=true, Reports=true;
    internal readonly Dictionary<string,string> Categories=new Dictionary<string,string>(CI);
    internal string KindOf(string exe){
        string title=Label(exe),value;
        return Categories.TryGetValue(title,out value)?value:Category.Guess(title);
    }
    internal SearchPlan Plan=new SearchPlan();
    internal DateTime LastSearch;
    bool searchedThisRun;
    string StateFile{get{return Path.Combine(Dir,"DerniereRecherche.txt");}}
    void ReadLastSearch(){
        try{
            long t;
            if(File.Exists(StateFile)&&Int64.TryParse(File.ReadAllText(StateFile),out t)&&t>0&&t<=DateTime.UtcNow.Ticks)
                LastSearch=new DateTime(t,DateTimeKind.Utc);
        }catch(Exception ex){log("Dernière recherche illisible • "+ex.GetType().Name);}
    }
    void SaveOptions(bool auto,bool reports,SearchPlan plan,bool block,bool closeAfter){
        var lines=new List<string>{auto?"auto":"validation",reports?"markdown":"sans-rapports",plan.Encode()};
        if(block)lines.Add("bloquer-win-g");
        if(closeAfter)lines.Add("fermer-apres-win-g");
        Save(Path.Combine(Dir,"Preferences.txt"),lines);
    }
    internal void Options(bool auto,bool reports,SearchPlan plan=null){
        plan=plan??Plan;
        SaveOptions(auto,reports,plan,BlockWinG,CloseAfterWinG);
        Auto=auto;Reports=reports;Plan=plan;Revision++;
        if(!Reports)ClearPerformance();
    }
    internal string ReportDir{get{return Path.Combine(Dir,"Rapports");}}
    static string Safe(string s){
        if(String.IsNullOrWhiteSpace(s))return "Non renseigné";
        return Regex.Replace(s,@"[\p{C}\x60<>\[\]!]"," ").Trim();
    }
    string ReportTitle(GameEvent e){return e.Software?e.App:e.BrowserName??Browser.NameFor(e.App)??Label(e.App);}
    internal void Report(GameEvent e,string existing=null){
        if(!Reports||!(e.Kind==GameEvent.Crash||e.Kind==GameEvent.Hang||e.Kind==GameEvent.Slow||e.Kind==GameEvent.Stutter))return;
        try{
            string title=ReportTitle(e);
            var prior=(e.Software?SoftwareRows:IsShell(e.App)?shellEvents:Rows).Where(x=>x!=e&&x.At<e.At&&x.Kind==e.Kind&&CI.Equals(ReportTitle(x),title)).OrderByDescending(x=>x.At).ToList();
            var md=new List<string>{"# "+e.Kind+" · "+Safe(title),"","## Observation","",
                "- Heure locale du PC — "+e.At.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz"),
                "- Catégorie — "+(e.Software?"Logiciel":Browser.NameFor(e.App)!=null?"Navigateur":IsShell(e.App)?"Explorateur Windows":KindOf(e.App)),
                "- Exécutable — "+Safe(e.App),
                "- Source — "+Safe(e.Source)+(e.Record!=0?" · journal Application, enregistrement "+e.Record:""),
                "- Module signalé — "+Safe(e.Module),"- Exception — "+Safe(e.Code),
                "","## Historique local","",
                "Observations antérieures de même type "+(e.Software?"pour ce logiciel dans les 500 dernières entrées des logiciels":IsShell(e.App)?"dans les 100 derniers incidents des navigateurs et de l’Explorateur de cette session":"dans les 500 dernières entrées de jeu")+" — "+prior.Count+"."};
            foreach(var p in prior.Take(3))md.Add("- "+p.At.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")+" · "+Safe(p.Module)+" · "+Safe(p.Code));
            if(!String.IsNullOrEmpty(e.Note)){
                md.Add("");md.Add("## Chaîne d’attente");md.Add("");
                md.Add(Safe(e.Note));md.Add("");md.Add("Les modules indiqués sont les points de départ des tâches. Leur présence ne prouve pas la cause du blocage.");
            }
            if(!e.Software&&!IsShell(e.App))PerformanceReport(e,md);
            md.Add("");md.Add("## Limites du diagnostic");md.Add("");
            if(e.Software)md.Add("Attribution par nom d’exécutable. Les installations homonymes ne sont pas distinguées.");
            if(e.BrowserName==null&&Browser.NameFor(e.App)!=null)
                md.Add("Identification par le nom de l’exécutable signalé par Windows. Aucune fenêtre attribuée.");
            md.Add(e.Kind==GameEvent.Stutter?"L’heure indiquée correspond au signalement ou à la détection. Les saccades sont comptées séparément des plantages et des gels.":
                e.Kind==GameEvent.Slow?"Windows a signalé une fenêtre sans réponse pendant au moins "+(IsShell(e.App)?"20":"30")+" secondes. Un chargement peut suffire.":"Le module signalé désigne le contexte de l’erreur. Il ne prouve pas sa cause.");
            md.Add("");md.Add("Rapport local de Vigie pour Windows 2.0.0. Vérifier les informations avant partage.");
            Directory.CreateDirectory(ReportDir);
            string file=existing??Path.Combine(ReportDir,e.At.ToString("yyyyMMdd-HHmmss-fff")+"-"+e.Record+"-"+Guid.NewGuid().ToString("N").Substring(0,8)+".md");
            Save(file,md);e.ReportPath=file;
        }catch(Exception ex){log("Rapport indisponible — "+ex.GetType().Name);}
    }
    internal void OpenReports(){
        try{
            Directory.CreateDirectory(ReportDir);
            Process.Start(new ProcessStartInfo(ReportDir){UseShellExecute=true});
        }catch{MessageBox.Show("Dossier inaccessible\n"+ReportDir);}
    }
    internal Task<Library> Scanning;
    internal Volumes Filter;
    internal readonly Dictionary<string,string> locations=new Dictionary<string,string>(CI);
    internal string LocationStatus(string name){
        string path;
        if(!locations.TryGetValue(name,out path))return "Ajout manuel";
        return Filter.Permits(path)?path.Substring(0,2):"Non actualisé"+(Volumes.Local(path)?" • "+path.Substring(0,2):"");
    }
    internal List<FoundTitle> Pending=new List<FoundTitle>();
    internal string Result="";
    internal bool Editing;
    bool manualScan;
    long earliestSearch=20000;
    internal bool IncludeLaunchers=true;
    internal void StartSearch(bool manual){
        if(Scanning!=null||Editing)return;
        var ids=labels.Keys.Concat(Names).ToArray();
        Result="Recherche en cours…";manualScan=manual;
        Scanning=Task.Run(()=>new Library(Dir,ids).Find(Dir,IncludeLaunchers));
    }
    internal void Discover(long now){
        if(Editing)return;
        if(Scanning==null){
            if(!Playing&&now>=earliestSearch&&Plan.Due(DateTime.UtcNow,LastSearch,searchedThisRun,SearchPlan.Uptime()))StartSearch(false);
            return;
        }
        if(!Scanning.IsCompleted||(!manualScan&&Playing))return;
        var task=Scanning;Scanning=null;
        try{
            var result=task.GetAwaiter().GetResult();
            Filter=result.Filter;Revision++;
            log("Volumes • "+Filter.Audit);
            if(!Filter.Active){
                Pending.Clear();Result=Filter.Summary;earliestSearch=Int64.MaxValue;
                return;
            }
            Pending=result.Items.OrderBy(x=>x.Key,StringComparer.CurrentCultureIgnoreCase).ToList();
            int n=Pending.Count;
            if(Auto&&n>0)Include(Pending.ToList());
            LastSearch=DateTime.UtcNow;searchedThisRun=true;earliestSearch=0;
            try{Save(StateFile,new[]{LastSearch.Ticks.ToString()});}
            catch(Exception ex){log("Date de recherche non enregistrée • "+ex.GetType().Name);}
            Result=DateTime.Now.ToString("HH:mm")+" • "+(n==0?"Aucun nouveau titre":n+(n==1?" titre":" titres")+(Auto?(n==1?" ajouté":" ajoutés"):" à valider"));
            if(result.Errors>0)Result+=" • "+result.Errors+" lecture(s) impossible(s)";
            log("Bibliothèques • "+Result);
        }catch(Exception ex){
            earliestSearch=now+(long)Plan.Delay.TotalMilliseconds;
            Result="Recherche incomplète. Voir le journal.";log(Result+" "+ex.GetType().Name);
        }
    }
    internal void Include(List<FoundTitle> additions){
        if(additions.Count==0)return;
        string path=Path.Combine(Dir,"Decouvertes.tsv");
        var current=Volumes.Load(Dir);
        if(!current.Active||additions.SelectMany(x=>x.Files).Any(x=>!current.Permits(x)))throw new IOException("Volumes à vérifier");
        var existing=current.Read(path);
        if(existing==null&&(current.Refused+current.Links+current.Errors>0))throw new IOException("Catalogue indisponible");
        var lines=existing!=null?existing.TrimEnd('\r','\n').Split('\n').Select(x=>x.TrimEnd('\r')).ToList():new List<string>{"Plateforme\tJeu\tExécutable\tFichier"};
        var accepted=new Dictionary<string,string>(CI);
        var set=new HashSet<string>(Names,CI);
        foreach(var entry in additions)foreach(var file in entry.Files){
            string exe=Path.GetFileName(file);
            if(!GameEvent.Valid(exe)||labels.ContainsKey(exe)||!set.Add(exe))continue;
            accepted[exe]=entry.Key;
            lines.Add(String.Join("\t",entry.Store,entry.Title,exe,file));
        }
        if(accepted.Count>0){
            Save(path,lines);
            try{if(File.Exists(config))Configure(set,Enabled,Silent,Rules,Categories);}
            catch{Save(path,lines.Take(lines.Count-accepted.Count));throw;}
            foreach(var kv in accepted)labels[kv.Key]=kv.Value;
            foreach(var file in additions.SelectMany(x=>x.Files))
                if(accepted.ContainsKey(Path.GetFileName(file)))locations[Path.GetFileName(file)]=file;
            Names=set;Resolve();Revision++;
        }
        Pending.RemoveAll(additions.Contains);
    }
    internal void Preferences(Func<bool> paused,Action<Form> verify=null){
        using(var form=CreatePreferences(paused,null)){
            if(verify==null)form.ShowDialog();else verify(form);
        }
    }
    internal Form CreatePreferences(Func<bool> paused,Action home){
            var form=new Form{Text="Paramètres du logiciel",StartPosition=FormStartPosition.CenterScreen,ClientSize=new Size(660,586),
                FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,Font=new Font("Segoe UI",10),AutoScaleMode=AutoScaleMode.Dpi};
            var tips=new ToolTip{InitialDelay=450,ReshowDelay=150,AutoPopDelay=15000};
            var tick=new Timer{Interval=600};
            form.Disposed+=delegate{tick.Dispose();tips.Dispose();};
            var auto=new CheckBox{Left=18,Top=18,Width=610,Text="Ajouter automatiquement les nouveaux titres détectés",Checked=Auto};
            var reports=new CheckBox{Left=18,Top=53,Width=610,Text="Rapports locaux et analyse des superpositions en jeu",Checked=Reports};
            var title=new Label{Left=18,Top=91,Width=620,Height=24,Text="Fréquence de recherche des nouveaux jeux"};
            var mode=new ComboBox{Name="Mode",Left=18,Top=119,Width=333,DropDownStyle=ComboBoxStyle.DropDownList};
            mode.Items.AddRange(new[]{"À intervalle régulier","À chaque redémarrage de Windows","À chaque lancement de Vigie","Manuellement uniquement"});
            var amount=new NumericUpDown{Left=363,Top=119,Width=85,Minimum=1,TextAlign=HorizontalAlignment.Right};
            var unit=new ComboBox{Name="Unite",Left=460,Top=119,Width=180,DropDownStyle=ComboBoxStyle.DropDownList};
            string[] units={"Minutes","Heures","Jours"};
            for(int i=0;i<units.Length;i++)unit.Items.Add(units[i]+" (1 à "+SearchPlan.Maximum(i)+")");
            var note=new Label{Left=18,Top=155,Width=625,Height=48};
            var find=new Button{Left=18,Top=210,Width=190,Height=34,Text="Rechercher maintenant"};
            var label=new Label{Left=222,Top=213,Width=418,Height=46};
            var drives=new Button{Name="Lecteurs",Left=18,Top=255,Width=190,Height=34,Text="Gérer les lecteurs…"};
            var volumes=new Label{Left=222,Top=253,Width=418,Height=42,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,ForeColor=Color.FromArgb(0,95,108)};
            volumes.TextChanged+=delegate{tips.SetToolTip(volumes,volumes.Text);};
            form.Controls.Add(drives);
            form.Controls.Add(volumes);
            var pending=new CheckedListBox{Left=18,Top=300,Width=622,Height=110,HorizontalScrollbar=true,CheckOnClick=true,IntegralHeight=false};
            var empty=new Label{Bounds=pending.Bounds,Text="Aucun nouveau titre à valider",TextAlign=ContentAlignment.MiddleCenter,
                BackColor=Color.White,ForeColor=Color.FromArgb(65,86,109),BorderStyle=BorderStyle.FixedSingle};
            form.Controls.Add(empty);
            pending.AccessibleName="Nouveaux titres à valider";
            var block=new CheckBox{Name="BloquerWinG",Left=18,Top=418,Width=620,Height=30,
                Text="Filtrer Win + G (Windows peut parfois quand même ouvrir la Game Bar)",Checked=BlockWinG};
            var after=new CheckBox{Name="FermerApresWinG",Left=18,Top=449,Width=620,Height=30,
                Text="Fermer automatiquement les nouveaux composants de la Game Bar après Win + G",Checked=CloseAfterWinG};
            var status=new Label{Name="EtatWinG",Left=18,Top=483,Width=622,Height=41,ForeColor=Color.FromArgb(0,95,108)};
            var accept=new Button{Left=18,Top=528,Width=164,Height=36,Text="Ajouter la sélection"};
            var open=new Button{Left=192,Top=528,Width=146,Height=36,Text="Voir les rapports"};
            var gameBar=new Button{Name="GameBar",Left=348,Top=528,Width=178,Height=36,Text=GameBarControl.Caption,TabIndex=10};
            tips.SetToolTip(block,block.Text+"\nLe filtre seul laisse les widgets ouverts.");
            tips.SetToolTip(after,after.Text+"\nPendant 4 secondes, Vigie cible les nouvelles instances vérifiées.\nUn flux ou un enregistrement peut être interrompu.");
            tips.SetToolTip(gameBar,"Vérifier les composants ouverts de la Game Bar et demander confirmation avant de les arrêter.");
            status.TextChanged+=delegate{tips.SetToolTip(status,status.Text);};
            gameBar.Click+=delegate{GameBarControl.Ask(form,log,()=>Filtering);};
            form.Controls.Add(gameBar);
            var close=new Button{Left=536,Top=528,Width=104,Height=36,Text="Fermer",DialogResult=DialogResult.OK};
            form.Controls.AddRange(new Control[]{auto,reports,title,mode,amount,unit,note,find,label,pending,block,after,status,accept,open,close});
            bool restoring=false,confirming=false;
            EventHandler changeWinG=delegate{
                if(restoring||(block.Checked==BlockWinG&&after.Checked==CloseAfterWinG))return;
                confirming=true;
                if(after.Checked&&!CloseAfterWinG&&MessageBox.Show(form,
                    "Après chaque Win + G, Vigie forcera pendant 4 secondes l’arrêt des nouvelles instances vérifiées de GameBar.exe, GameBarFTServer.exe et EdgeGameAssist.exe.\n\nUn flux ou un enregistrement peut être interrompu. Les instances déjà ouvertes seront conservées.\n\nActiver ce réglage sans autre confirmation à chaque appui ?",
                    "Fermeture automatique",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){
                    confirming=false;restoring=true;after.Checked=false;restoring=false;return;
                }
                confirming=false;
                try{ChangeWinG(block.Checked,after.Checked);}
                catch(Exception ex){
                    restoring=true;block.Checked=BlockWinG;after.Checked=CloseAfterWinG;restoring=false;
                    MessageBox.Show(form,"Modification du filtre impossible. "+ex.GetBaseException().Message,"Vigie");
                }
            };
            block.CheckedChanged+=changeWinG;after.CheckedChanged+=changeWinG;
            Action restore=delegate{
                restoring=true;auto.Checked=Auto;reports.Checked=Reports;
                mode.SelectedIndex=(int)Plan.Mode;unit.SelectedIndex=Plan.Unit;
                amount.Maximum=SearchPlan.Maximum(Plan.Unit);amount.Value=Plan.Amount;
                restoring=false;
            };
            restore();
            Action draw=delegate{
                restoring=true;block.Checked=BlockWinG;after.Checked=CloseAfterWinG;restoring=false;
                status.Text=(BlockWinG||CloseAfterWinG)&&!Listening?"Détection indisponible. Décoche puis recoche pour réessayer.":
                    WinGStatus??(CloseAfterWinG?"Fermeture automatique active pendant 4 secondes après chaque appui.\nLes flux et les enregistrements peuvent être interrompus.":
                    "Fermeture automatique désactivée.\nPour les widgets déjà ouverts, utilise « "+GameBarControl.Caption+" ».");
                amount.Enabled=unit.Enabled=Plan.Mode==SearchMode.Interval;
                volumes.Text=Filter.Summary;
                drives.Enabled=Scanning==null&&!Editing;
                note.Text=(Plan.Mode==SearchMode.Manual?"Seul le bouton ci-dessous lance une recherche.":"Les recherches automatiques attendent la fin du jeu détecté.")+
                    "\nRéglages enregistrés immédiatement."+(LastSearch==DateTime.MinValue?"":"  Dernière recherche le "+LastSearch.ToLocalTime().ToString("dd/MM/yyyy à HH:mm")+".");
                string state=Result;
                if(state.Length==0){
                    if(!Filter.Active)state="Vérifie Volumes.txt avant de relancer la recherche.";
                    else if(Plan.Mode==SearchMode.Manual)state="Recherche manuelle";
                    else if(Plan.Due(DateTime.UtcNow,LastSearch,searchedThisRun,SearchPlan.Uptime()))
                        state=Playing?"En attente de la fin du jeu":"Recherche prévue sous peu";
                    else if(Plan.Mode==SearchMode.Interval)state="Prochaine recherche le "+LastSearch.Add(Plan.Delay).ToLocalTime().ToString("dd/MM/yyyy à HH:mm");
                    else state=Plan.Mode==SearchMode.Windows?"Au prochain redémarrage de Windows":"Au prochain lancement de Vigie";
                }
                label.Text=paused()?"Surveillance suspendue":state;
                find.Enabled=!paused()&&Scanning==null&&!Editing;
                accept.Enabled=find.Enabled&&Pending.Count>0;
                pending.Visible=Pending.Count>0;empty.Visible=Pending.Count==0;
                if(pending.Items.Count!=Pending.Count||!pending.Items.Cast<FoundTitle>().SequenceEqual(Pending)){
                    pending.Items.Clear();pending.Items.AddRange(Pending.ToArray());
                }
            };
            EventHandler change=delegate{
                if(restoring)return;
                try{
                    Options(auto.Checked,reports.Checked,new SearchPlan((SearchMode)mode.SelectedIndex,(int)amount.Value,unit.SelectedIndex));
                }catch{restore();MessageBox.Show(form,"Impossible d’enregistrer les options.");}
                draw();
            };
            auto.CheckedChanged+=change;reports.CheckedChanged+=change;
            mode.SelectedIndexChanged+=change;amount.ValueChanged+=change;
            unit.SelectedIndexChanged+=delegate{
                if(restoring||unit.SelectedIndex<0)return;
                // Changing Maximum may also fire ValueChanged. Persist the final pair only once.
                restoring=true;
                try{amount.Maximum=SearchPlan.Maximum(unit.SelectedIndex);}
                finally{restoring=false;}
                change(unit,EventArgs.Empty);
            };
            drives.Click+=delegate{
                if(Editing||Scanning!=null)return;
                Editing=true;
                try{
                    var plan=DrivePlan.Read(Dir);
                    using(var dialog=new DriveDialog(plan)){
                        if(dialog.ShowDialog(form.TopLevelControl)==DialogResult.OK){
                            Filter=dialog.Saved;Revision++;earliestSearch=0;
                            Pending.RemoveAll(t=>t.Files.Any(path=>!Filter.Permits(path)));
                            Result="Lecteurs enregistrés. La prochaine recherche utilisera ces règles.";
                        }
                    }
                }catch(Exception ex){MessageBox.Show(form,"Lecteurs indisponibles. "+ex.Message,"Vigie pour Windows");}
                finally{Editing=false;draw();}
            };
            open.Click+=delegate{OpenReports();};find.Click+=delegate{StartSearch(true);draw();};
            accept.Click+=delegate{
                var chosen=pending.CheckedItems.Cast<FoundTitle>().ToList();
                if(chosen.Count==0){MessageBox.Show(form,"Coche les titres à ajouter.");return;}
                try{Include(chosen);Result=Pending.Count==0?"Sélection ajoutée":Pending.Count+(Pending.Count==1?" titre à valider":" titres à valider");draw();}
                catch{MessageBox.Show(form,"Impossible d’enregistrer les nouveaux titres.");}
            };
            if(home==null)form.CancelButton=close;
            else{close.Text="Accueil";close.DialogResult=DialogResult.None;close.Click+=delegate{home();};}
            draw();
            tick.Tick+=delegate{if(!restoring&&!confirming)draw();};
            form.VisibleChanged+=delegate{tick.Enabled=form.Visible;if(form.Visible)draw();};
            return form;
    }
}
}
