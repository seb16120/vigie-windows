// Conserver le même handle de la vérification à l'arrêt.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace VeilleExplorateur {
static class GameBarControl {
    internal const string Caption="Arrêter la Game Bar";
    const string Xbox="Microsoft.XboxGamingOverlay_8wekyb3d8bbwe",Assist="Microsoft.Edge.GameAssist_8wekyb3d8bbwe";
    static readonly Dictionary<string,string> packages=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
        {"GameBar.exe",Xbox},{"GameBarFTServer.exe",Xbox},{"EdgeGameAssist.exe",Assist}
    };
    [DllImport("kernel32.dll")] static extern SafeProcessHandle OpenProcess(int access,bool inherit,int id);
    [DllImport("kernel32.dll")] static extern bool ProcessIdToSessionId(int id,out int session);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(SafeProcessHandle h,int flags,StringBuilder name,ref int length);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetPackageFamilyName(SafeProcessHandle h,ref int count,StringBuilder family);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetPackageFullName(SafeProcessHandle h,ref int count,StringBuilder name);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetPackagePathByFullName(string name,ref int count,StringBuilder path);
    [DllImport("kernel32.dll")] static extern bool TerminateProcess(SafeProcessHandle h,uint code);
    [DllImport("kernel32.dll")] static extern bool GetProcessTimes(SafeProcessHandle h,out long born,out long exit,out long kernel,out long user);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(SafeProcessHandle h,uint milliseconds);
    const int Query=0x1000,Synchronize=0x100000,Terminate=1;
    internal static bool Matches(string exe,int session,string family,string folder,string image){
        string expected;
        return session==Win.Session&&packages.TryGetValue(exe,out expected)&&expected==family&&
            !String.IsNullOrEmpty(folder)&&String.Equals(Path.Combine(folder,exe),image,StringComparison.OrdinalIgnoreCase);
    }
    static bool Verified(SafeProcessHandle h,int id,string exe){
        if(h.IsInvalid)return false;
        int session,f=256,n=256,p=32768,i=32768;
        var family=new StringBuilder(f);var full=new StringBuilder(n);
        var folder=new StringBuilder(p);var image=new StringBuilder(i);
        return ProcessIdToSessionId(id,out session)&&GetPackageFamilyName(h,ref f,family)==0&&
            GetPackageFullName(h,ref n,full)==0&&GetPackagePathByFullName(full.ToString(),ref p,folder)==0&&
            QueryFullProcessImageName(h,0,image,ref i)&&Matches(exe,session,family.ToString(),folder.ToString(),image.ToString());
    }
    static IEnumerable<KeyValuePair<int,string>> Candidates(){
        return ProcessNames.Snapshot().Where(x=>packages.ContainsKey(x.Value)).OrderBy(x=>x.Value);
    }
    internal static void VerifyOnly(Action<string> output){
        foreach(var pair in Candidates()){
            using(var h=OpenProcess(Query,false,pair.Key))
                output(pair.Value+(Verified(h,pair.Key,pair.Value)?" • identité vérifiée":" • non vérifié"));
        }
    }
    static bool busy;
    internal sealed class LaunchCheck {
        const long Duration=4*TimeSpan.TicksPerSecond;
        readonly long press;
        readonly bool close;
        readonly HashSet<Tuple<int,long>> attempted=new HashSet<Tuple<int,long>>();
        bool seen,failed,existing;
        int stopped;
        internal LaunchCheck(long pressTime,bool autoClose){press=pressTime;close=autoClose;}
        internal bool Current(long now){return press>0&&now>=press&&now-press<Duration;}
        internal string Status {
            get{
                if(failed)return "Arrêt non confirmé.\nVérifie les composants avec « "+Caption+" ».";
                if(stopped>0)return "Arrêts confirmés après Win + G · "+stopped+(existing?" · Composants antérieurs conservés.":"");
                if(seen)return "Nouveau composant détecté malgré le filtre Win + G.";
                if(existing)return "Composants déjà présents avant Win + G, laissés ouverts.";
                return "Aucun nouveau composant détecté après Win + G.";
            }
        }
        // L'identité et la date de création proviennent du même processus.
        internal void Consider(long now,int pid,long born,bool verified,Func<bool> stop){
            if(!verified||!Current(now)||born<=0||born>now)return;
            if(born<=press){existing=true;return;}
            seen=true;
            if(!close||!attempted.Add(Tuple.Create(pid,born)))return;
            if(stop())stopped++;else failed=true;
        }
        internal bool Poll(Action<string> log){
            if(busy||!Win.Active())throw new InvalidOperationException();
            if(!Current(DateTime.UtcNow.ToFileTimeUtc()))return false;
            foreach(var pair in Candidates()){
                using(var h=OpenProcess(Query|Synchronize|(close?Terminate:0),false,pair.Key)){
                    long born,exit,kernel,user;
                    if(!Verified(h,pair.Key,pair.Value)||!GetProcessTimes(h,out born,out exit,out kernel,out user)){
                        if(close)failed=true;
                        continue;
                    }
                    Consider(DateTime.UtcNow.ToFileTimeUtc(),pair.Key,born,true,delegate{
                        if(WaitForSingleObject(h,0)!=258||!Win.Active()||!Current(DateTime.UtcNow.ToFileTimeUtc()))return false;
                        bool ok=TerminateProcess(h,1)&&WaitForSingleObject(h,100)==0;
                        log("Game Bar • arrêt automatique • "+pair.Value+" (PID "+pair.Key+")"+(ok?" • confirmé":" • non confirmé"));
                        return ok;
                    });
                }
            }
            return true;
        }
    }
    internal static string Shortcut(bool blocked){
        return blocked?"Même avec le filtre, Win + G peut rouvrir la Game Bar.":"Win + G reste disponible.";
    }
    internal static async void Ask(IWin32Window owner,Action<string> log,Func<bool> blocked){
        if(busy)return;
        busy=true;
        var targets=new Dictionary<SafeProcessHandle,string>();
        try{
            var excluded=new List<string>();
            foreach(var pair in Candidates()){
                var handle=OpenProcess(Query|Synchronize|Terminate,false,pair.Key);
                try{
                    if(Verified(handle,pair.Key,pair.Value))targets.Add(handle,pair.Value+" (PID "+pair.Key+")");
                    else excluded.Add(pair.Value);
                }finally{if(!targets.ContainsKey(handle))handle.Dispose();}
            }
            string skipped=excluded.Count==0?"":"\n\nAccès ou identité non vérifiés, ignorés · "+String.Join(", ",excluded);
            if(targets.Count==0){
                MessageBox.Show(owner,(excluded.Count==0?"Aucun des trois composants n’est en cours dans ta session.":"Aucun arrêt possible.")+skipped,"Xbox Game Bar");
                return;
            }
            string prompt="Mettre fin aux processus suivants ?\n\n"+String.Join("\n",targets.Values)+skipped+
                "\n\nLe flux et les widgets seront interrompus. Termine d’abord tout enregistrement pour ne pas le perdre."+
                "\n\n"+Shortcut(blocked())+" Windows peut aussi relancer certains composants.";
            if(MessageBox.Show(owner,prompt,"Arrêter la Game Bar",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            if(!Win.Active()){MessageBox.Show(owner,"Session inactive. Aucun arrêt demandé.","Xbox Game Bar");return;}
            foreach(var target in targets){
                if(WaitForSingleObject(target.Key,0)!=258)continue;
                bool ok=TerminateProcess(target.Key,1);
                log("Game Bar • "+target.Value+(ok?" • arrêt demandé":" • arrêt refusé"));
            }
            await Task.Delay(900);
            var active=Candidates().Select(x=>x.Value).Distinct().ToArray();
            string result=active.Length==0?"Les trois composants sont absents de ta session. "+Shortcut(blocked()):
                "Encore présents ou relancés · "+String.Join(", ",active)+". Aucun nouvel arrêt automatique.";
            log("Game Bar • "+result);
            MessageBox.Show(owner,result,"Xbox Game Bar");
        }catch(Exception ex){
            log("Game Bar • vérification interrompue • "+ex.GetType().Name);
            MessageBox.Show("Impossible de confirmer l’état de la Game Bar. Vérifie le Gestionnaire des tâches.","Xbox Game Bar");
        }finally{
            foreach(var h in targets.Keys)h.Dispose();
            busy=false;
        }
    }
}
}
