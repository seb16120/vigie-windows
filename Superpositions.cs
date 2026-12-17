// Diagnostic local. Seuls les composants connus sont retenus, jamais les titres de fenêtres.
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VeilleExplorateur {
sealed class OverlayHistory {
    static readonly Dictionary<string,string> known=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
        {"GameBar.exe","Xbox Game Bar"},{"GameBarFTServer.exe","Xbox Game Bar (arrière-plan)"},
        {"EdgeGameAssist.exe","Edge Game Assist"},{"NVIDIA Overlay.exe","NVIDIA Overlay"},
        {"NVIDIA Share.exe","NVIDIA Share"},{"Discord.exe","Discord (client)"},
        {"DiscordHookHelper.exe","Discord (assistant)"},{"DiscordHookHelper64.exe","Discord (assistant)"},
        {"DiscordOverlay.exe","Discord Overlay"},{"GameOverlayUI.exe","Steam"},
        {"MSI_Companion_SDK.exe","MSI Companion"},{"RTSS.exe","RivaTuner"},
        {"UbisoftGameLauncherOverlay.exe","Ubisoft"},{"IGOProxy64.exe","EA"},
        {"EOSOverlayRenderer-Win64-Shipping.exe","Epic Games"}
    };
    sealed class Sample {
        internal DateTime At,Start;
        internal string Name;
        internal int Id;
        internal bool Visible,Appeared,Helper;
    }
    readonly List<Sample> samples=new List<Sample>();
    DateTime last;
    internal void Clear(){samples.Clear();last=DateTime.MinValue;}
    [DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(IntPtr h,int attribute,out int result,int size);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    internal static bool Visible(IntPtr h){
        int cloaked;
        return !IsIconic(h)&&DwmGetWindowAttribute(h,14,out cloaked,4)==0&&cloaked==0;
    }
    internal static bool Known(string exe){return known.ContainsKey(exe);}
    static bool IsHelper(string exe){
        return exe.Equals("GameBarFTServer.exe",StringComparison.OrdinalIgnoreCase)||
            exe.Equals("Discord.exe",StringComparison.OrdinalIgnoreCase)||
            exe.StartsWith("DiscordHookHelper",StringComparison.OrdinalIgnoreCase);
    }
    static DateTime Started(int id){
        try{
            using(var p=Process.GetProcessById(id))
                if(p.SessionId==Win.Session)return p.StartTime.ToUniversalTime();
        }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        return DateTime.MinValue;
    }
    internal bool Observe(DateTime now,Dictionary<int,string> names,HashSet<int> visible,Func<int,DateTime> start=null){
        if(now<last||(now-last).TotalSeconds>20)Clear();
        samples.RemoveAll(s=>(now-s.At).TotalSeconds>210);
        bool trigger=false;
        foreach(var pair in names){
            string name;
            if(!known.TryGetValue(pair.Value,out name))continue;
            var old=samples.LastOrDefault(s=>s.Id==pair.Key&&s.Name==name&&s.At==last);
            var began=old==null?(start??Started)(pair.Key):old.Start;
            if(began>now)began=DateTime.MinValue;
            var s1=new Sample{At=now,Id=pair.Key,Name=name,Start=began,Visible=visible.Contains(pair.Key),Helper=IsHelper(pair.Value)};
            s1.Appeared=s1.Visible&&last!=DateTime.MinValue&&(old==null||!old.Visible);
            samples.Add(s1);
            // A client or background helper alone does not establish that the overlay opened.
            if(!s1.Helper&&(s1.Appeared||(old==null&&(now-began).TotalSeconds<=10)))trigger=true;
        }
        last=now;
        if(samples.Count>2048)samples.RemoveRange(0,samples.Count-2048);
        return trigger;
    }
    internal string Nearby(DateTime at,LeagueFrames.Drop drop){
        var sample=samples.LastOrDefault(s=>!s.Helper&&s.At<=at&&(at-s.At).TotalSeconds<=180&&
            ((s.Appeared&&(drop!=null?drop.Near(s.At):(at-s.At).TotalSeconds<=10))||
             (s.Start!=DateTime.MinValue&&s.Start<=at&&(drop!=null?drop.Near(s.Start):(at-s.Start).TotalSeconds<=10))));
        return sample==null?null:sample.Name;
    }
    internal IEnumerable<string> Describe(DateTime at,LeagueFrames.Drop drop){
        var recent=samples.Where(s=>s.At<=at&&(at-s.At).TotalSeconds<=180).ToList();
        if(recent.Count==0){
            yield return "Aucun composant connu observé dans les trois minutes précédentes. Les observations peuvent être incomplètes.";
            yield break;
        }
        foreach(var group in recent.GroupBy(s=>s.Name).OrderBy(g=>g.Key)){
            var latest=group.Last();
            var began=group.Max(s=>s.Start);
            var appeared=group.LastOrDefault(s=>s.Appeared);
            string line=group.Key+" · "+(began==DateTime.MinValue?"lancement inconnu":"dernier lancement "+began.ToLocalTime().ToString("dd/MM HH:mm:ss"));
            if(appeared!=null)line+=" · fenêtre apparue vers "+Clock(appeared.At);
            else if(group.Any(s=>s.Visible))line+=" · fenêtre déjà visible";
            line+=" · dernière observation "+Clock(latest.At);
            if(drop!=null&&!latest.Helper){
                if(group.Any(s=>s.Appeared&&drop.Near(s.At)))line+=" · apparition proche de la baisse";
                else if(group.Any(s=>s.Start!=DateTime.MinValue&&drop.Near(s.Start)))line+=" · lancement proche de la baisse";
            }
            yield return line;
        }
    }
    internal static string Clock(DateTime t){return t.ToLocalTime().ToString("HH:mm:ss");}
}

static class LeagueFrames {
    internal const string Exe="League of Legends.exe";
    internal sealed class Drop {
        internal DateTime From,To;
        internal int Before,After;
        internal bool Near(DateTime t){return t>=From.AddSeconds(-10)&&t<=To.AddSeconds(5);}
        public override string ToString(){
            return "LoL · environ "+Before+" → "+After+" FPS · intervalle estimé de "+OverlayHistory.Clock(From)+" à "+OverlayHistory.Clock(To);
        }
    }
    // Additionner les durées, car game.time ne suit pas l'horloge pendant le chargement.
    internal static Drop Parse(string csv,DateTime created,DateTime at,DateTime? trigger,out bool measured){
        measured=false;
        if(String.IsNullOrEmpty(csv)||created==DateTime.MinValue||created>at||(at-created).TotalHours>8)return null;
        var rows=csv.Split('\n');
        var columns=rows[0].TrimEnd('\r').Split(',');
        int frame=Array.IndexOf(columns,"game.frametime_average"),duration=Array.IndexOf(columns,"stats.duration");
        if(frame<0||duration<0)return null;
        DateTime end=created;
        double previous=0;
        Drop best=null;
        foreach(string row in rows.Skip(1)){
            if(String.IsNullOrWhiteSpace(row))continue;
            var fields=row.TrimEnd('\r').Split(',');
            double seconds,average;
            if(fields.Length<=Math.Max(frame,duration)||
                !Double.TryParse(fields[duration],NumberStyles.Float,CultureInfo.InvariantCulture,out seconds)||
                !(seconds>0&&seconds<=60))break;
            var from=end;end=end.AddSeconds(seconds);
            if(end>at)break;
            if(seconds<5||seconds>15||!Double.TryParse(fields[frame],NumberStyles.Float,CultureInfo.InvariantCulture,out average)||
               !(average>=0.0005&&average<=1)){previous=0;continue;}
            double fps=1/average;
            if(previous>0&&(at-end).TotalSeconds<=180){
                measured=true;
                var drop=new Drop{From=from,To=end,Before=(int)Math.Round(previous),After=(int)Math.Round(fps)};
                if(fps<=previous*0.70&&previous-fps>=10&&(!trigger.HasValue||drop.Near(trigger.Value))&&
                    (best==null||drop.Before-drop.After>best.Before-best.After))best=drop;
            }
            previous=fps;
        }
        return best;
    }
    internal static Drop Read(Volumes volumes,string exe,DateTime at,DateTime? trigger,out bool measured){
        measured=false;
        if(!volumes.Permits(exe)||!exe.EndsWith(@"\Game\"+Exe,StringComparison.OrdinalIgnoreCase))return null;
        try{
            string root=Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(exe)),@"Logs\GameLogs");
            const string format="yyyy-MM-dd'T'HH-mm-ss";
            foreach(string folder in volumes.Children(root,true).OrderByDescending(x=>x,StringComparer.Ordinal)){
                string stamp=Path.GetFileName(folder);
                DateTime local;
                if(!DateTime.TryParseExact(stamp,format,CultureInfo.InvariantCulture,DateTimeStyles.None,out local))continue;
                if(local>at.ToLocalTime())continue;
                if((at.ToLocalTime()-local).TotalHours>8||TimeZoneInfo.Local.IsAmbiguousTime(local))return null;
                DateTime created;
                string csv=volumes.Read(Path.Combine(folder,stamp+"_netstats.csv"),512*1024,out created);
                if(created==DateTime.MinValue||Math.Abs((created-local.ToUniversalTime()).TotalSeconds)>60)return null;
                return Parse(csv,created,at,trigger,out measured);
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
        return null;
    }
}

partial class Games {
    internal readonly OverlayHistory Overlays=new OverlayHistory();
    readonly Dictionary<string,DateTime> recentGames=new Dictionary<string,DateTime>(CI);
    DateTime? pending;
    DateTime lastDrop;
    internal void ClearPerformance(){
        Overlays.Clear();recentGames.Clear();pending=null;lastDrop=DateTime.MinValue;
    }
    internal bool ObservePlay(DateTime now,Dictionary<int,string> present,Dictionary<int,string> snapshot,HashSet<int> visible){
        foreach(var app in present.Values)recentGames[app]=now;
        foreach(var app in recentGames.Keys.ToArray())
            if(now<recentGames[app]||(now-recentGames[app]).TotalSeconds>180)recentGames.Remove(app);
        if(recentGames.Count==0){ClearPerformance();return false;}
        if(!Reports){Overlays.Clear();pending=null;return false;}
        if(present.Count==0){pending=null;return false;}
        bool opening=Overlays.Observe(now,snapshot,visible);
        if(!present.Values.Contains(LeagueFrames.Exe,CI)){pending=null;return false;}
        if(opening&&!pending.HasValue)pending=now;
        if(!pending.HasValue||(now-pending.Value).TotalSeconds<25)return false;
        var trigger=pending;pending=null;
        bool measured;
        var drop=Frames(now,trigger,out measured);
        if(drop==null||(drop.To-lastDrop).TotalSeconds<60)return false;
        lastDrop=drop.To;
        return Add(new GameEvent{App=LeagueFrames.Exe,At=now,Kind=GameEvent.Stutter,
            Source="LoL · FPS",Drop=drop});
    }
    LeagueFrames.Drop Frames(DateTime at,DateTime? trigger,out bool measured){
        measured=false;
        string path;
        return locations.TryGetValue(LeagueFrames.Exe,out path)?LeagueFrames.Read(Filter,path,at,trigger,out measured):null;
    }
    internal void PerformanceReport(GameEvent e,List<string> md){
        md.Add("");md.Add("## Performances et superpositions");md.Add("");
        if(CI.Equals(e.App,LeagueFrames.Exe)){
            bool measured=false;
            var drop=e.Drop??Frames(e.At,null,out measured);
            e.Drop=drop;
            md.Add(drop!=null?drop.ToString():measured?"Pas de baisse marquée dans les intervalles disponibles.":"Données de cadence indisponibles pour cette partie.");
            md.Add("Estimations à partir des durées moyennes par image du journal local de LoL. Seuil de baisse entre intervalles consécutifs de 30 % et 10 FPS au minimum.");
        }else md.Add("Cadence non mesurée pour ce titre.");
        md.Add("");md.Add("Composants observés dans les trois minutes précédentes, en heure locale");md.Add("");
        e.NearbyOverlay=Overlays.Nearby(e.At,e.Drop);
        foreach(string line in Overlays.Describe(e.At,e.Drop))md.Add("- "+line);
        md.Add("");md.Add("Un lancement ou une fenêtre visible ne prouve ni une superposition dans le jeu ni la cause d’une baisse. Le relevé toutes les 5 secondes peut manquer une apparition brève.");
    }
    internal void FillStutters(ToolStripMenuItem menu,bool paused){
        while(menu.DropDownItems.Count>0)menu.DropDownItems[0].Dispose();
        if(!paused)foreach(string exe in recentGames.Keys.Where(Tracks).OrderBy(Label)){
            string app=exe;
            var item=menu.DropDownItems.Add((Label(app)+" · "+app).Replace("&","&&"));
            item.Click+=delegate{
                if(!recentGames.ContainsKey(app)||!Tracks(app))return;
                if(Add(new GameEvent{At=DateTime.UtcNow,App=app,Kind=GameEvent.Stutter,Source="Signalement"}))SaveHistory();
            };
        }
        menu.Enabled=menu.DropDownItems.Count>0;
    }
}
}
