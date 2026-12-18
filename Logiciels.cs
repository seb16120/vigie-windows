using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;

namespace VeilleExplorateur {
partial class Games {
    internal readonly List<GameEvent> SoftwareRows=new List<GameEvent>();
    internal readonly HashSet<string> RunningSoftware=new HashSet<string>(CI);
    internal HashSet<string> SoftwareNames=new HashSet<string>(CI);
    volatile HashSet<string> activeSoftware=new HashSet<string>(CI);
    readonly Dictionary<IntPtr,WindowState> stalled=new Dictionary<IntPtr,WindowState>();
    internal bool SoftwareEnabled,SoftwareReadError,SoftwareWriteError;
    bool softwareDirty;
    string SoftwareFile{get{return Path.Combine(Dir,"Logiciels.txt");}}
    string SoftwareHistory{get{return Path.Combine(Dir,"Incidents-logiciels.tsv");}}
    sealed class WindowState : GameState {internal int Pid;}
    internal bool AvailableSoftware(string name){
        return GameEvent.Valid(name)&&name==name.Trim()&&!IsShell(name)&&!CI.Equals(name,"VeilleExplorateur.exe")&&
            !Names.Contains(name)&&!OverlayHistory.Known(name);
    }
    internal bool TracksSoftware(string name){return activeSoftware.Contains(name);}
    void LoadSoftware(){
        try{
            if(File.Exists(SoftwareFile)){
                string[] lines=File.ReadAllLines(SoftwareFile);
                if(lines.Length==0||(lines[0]!="#on"&&lines[0]!="#off")||lines.Skip(1).Any(s=>!GameEvent.Valid(s)))
                    throw new InvalidDataException();
                SoftwareNames=new HashSet<string>(lines.Skip(1),CI);
                SoftwareEnabled=lines[0]=="#on"&&SoftwareNames.Count>0;
            }
            if(File.Exists(SoftwareHistory)){
                foreach(string line in File.ReadLines(SoftwareHistory)){
                    var row=GameEvent.Unpack(line);
                    if(row==null||row.Kind==GameEvent.Stutter)continue;
                    row.Software=true;SoftwareRows.Add(row);
                    if(SoftwareRows.Count==500)break;
                }
            }
        }catch(Exception ex){
            SoftwareReadError=true;SoftwareEnabled=false;
            log("Lecture des logiciels impossible • "+ex.GetType().Name);
        }
    }
    void ResetSoftware(){
        stalled.Clear();RunningSoftware.Clear();
    }
    void ResolveSoftware(){
        var next=new HashSet<string>(CI);
        if(SoftwareEnabled)next.UnionWith(SoftwareNames.Where(AvailableSoftware));
        activeSoftware=next;
        RunningSoftware.RemoveWhere(name=>!next.Contains(name));
        foreach(var h in stalled.Where(pair=>!next.Contains(pair.Value.Name)).Select(pair=>pair.Key).ToList())stalled.Remove(h);
    }
    internal void ConfigureSoftware(IEnumerable<string> names,bool enabled){
        if(SoftwareReadError)throw new IOException("Vérifie les fichiers de suivi des logiciels avant de les modifier.");
        var next=new HashSet<string>(names,CI);
        if(next.Any(name=>!AvailableSoftware(name)&&!SoftwareNames.Contains(name)))
            throw new ArgumentException("Indique un nom .exe seul, en dehors du catalogue des jeux, des navigateurs et des superpositions.");
        enabled=enabled&&next.Count>0;
        Save(SoftwareFile,new[]{enabled?"#on":"#off"}.Concat(next.OrderBy(s=>s,CI)));
        SoftwareNames=next;SoftwareEnabled=enabled;ResolveSoftware();
    }
    internal IEnumerable<string> OpenSoftware(){
        var names=ProcessNames.Snapshot();
        var result=new HashSet<string>(CI);
        if(!Win.EnumWindows(delegate(IntPtr h,IntPtr unused){
            string name;
            if(Win.IsWindowVisible(h)&&names.TryGetValue(Win.Owner(h),out name)&&AvailableSoftware(name)&&!SoftwareNames.Contains(name))
                result.Add(name);
            return true;
        },IntPtr.Zero))throw new InvalidOperationException("Liste des fenêtres indisponible.");
        return result.OrderBy(x=>x,CI);
    }
    internal struct SoftwareWindow {
        internal readonly int Pid;
        internal readonly bool Hung;
        internal SoftwareWindow(int pid,bool hung){Pid=pid;Hung=hung;}
    }
    internal void ObserveSoftware(long now,Dictionary<int,string> present,Dictionary<IntPtr,SoftwareWindow> windows){
        RunningSoftware.Clear();RunningSoftware.UnionWith(present.Values);
        // Une fenêtre disparue ne prouve pas une reprise. Un changement de PID annule le délai.
        foreach(var pair in stalled.ToList()){
            var state=pair.Value;
            string name;SoftwareWindow current;
            bool exists=present.TryGetValue(state.Pid,out name)&&CI.Equals(name,state.Name);
            bool sameWindow=windows.TryGetValue(pair.Key,out current)&&current.Pid==state.Pid;
            if(exists&&sameWindow&&current.Hung)continue;
            if(state.Warned&&(!exists||sameWindow))
                WindowEvent(state.Name,exists?GameEvent.Back:GameEvent.Left);
            stalled.Remove(pair.Key);
        }
        foreach(var pair in windows){
            string name;
            if(!pair.Value.Hung||!present.TryGetValue(pair.Value.Pid,out name)||!TracksSoftware(name))continue;
            WindowState state;
            if(!stalled.TryGetValue(pair.Key,out state))
                stalled.Add(pair.Key,state=new WindowState{Pid=pair.Value.Pid,Name=name});
            if(state.Step(true,true,now)==GameEvent.Slow)WindowEvent(name,GameEvent.Slow);
        }
    }
    void WindowEvent(string name,string kind){
        AddSoftware(new GameEvent{Software=true,At=DateTime.UtcNow,App=name,Kind=kind,Source="Fenêtre"});
    }
    void AddSoftware(GameEvent e){
        if(!TracksSoftware(e.App))return;
        var prior=SoftwareRows.FirstOrDefault(x=>x.Same(e));
        if(prior!=null){
            if(e.Source=="Windows 1001"||e.Source==prior.Source)return;
            SoftwareRows.Remove(prior);
        }
        SoftwareRows.Insert(0,e);if(SoftwareRows.Count>500)SoftwareRows.RemoveAt(500);
        AdviceRevision++;softwareDirty=true;
        Report(e,prior==null?null:prior.ReportPath);
    }
    internal void SaveSoftwareHistory(){
        if(!softwareDirty)return;
        try{
            Save(SoftwareHistory,SoftwareRows.Select(x=>x.Pack()));
            softwareDirty=SoftwareWriteError=false;
        }catch(Exception ex){
            if(!SoftwareWriteError)log("Enregistrement des incidents logiciels impossible • "+ex.GetType().Name);
            SoftwareWriteError=true;
        }
    }
}
sealed class SoftwareView : UserControl {
    readonly Games games;
    readonly CheckBox enabled=new CheckBox{Text="Activer le suivi des logiciels sélectionnés",Name="SuiviLogiciels",AutoSize=true};
    readonly ComboBox input=new ComboBox{Name="NomLogiciel",AccessibleName="Nom du programme ou logiciel ouvert",Width=315,MaxLength=180};
    readonly Button add=ButtonFor("Ajouter",104),remove=ButtonFor("Retirer de la liste",164);
    readonly Label state=new Label{Dock=DockStyle.Fill,ForeColor=Color.FromArgb(0,98,107),AutoEllipsis=true};
    readonly Label hint=new Label{Dock=DockStyle.Fill,AutoEllipsis=true,UseMnemonic=false};
    readonly ListView apps=Table("Logiciels suivis"),history=Table("Incidents des logiciels");
    bool rendering,paused;
    int revision=-1;
    string filter;
    static ListView Table(string name){
        return new ListView{View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false,Name=name,
            HeaderStyle=ColumnHeaderStyle.Nonclickable,Dock=DockStyle.Fill,BorderStyle=BorderStyle.FixedSingle,
            ShowItemToolTips=true,AccessibleName=name};
    }
    static Button ButtonFor(string text,int width){
        var b=new Button{Text=text,Width=width,Height=34,FlatStyle=FlatStyle.Flat,BackColor=Color.White,Margin=new Padding(8,0,0,0)};
        b.FlatAppearance.BorderColor=Color.FromArgb(181,198,215);return b;
    }
    readonly Button tips=ButtonFor("Conseils et diagnostics",201);
    internal SoftwareView(Games data,Action<GameEvent> advice){
        games=data;Dock=DockStyle.Fill;AutoScroll=true;AutoScrollMinSize=new Size(780,480);
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=8,Padding=new Padding(20,14,20,12)};
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        foreach(int px in new[]{46,48,32,31,50,0,62,43})layout.RowStyles.Add(new RowStyle(px==0?SizeType.Percent:SizeType.Absolute,px==0?100:px));
        Controls.Add(layout);
        layout.Controls.Add(new Label{Text="Logiciels classiques",Dock=DockStyle.Fill,Font=new Font("Segoe UI",17,FontStyle.Bold)},0,0);
        layout.Controls.Add(new Label{Text="Choisis un logiciel ouvert dans la liste ou saisis son nom, par exemple notepad.exe.\nLe suivi couvre toutes les installations du même nom. Vigie ne ferme aucun logiciel.",Dock=DockStyle.Fill},0,1);
        layout.Controls.Add(enabled,0,2);layout.Controls.Add(state,0,3);
        var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};
        bar.Controls.AddRange(new Control[]{input,add,remove});layout.Controls.Add(bar,0,4);
        var area=new TableLayoutPanel{ColumnCount=2,RowCount=1,Dock=DockStyle.Fill,Margin=Padding.Empty};
        area.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,34));area.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,66));
        apps.Columns.Add("Logiciel",185);apps.Columns.Add("État",114);
        history.Columns.Add("Date et heure",135);history.Columns.Add("Logiciel",170);history.Columns.Add("Observation",146);history.Columns.Add("Source",134);
        apps.SizeChanged+=delegate{apps.Columns[0].Width=Math.Max(130,apps.ClientSize.Width-136);};
        history.SizeChanged+=delegate{history.Columns[1].Width=Math.Max(130,history.ClientSize.Width-437);};
        area.Controls.Add(apps,0,0);area.Controls.Add(history,1,0);layout.Controls.Add(area,0,5);
        hint.Padding=new Padding(0,7,0,0);layout.Controls.Add(hint,0,6);
        var footer=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};
        var reports=ButtonFor("Voir les rapports",162);reports.Click+=delegate{games.OpenReports();};
        tips.Click+=delegate{if(history.SelectedItems.Count>0)advice((GameEvent)history.SelectedItems[0].Tag);};
        var reliability=ButtonFor("Fiabilité Windows",164);reliability.Click+=delegate{GameView.Reliability();};
        footer.Controls.AddRange(new Control[]{reports,tips,reliability});layout.Controls.Add(footer,0,7);
        input.DropDown+=delegate{
            input.Items.Clear();
            if(paused)return;
            try{input.Items.AddRange(games.OpenSoftware().Cast<object>().ToArray());}
            catch{hint.Text="Liste indisponible. Tu peux saisir directement le nom du fichier .exe.";}
        };
        input.TextChanged+=delegate{add.Enabled=!games.SoftwareReadError&&input.Text.Trim().Length>0;};
        input.KeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.KeyCode==Keys.Enter&&!input.DroppedDown){e.SuppressKeyPress=true;add.PerformClick();}
        };
        enabled.CheckedChanged+=delegate{
            if(!rendering)Change(games.SoftwareNames,enabled.Checked);
        };
        add.Click+=delegate{
            string name=input.Text.Trim();
            if(games.SoftwareNames.Contains(name)){hint.Text="Ce logiciel figure déjà dans la liste.";return;}
            if(Change(games.SoftwareNames.Concat(new[]{name}),enabled.Checked)){input.Text="";SelectRow(name);}
        };
        remove.Click+=delegate{
            string name=Selected();
            if(name==null)return;
            Change(games.SoftwareNames.Where(n=>!String.Equals(n,name,StringComparison.OrdinalIgnoreCase)),enabled.Checked);
        };
        apps.SelectedIndexChanged+=delegate{if(!rendering)RefreshHistory();};
        history.SelectedIndexChanged+=delegate{if(!rendering)Describe();};
    }
    bool Change(IEnumerable<string> names,bool on){
        try{games.ConfigureSoftware(names,on);Render(paused);return true;}
        catch(Exception ex){Render(paused);hint.Text="Modification refusée. "+ex.Message;return false;}
    }
    string Selected(){return apps.SelectedItems.Count==0?null:apps.SelectedItems[0].Tag as string;}
    void SelectRow(string app){
        foreach(ListViewItem item in apps.Items)if((string)item.Tag==app){item.Selected=true;item.EnsureVisible();break;}
    }
    internal void Render(bool suspended){
        paused=suspended;rendering=true;
        try{
            enabled.Checked=games.SoftwareEnabled;
            enabled.Enabled=!games.SoftwareReadError&&games.SoftwareNames.Count>0;
            add.Enabled=!games.SoftwareReadError&&input.Text.Trim().Length>0;
            state.Text=games.SoftwareReadError?"Fichiers des logiciels illisibles. Suivi désactivé.":
                games.SoftwareWriteError?"Écriture de l’historique impossible. Vérifie le journal.":
                !enabled.Checked?(games.SoftwareNames.Count==0?"Suivi désactivé. Ajoute un logiciel puis coche la case pour démarrer.":"Suivi désactivé. La sélection est conservée."):
                paused?"Surveillance suspendue":games.ReaderError||games.ScanError?"Suivi limité. Vérifie le journal.":
                "Suivi actif   ·   "+games.RunningSoftware.Count+" en cours   ·   "+games.SoftwareRows.Count+
                (games.SoftwareRows.Count<2?" événement conservé":" événements conservés");
            var names=games.SoftwareNames.OrderBy(n=>n,StringComparer.OrdinalIgnoreCase).ToList();
            if(apps.Items.Count!=names.Count+1||!apps.Items.Cast<ListViewItem>().Skip(1).Select(i=>i.Text).SequenceEqual(names)){
                apps.Items.Clear();apps.Items.Add(new ListViewItem(new[]{"Tout l’historique",""}));
                foreach(var name in names)apps.Items.Add(new ListViewItem(new[]{name,""}){Tag=name,ToolTipText=name});
                apps.Items[0].Selected=true;
            }
            foreach(ListViewItem row in apps.Items){
                string name=row.Tag as string;if(name==null)continue;
                row.SubItems[1].Text=!games.AvailableSoftware(name)?"Déjà géré":!enabled.Checked?"Désactivé":
                    paused?"En pause":games.ScanError?"Inconnu":games.RunningSoftware.Contains(name)?"En cours":"En attente";
            }
        }finally{rendering=false;}
        RefreshHistory();
    }
    void RefreshHistory(){
        string name=Selected();
        remove.Enabled=name!=null&&!games.SoftwareReadError;
        if(filter==name&&revision==games.AdviceRevision)return;
        filter=name;revision=games.AdviceRevision;
        var prior=history.SelectedItems.Count==0?null:history.SelectedItems[0].Tag;
        rendering=true;history.BeginUpdate();
        try{
            history.Items.Clear();ListViewItem chosen=null;
            foreach(var e in games.SoftwareRows.Where(x=>name==null||String.Equals(x.App,name,StringComparison.OrdinalIgnoreCase))){
                var row=new ListViewItem(new[]{e.At.ToLocalTime().ToString("dd/MM/yy  HH:mm:ss"),e.App,e.Kind,e.Source}){Tag=e,ToolTipText=e.App};
                history.Items.Add(row);if(prior==e)chosen=row;
            }
            if(history.Items.Count>0)(chosen??history.Items[0]).Selected=true;
        }finally{history.EndUpdate();rendering=false;}
        Describe();
    }
    void Describe(){
        tips.Enabled=false;
        if(history.SelectedItems.Count==0){
            hint.Text="Aucun incident sélectionné. Les fermetures ordinaires ne sont pas enregistrées. Retirer un logiciel conserve son historique.";
            return;
        }
        var e=(GameEvent)history.SelectedItems[0].Tag;
        tips.Enabled=e.Kind==GameEvent.Slow||e.Kind==GameEvent.Crash||e.Kind==GameEvent.Hang;
        hint.Text=e.App+"   ·   "+e.Kind+(e.Module==""?"":"   ·   "+e.Module)+(e.Code==""?"":"   ·   "+e.Code)+"\n"+
            (e.Kind==GameEvent.Slow?"Une fenêtre est restée sans réponse pendant au moins 30 secondes. Un chargement peut suffire.":
             e.Kind==GameEvent.Back?"La fenêtre répond de nouveau.":e.Kind==GameEvent.Left?"Le processus a disparu après un blocage. La cause reste inconnue.":
             "Windows a signalé cet incident. Le module indiqué ne suffit pas à en déterminer la cause.");
    }
}
}
