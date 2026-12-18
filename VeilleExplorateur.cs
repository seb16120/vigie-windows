// Vigie pour Windows - application locale WinForms pour le compte courant.
// Compilation x64 .NET Framework. Aucun service, aucune élévation.
using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Management;
using System.Threading;
using System.Linq;

namespace VeilleExplorateur {
static class Win {
    internal delegate bool EnumProc(IntPtr h, IntPtr param);
    [DllImport("user32.dll")] internal static extern bool EnumWindows(EnumProc fn, IntPtr arg);
    [DllImport("user32.dll")] internal static extern IntPtr GetShellWindow();
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] internal static extern IntPtr FindWindow(string cls, string name);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder buf, int size);
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll")] internal static extern bool IsHungAppWindow(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] internal static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] static extern IntPtr OpenInputDesktop(int flags, bool inherit, int access);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desk);
    [DllImport("wtsapi32.dll",CharSet=CharSet.Unicode)] static extern bool WTSQuerySessionInformation(IntPtr srv,int sess,int type,out IntPtr data,out int length);
    [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr data);
    internal static readonly int Session=Process.GetCurrentProcess().SessionId;
    internal static readonly string Explorer=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
    internal static readonly string Edge=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),@"Microsoft\Edge\Application\msedge.exe");
    internal static readonly string Edge64=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Microsoft\Edge\Application\msedge.exe");
    internal static bool IsEdge(string path) { return String.Equals(path,Edge,StringComparison.OrdinalIgnoreCase)||String.Equals(path,Edge64,StringComparison.OrdinalIgnoreCase); }
    internal static bool IsExplorer(string path){return String.Equals(path,Explorer,StringComparison.OrdinalIgnoreCase);}
    internal static bool Active() {
        if(GetSystemMetrics(0x2000)!=0) return false; // SM_SHUTTINGDOWN
        IntPtr data; int len;
        if(!WTSQuerySessionInformation(IntPtr.Zero,Session,8,out data,out len))return false;
        try { if(len<4||Marshal.ReadInt32(data)!=0)return false; } finally { WTSFreeMemory(data); }
        IntPtr d=OpenInputDesktop(0,false,1);
        if(d==IntPtr.Zero)return false;
        CloseDesktop(d); return true;
    }
    internal static string Class(IntPtr h) {
        StringBuilder buf=new StringBuilder(80);
        GetClassName(h,buf,buf.Capacity);return buf.ToString();
    }
    internal static int Owner(IntPtr h){ int id=0; if(h!=IntPtr.Zero)GetWindowThreadProcessId(h,out id);return id; }
    internal static int Desktop {get{return Owner(GetShellWindow());}}
    internal static int Tray {get{return Owner(FindWindow("Shell_TrayWnd",null));}}
    internal static bool Absent(){return GetShellWindow()==IntPtr.Zero && FindWindow("Shell_TrayWnd",null)==IntPtr.Zero;}
    internal static bool Dialog(int id){
        bool found=false;
        bool ok=EnumWindows(delegate(IntPtr h,IntPtr unused){
            if(Owner(h)==id && IsWindowVisible(h)){
                string c=Class(h);
                if(c=="OperationStatusWindow" || c=="#32770" || c=="ProgressDialog" || c=="TaskDialog"){found=true;return false;}
            }return true;
        },IntPtr.Zero);
        return found || !ok;
    }
    internal static string SafeRole(int id,BrowserOwner owner) {
        // Read only the subtype and parent, never log any command line.
        using(var query=new ManagementObjectSearcher("SELECT CommandLine,ParentProcessId FROM Win32_Process WHERE ProcessId="+id))
        using(var rows=query.Get()){
            foreach(ManagementObject row in rows)using(row){
                string cmd=(string)row["CommandLine"]??"";
                if(!IsUtil(cmd))return null;
                int parent=Convert.ToInt32(row["ParentProcessId"]);
                if(parent!=owner.Id)return null;
                using(var p=Process.GetProcessById(parent))
                if(p.SessionId==Session && p.StartTime.ToFileTimeUtc()==owner.Born && IsEdge(p.MainModule.FileName))return "Dialogue Edge";
            }
        }return null;
    }
    internal static bool IsUtil(string cmd){
        var tokens=cmd.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
        return tokens.Contains("--type=utility") && tokens.Contains("--utility-sub-type=chrome.mojom.UtilWin");
    }
}
static class Chain {
    [DllImport("advapi32.dll")] static extern IntPtr OpenThreadWaitChainSession(uint flags, IntPtr cb);
    [DllImport("advapi32.dll")] static extern void CloseThreadWaitChainSession(IntPtr s);
    [DllImport("advapi32.dll",SetLastError=true)] static extern bool GetThreadWaitChain(IntPtr s,IntPtr ctx,uint flags,uint tid,ref int count,IntPtr nodes,out bool cycle);
    [DllImport("kernel32.dll")] static extern IntPtr OpenThread(int rights, bool inheritable, uint id);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("ntdll.dll")] static extern int NtQueryInformationThread(IntPtr thread,int info,out IntPtr addr,int length,IntPtr ret);
    static string Origin(int pid,uint tid){
        IntPtr h=OpenThread(0x40,false,tid);
        if(h==IntPtr.Zero)return "";
        try {
            IntPtr a;
            if(NtQueryInformationThread(h,9,out a,IntPtr.Size,IntPtr.Zero)!=0)return "";
            using(var p=Process.GetProcessById(pid)){
                if(p.SessionId!=Win.Session)return "";
                string path=p.MainModule.FileName;
                if(!Win.IsExplorer(path)&&Browser.Identify(path)==null)return "";
                foreach(ProcessModule m in p.Modules){
                    long offset=a.ToInt64()-m.BaseAddress.ToInt64();
                    if(offset>=0 && offset<m.ModuleMemorySize)return " ["+m.ModuleName+"]";
                }
            }
        }catch(Exception){}finally{CloseHandle(h);}
        return "";
    }
    // WAITCHAIN_NODE_INFO x64: 2 DWORD + union alignée de 272 octets.
    public static string Read(uint tid,out HashSet<int> ids){
        ids=new HashSet<int>();
        IntPtr s=OpenThreadWaitChainSession(0,IntPtr.Zero);
        if(s==IntPtr.Zero)return "WCT indisponible";
        IntPtr b=Marshal.AllocHGlobal(16*280);
        try{
            int n=16;bool cycle;
            if(!GetThreadWaitChain(s,IntPtr.Zero,7,tid,ref n,b,out cycle))return "WCT erreur "+Marshal.GetLastWin32Error();
            string[] types={"?","Section critique","SendMessage","Mutex","ALPC","COM","Attente thread","Attente processus","Thread","COM activation","Inconnu","Socket","SMB"};
            var steps=new List<string>();
            for(int i=0;i<Math.Min(n,16);i++){
                IntPtr p=IntPtr.Add(b,i*280);int type=Marshal.ReadInt32(p);
                if(type==8){
                    int pid=Marshal.ReadInt32(p,8);uint thread=(uint)Marshal.ReadInt32(p,12);
                    ids.Add(pid);
                    steps.Add("PID "+pid+" TID "+thread+Origin(pid,thread));
                }else steps.Add(type>=0&&type<types.Length?types[type]:"?");
            }
            return (cycle?"Cycle : ":"")+String.Join(" → ",steps);
        }finally{CloseThreadWaitChainSession(s);Marshal.FreeHGlobal(b);}
    }
}
class Watch {
    internal IntPtr H; internal int Id; internal uint Tid; internal long Born;
    internal string ShellRole; internal bool IsFolder;
    internal BrowserWindow Web;
    internal string Role{get{return Web==null?ShellRole:Web.Role;}}
    internal string App{get{return Web==null?"explorer.exe":Web.App.Exe;}}
    internal string Key{get{return H+"-"+Id+"-"+Tid+"-"+Born+"-"+Role+
        (Web!=null&&Web.Owner!=null?"-"+Web.Owner.Key:"");}}
    internal static List<Watch> Scan(bool hungOnly){
        var result=new List<Watch>();int shell=Win.Desktop, tray=Win.Tray;
        if(!Win.EnumWindows(delegate(IntPtr h,IntPtr unused){
            try{
                string c=Win.Class(h);
                bool folder=c=="CabinetWClass"||c=="ExploreWClass";
                bool desk=c=="Shell_TrayWnd" || h==Win.GetShellWindow();
                bool dialog=c=="#32770";
                if(!folder&&!desk&&!dialog&&!Browser.MainClass(c))return true;
                if(!desk&&!Win.IsWindowVisible(h))return true;
                if(hungOnly&&!Win.IsHungAppWindow(h))return true;
                int id;uint tid=Win.GetWindowThreadProcessId(h,out id);
                if(id==0||tid==0)return true;
                using(var p=Process.GetProcessById(id)){
                    if(p.SessionId!=Win.Session)return true;
                    string name=p.ProcessName+".exe";
                    if(Browser.NameFor(name)==null&&!String.Equals(name,"explorer.exe",StringComparison.OrdinalIgnoreCase)&&
                        !(dialog&&String.Equals(name,"dllhost.exe",StringComparison.OrdinalIgnoreCase)))return true;
                    string path=p.MainModule.FileName;
                    var web=BrowserWindow.Read(h,path,c);
                    if(web==null&&!(Win.IsExplorer(path)&&(folder||desk||dialog)))return true;
                    long born=p.StartTime.ToFileTimeUtc();
                    int current;
                    if(p.HasExited||Win.GetWindowThreadProcessId(h,out current)!=tid||current!=id)return true;
                    result.Add(new Watch{H=h,Id=id,Tid=tid,Born=born,Web=web,
                        ShellRole=folder?"Dossier":(dialog?"Dialogue Explorateur":"Bureau"),
                        IsFolder=web==null&&folder&&id!=shell&&id!=tray});
                }
            }catch(Exception){}
            return true;
        },IntPtr.Zero))throw new InvalidOperationException("Énumération impossible");
        return result;
    }
}
class Policy {
    internal long Since=-1, Last=-1000000, Warmup;
    internal bool Attempted;
    internal Policy(long start){Warmup=start+30000;}
    internal void Reset(long now){Since=-1;Warmup=now+30000;}
    internal bool Ready(long now,bool absent,bool healthy){
        if(!absent){Since=-1;if(healthy)Attempted=false;return false;}
        if(Since<0)Since=now;
        return now>=Warmup && now-Since>=15000 && now-Last>=300000 && !Attempted;
    }
    internal void Mark(long now){Attempted=true;Last=now;}
}
class Incident {
    internal Watch Item;
    internal long Since;
    internal bool Reported;
    internal volatile string ActionRole;

}
class Guard : ApplicationContext {
    const string Title="Vigie pour Windows 2.1.0";
    readonly Games games=new Games(Dir,Log);
    readonly ToolStripMenuItem gameItem=new ToolStripMenuItem("Jeux et incidents…");
    MainView view;
    RegisteredWaitHandle reopen;
    static readonly string Dir=AppDomain.CurrentDomain.BaseDirectory;
    static readonly string LogPath=Path.Combine(Dir,"Journal.log");
    static readonly object LogLock=new object();
    readonly NotifyIcon icon=new NotifyIcon();
    readonly ContextMenuStrip menu=new ContextMenuStrip();
    readonly ToolStripMenuItem state=new ToolStripMenuItem("Initialisation");
    readonly ToolStripMenuItem recover=new ToolStripMenuItem("Examiner un blocage…");
    readonly ToolStripMenuItem pause=new ToolStripMenuItem("Suspendre la surveillance");
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly Policy policy=new Policy(0);
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    readonly Dictionary<string,Incident> events=new Dictionary<string,Incident>();
    long lastTick;
    bool paused, busy, missing, failed;
    volatile bool ending, locked, resetRequested;
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    static Icon FolderIcon(){
        using(var b=new Bitmap(32,32))
        using(var g=Graphics.FromImage(b)){
            g.Clear(Color.Transparent);
            g.FillRectangle(Brushes.Goldenrod,1,5,13,7);
            g.FillRectangle(Brushes.Gold,1,9,30,19);
            using(var blue=new Pen(Color.FromArgb(8,56,110),3)){
                g.DrawLines(blue,new Point[]{new Point(3,19),new Point(10,19),new Point(14,13),new Point(18,24),new Point(22,18),new Point(29,18)});
            }
            IntPtr h=b.GetHicon();
            try{using(var temp=Icon.FromHandle(h))return (Icon)temp.Clone();}
            finally{DestroyIcon(h);}
        }
    }
    static void Log(string text){
        try{lock(LogLock){
            if(File.Exists(LogPath)&&new FileInfo(LogPath).Length>524288){
                File.Copy(LogPath,LogPath+".1",true); File.WriteAllText(LogPath,"");
            }
            File.AppendAllText(LogPath,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"  "+text+Environment.NewLine,Encoding.UTF8);
        }}catch(Exception){}
    }
    void Notify(string msg){
        if(games.SuppressNotifications)return;
        icon.ShowBalloonTip(7000,Title,msg,ToolTipIcon.Info);
    }
    void Display(string text,bool waiting=false){
        state.Text=text;string tip=Title+" • "+text;
        if(tip.Length>63)tip=tip.Substring(0,63);
        if(icon.Text!=tip)icon.Text=tip;
        if(view!=null&&!view.IsDisposed)view.Sync(text,recover.Enabled,locked||ending||waiting);
    }
    void TogglePause(){
        paused=!paused;events.Clear();recover.Enabled=false;policy.Reset(clock.ElapsedMilliseconds);
        games.Reset();gameItem.Text="Jeux et incidents…";
        pause.Text=paused?"Reprendre la surveillance":"Suspendre la surveillance";
        Display(paused?"En pause":"Surveillance active");Log(state.Text);
    }
    void OpenView(MainView.Page page){
        if(ending)return;
        if(view==null||view.IsDisposed){
            view=new MainView(games,()=>paused,Tick,TogglePause,Review,
                ()=>ShowFile("Journal.log"),()=>ShowFile("Guide.txt"),()=>Watch.Scan(false));
            view.Icon=icon.Icon;
            view.FormClosed+=delegate{view=null;};
        }
        view.Sync(state.Text,recover.Enabled,locked||!Win.Active(),false);
        view.OpenPage(page);
    }
    void ShowFile(string name){
        try{Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"notepad.exe"),"\""+Path.Combine(Dir,name)+"\""){UseShellExecute=false});}
        catch{MessageBox.Show("Fichier local : "+Path.Combine(Dir,name),Title);}
    }
    internal Guard(EventWaitHandle request){
        state.Enabled=false; recover.Enabled=false;
        menu.Items.Add(state);
        menu.Items.Add("Ouvrir Vigie…",null,delegate{OpenView(MainView.Page.Home);});
        var separation=new ToolStripMenuItem("Dossiers"){Enabled=false};
        menu.Items.Add(separation);
        var browsers=new ToolStripMenuItem("Navigateurs");
        menu.Items.Add(browsers);
        menu.Opening+=delegate{
            if(paused){separation.Text="Dossiers • suivi suspendu";BrowserWindow.FillMenu(browsers,Enumerable.Empty<Watch>(),"suivi suspendu");return;}
            try{
                var windows=Watch.Scan(false);
                BrowserWindow.FillMenu(browsers,windows);
                var open=windows.Where(w=>w.Role=="Dossier").ToList();
                int count=open.Count(w=>w.IsFolder);
                separation.Text=open.Count==0?"Dossiers • aucune fenêtre":("Dossiers isolés du Bureau • "+count+" / "+open.Count);
            }catch{separation.Text="Dossiers • état indisponible";BrowserWindow.FillMenu(browsers,Enumerable.Empty<Watch>(),"état indisponible");}
        };
        menu.Items.Add(recover);
        recover.Click+=delegate{Review();};
        menu.Items.Add("Ouvrir le journal",null,delegate{ShowFile("Journal.log");});
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(gameItem);
        menu.Items.Add("Logiciels…",null,delegate{OpenView(MainView.Page.Software);});
        var stutter=new ToolStripMenuItem("Signaler des saccades");
        menu.Items.Add(stutter);
        menu.Items.Add(GameBarControl.Caption,null,delegate{GameBarControl.Ask(null,Log,()=>games.Filtering);});
        menu.Opening+=delegate{games.FillStutters(stutter,paused);};
        gameItem.Click+=delegate{OpenView(MainView.Page.Games);};
        menu.Items.Add("Fiabilité Windows",null,delegate{GameView.Reliability();});
        menu.Items.Add("Rapports Markdown",null,delegate{games.OpenReports();});
        var prefs=new ToolStripMenuItem("Paramètres du logiciel…");
        prefs.Click+=delegate{OpenView(MainView.Page.Settings);};
        menu.Items.Add(prefs);
        menu.Opening+=delegate{prefs.Text="Paramètres du logiciel…"+(games.Pending.Count==0?"":" ("+games.Pending.Count+" à valider)");};
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Mode d’emploi et retrait",null,delegate{ShowFile("Guide.txt");});
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(pause);
        pause.Click+=delegate{TogglePause();};
        menu.Items.Add("Quitter pour cette session",null,delegate{ExitThread();});
        icon.Icon=FolderIcon(); icon.ContextMenuStrip=menu;
        icon.DoubleClick+=delegate{if(recover.Enabled)Review();else OpenView(MainView.Page.Home);};
        icon.BalloonTipClicked+=delegate{if(recover.Enabled)Review();};
        Display("Surveillance active");icon.Visible=true;
        SystemEvents.SessionEnding+=Ending;
        SystemEvents.SessionSwitch+=Switched;
        timer.Interval=5000;timer.Tick+=delegate{Tick();};timer.Start();
        Log("Démarrage 2.1.0. Bureau PID "+Win.Desktop+", barre des tâches PID "+Win.Tray+".");
        Log("Découverte • "+games.Filter.Summary);
        games.StartWinG();
        var ui=SynchronizationContext.Current??new WindowsFormsSynchronizationContext();
        reopen=ThreadPool.RegisterWaitForSingleObject(request,delegate{
            if(!ending)ui.Post(delegate{if(!ending&&!busy&&!locked)OpenView(MainView.Page.Home);},null);
        },null,Timeout.Infinite,false);
        Tick();
    }
    void Ending(object sender,SessionEndingEventArgs args){ending=true;}
    void Switched(object sender,SessionSwitchEventArgs args){
        if(args.Reason==SessionSwitchReason.SessionLock)locked=true;
        if(args.Reason==SessionSwitchReason.SessionUnlock)locked=false;
        resetRequested=true;
    }
    protected override void ExitThreadCore(){
        ending=true;timer.Stop();SystemEvents.SessionEnding-=Ending;icon.Visible=false;
        if(reopen!=null)reopen.Unregister(null);
        if(view!=null&&!view.IsDisposed)view.Close();
        games.Dispose();
        SystemEvents.SessionSwitch-=Switched;
        Icon pic=icon.Icon;icon.Dispose();pic.Dispose();timer.Dispose();menu.Dispose();Log("Arrêt de la surveillance.");base.ExitThreadCore();
    }
    static bool CanRecover(Watch w){
        if(!Win.Active()||Win.Desktop==0||Win.Tray==0||w.Id==Win.Desktop||w.Id==Win.Tray)return false;
        int id;if(Win.GetWindowThreadProcessId(w.H,out id)!=w.Tid||id!=w.Id||!Win.IsHungAppWindow(w.H))return false;
        using(var p=Process.GetProcessById(id)){
            if(p.SessionId!=Win.Session||p.StartTime.ToFileTimeUtc()!=w.Born)return false;
            if(w.IsFolder)return Win.IsExplorer(p.MainModule.FileName)&& !Win.Dialog(id);
            if(w.Web!=null&&w.Web.Dialog&&Win.IsEdge(p.MainModule.FileName)&&Win.Class(w.H)=="#32770")
                return w.Web.EdgeCandidate(id,w.Born,BrowserOwner.Read(w.H))&&Win.SafeRole(id,w.Web.Owner)!=null;
        }return false;
    }
    void Probe(object obj){
        var e=(Incident)obj;Watch w=e.Item;
        try{
            HashSet<int> ids;
            string detail=Chain.Read(w.Tid,out ids);
            if(!ending&&games.Reports)games.ShellDelay(w,detail);
            Log(w.Role+" : "+detail+" (module de départ entre crochets, causalité non établie).");
            if(CanRecover(w))e.ActionRole=w.IsFolder?"Fenêtres de dossiers":"Dialogue Edge";
        }catch(Exception ex){Log("Diagnostic limité : "+ex.GetType().Name);}

    }
    void Review(){
        if(busy||ending||paused)return;
        busy=true;
        try{
            var entry=events.Values.Where(x=>x.Reported&&x.ActionRole!=null).OrderBy(x=>x.Since).FirstOrDefault();
            if(entry==null){
                var observed=events.Values.Where(x=>x.Reported&&x.Item.Web!=null).Select(x=>x.Item.Role).Distinct();
                MessageBox.Show(String.Join("\n",observed.Concat(new[]{"Diagnostic en cours ou aucune fermeture ciblée sûre. Le Bureau et les navigateurs principaux sont protégés. Consulter le journal pour les détails."})),Title);
                return;
            }
            var w=entry.Item;
            if(!CanRecover(w)){MessageBox.Show("L’état a changé ou un dialogue est ouvert. Aucune intervention.",Title);return;}
            string msg=w.IsFolder?
                "Fermer de force toutes les fenêtres de dossiers du processus "+w.Id+" ?\n\nUne copie ou un déplacement pourrait être interrompu. Vérifie qu’aucun transfert n’est en cours. Tu pourras rouvrir les dossiers ensuite.":
                "Fermer de force le dialogue auxiliaire Edge "+w.Id+" ?\n\nCela peut annuler la sélection ou le téléchargement en attente. Le navigateur principal reste ouvert.";
            if(MessageBox.Show(msg,Title,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            using(var target=Process.GetProcessById(w.Id)){
                // Keep a handle to the exact instance across the final checks.
                IntPtr handle=target.Handle;
                if(ending||target.HasExited||target.StartTime.ToFileTimeUtc()!=w.Born||!CanRecover(w)){
                    MessageBox.Show("État modifié. Aucune interruption.",Title);return;
                }
                target.Kill();Log("Arrêt confirmé par l’utilisateur : "+entry.ActionRole+" PID "+w.Id);
            }
        }catch(Exception ex){Log("Récupération non confirmée : "+ex.GetType().Name);MessageBox.Show("Impossible de confirmer la récupération. Voir le journal.",Title);}
        finally{busy=false;}
    }
    void Tick(){
        if(busy||paused||ending)return;
        long now=clock.ElapsedMilliseconds;
        try{
            bool active=Win.Active();
            if(!active||locked||resetRequested||now-lastTick>20000){
                resetRequested=false;
                games.Reset();
                policy.Reset(now);events.Clear();recover.Enabled=false;lastTick=now;Display("En attente de session active",true);return;
            }
            lastTick=now;
            try{
                games.Poll(now);
                games.Discover(now);
                string text=games.Playing?"Jeux et incidents • en jeu…":"Jeux et incidents…";
                if(games.ReaderError||games.ScanError||games.DiskError)text="Jeux et incidents • suivi limité…";
                if(gameItem.Text!=text)gameItem.Text=text;
            }catch(Exception ex){if(!games.ScanError)Log("Jeux : "+ex.GetType().Name);games.ScanError=true;}
            int shell=Win.Desktop, tray=Win.Tray;
            bool absent=shell==0&&tray==0, ok=shell!=0&&tray!=0;
            if(missing!=absent){
                missing=absent;Log(absent?"Bureau et barre absents. Vérification en cours.":"Interface de nouveau détectée.");
            }
            if(policy.Ready(now,absent,ok)&&!ending&&!locked&&Win.Absent()&&Win.Active()){
                policy.Mark(now);
                // Only start the Windows shell. Never terminate it.
                using(var started=Process.Start(new ProcessStartInfo(Win.Explorer){UseShellExecute=false})){
                    Log("Demande de relance du Bureau. PID "+(started==null?0:started.Id));
                }
                Notify("Bureau absent depuis au moins 15 secondes. Relance demandée.");
            }
            var current=Watch.Scan(true);var live=new HashSet<string>();
            foreach(Watch w in current){
                string key=w.Key;live.Add(key);
                Incident e;
                if(!events.TryGetValue(key,out e)){e=new Incident{Item=w,Since=now};events.Add(key,e);}
                if(!e.Reported&&now-e.Since>=20000){
                    bool first=!events.Values.Any(x=>x.Reported);
                    e.Reported=true;
                    Log(w.Role+" sans réponse persistante. PID "+w.Id+" TID "+w.Tid);
                    ThreadPool.QueueUserWorkItem(Probe,e);
                    if(first)Notify(w.Role+" sans réponse. Double-clique sur l’icône pour examiner les options.");
                }
            }
            foreach(string k in events.Keys.Where(k=>!live.Contains(k)).ToList()){
                var e=events[k];if(e.Reported)Log("Fin de l’alerte "+e.Item.Role+" PID "+e.Item.Id+".");
                events.Remove(k);
            }
            recover.Enabled=events.Values.Any(x=>x.Reported);
            Display(absent?(policy.Attempted?"Vérifier le Bureau":"Bureau absent"):(recover.Enabled?"Blocage détecté":(ok?"Surveillance active":"Interface partielle")));
            failed=false;
        }catch(Exception ex){if(!failed)Log("Vérification limitée : "+ex.GetType().Name);failed=true;Display("Vérification limitée");}
    }
    static void Check(bool v){if(!v)throw new InvalidOperationException("Test en échec");}
    static void Test(){
        Policy p=new Policy(0);
        Check(!p.Ready(0,true,false));Check(!p.Ready(15000,true,false));
        Check(!p.Ready(29000,false,true));Check(!p.Ready(30000,true,false));
        Check(!p.Ready(44999,true,false));Check(p.Ready(45000,true,false));
        p.Mark(45000);Check(!p.Ready(385000,true,false));Check(!p.Ready(390000,false,false));
        Check(!p.Ready(410000,true,false));Check(!p.Ready(411000,false,true));
        Check(!p.Ready(412000,true,false));Check(p.Ready(427000,true,false));p.Mark(427000);
        Check(!p.Ready(428000,false,true));Check(!p.Ready(429000,true,false));Check(!p.Ready(460000,true,false));
        p.Reset(730000);Check(!p.Ready(731000,true,false));Check(p.Ready(761000,true,false));
        Check(!Win.IsUtil("msedge.exe"));Check(!Win.IsUtil("--type=renderer --utility-sub-type=chrome.mojom.UtilWin"));
        Check(!Win.IsUtil("--type=utility --utility-sub-type=chrome.mojom.UtilWinX"));
        Check(Win.IsUtil("msedge.exe --type=utility --utility-sub-type=chrome.mojom.UtilWin"));
        Console.WriteLine("OK : délais, absence, réveil, anti-boucle, protection Edge.");
    }
    [STAThread] static int Main(string[] args){
        if(args.Length>0){
            Console.SetOut(new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false)){AutoFlush=true});
            if(args[0]=="--test"){Test();Games.Test();return 0;}
            if(args[0]=="--jeux")return Games.Verify();
            if(args[0]=="--volumes")return VolumeId.Describe();
            if(args[0]=="--inventaire")return Games.Inventory();
            if(args[0]=="--etat"){
                Console.WriteLine("Session active : "+Win.Active()+", bureau : "+Win.Desktop+", barre : "+Win.Tray);
                foreach(var w in Watch.Scan(false)){
                    Console.WriteLine(w.Role+" PID "+w.Id+" isolé="+w.IsFolder+" bloqué="+Win.IsHungAppWindow(w.H));
                    if(w.IsFolder){HashSet<int> ids;Console.WriteLine(Chain.Read(w.Tid,out ids));}
                }
                return 0;
            }
            return 2;
        }
        bool first;
        using(var request=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Vigie-Open-17C20986"))
        using(var single=new Mutex(true,@"Local\VeilleExplorateur-17C20986",out first)){
            if(!first){request.Set();return 0;}
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Guard(request));GC.KeepAlive(single);
        }return 0;
    }
}
}
