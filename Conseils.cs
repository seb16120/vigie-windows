using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace VeilleExplorateur {
sealed class Advice {
    internal string Title,Evidence,Confidence,Try,Undo;
    internal GameEvent Incident;
    internal bool Settings;
    public override string ToString(){return Title;}
    internal bool Matches(string query,DateTime? from,DateTime? to){
        var e=Incident;
        if(e==null)return query.Length==0&&!from.HasValue&&!to.HasValue;
        DateTime day=e.At.ToLocalTime().Date;
        if((from.HasValue&&day<from.Value)||(to.HasValue&&day>to.Value))return false;
        if(query.Length==0)return true;
        string fields=String.Join(" ",Title,e.App,e.Module,e.Code,e.Source,e.NearbyOverlay,DiagnosticExport.Category(e));
        return System.Globalization.CultureInfo.CurrentCulture.CompareInfo.IndexOf(fields,query,
            System.Globalization.CompareOptions.IgnoreCase|System.Globalization.CompareOptions.IgnoreNonSpace)>=0;
    }
}

partial class Games {
    internal int AdviceRevision;
    internal IEnumerable<Advice> Suggestions(){
        if(!Filter.Active)yield return new Advice{Title="Découverte des jeux suspendue",Settings=true,
            Evidence="Aucune liste de lecteurs autorisés valide pour ce dossier. Le catalogue existant reste disponible.",
            Confidence="Élevée sur la suspension. Un fichier absent ou une identité de disque modifiée peuvent l’expliquer.",
            Try="Dans Paramètres du logiciel, ouvre Gérer les lecteurs. Autorise le lecteur de Vigie et ceux où tu souhaites rechercher des jeux.",
            Undo="Rétablis les choix précédents ou restaure la copie de Volumes.txt après avoir quitté Vigie."};
        if(ReaderError||DiskError||ScanError||SoftwareReadError||SoftwareWriteError)yield return new Advice{Title="Suivi des incidents limité",
            Evidence=String.Join("  ",new[]{ReaderError?"Lecture du journal Windows indisponible.":"",
                DiskError?"Erreur sur les données des jeux.":"",ScanError?"Observation des processus incomplète.":"",
                SoftwareReadError?"Fichiers des logiciels illisibles.":"",SoftwareWriteError?"Enregistrement des incidents logiciels impossible.":""}.Where(x=>x!="")),
            Confidence="Élevée sur l’erreur signalée. L’historique peut être incomplet.",
            Try="Ouvre le journal depuis l’accueil et relève l’heure de la dernière erreur. Compare-la au Moniteur de fiabilité.",
            Undo="Ferme les deux fenêtres. Cette vérification ne change aucun réglage."};
        var history=Rows.Concat(SoftwareRows).Concat(shellEvents).Where(e=>e.Kind==GameEvent.Crash||e.Kind==GameEvent.Hang||
            e.Kind==GameEvent.Stutter||e.Kind==GameEvent.Slow).OrderByDescending(e=>e.At).ToList();
        foreach(var e in history){
            bool shell=IsShell(e.App),web=Browser.NameFor(e.App)!=null;
            var a=new Advice{Incident=e,Title=e.At.ToLocalTime().ToString("dd/MM/yyyy  HH:mm:ss")+"   ·   "+e.Kind+"   ·   "+ReportTitle(e)};
            var prior=history.Where(x=>x.Software==e.Software&&x.At<e.At&&(e.At-x.At).TotalDays<=30&&x.Kind==e.Kind&&CI.Equals(e.App,x.App)).ToList();
            a.Evidence="Source  ·  "+e.Source+"     |     "+prior.Count+" cas antérieur"+(prior.Count>1?"s":"")+" du même type sur 30 jours dans l’historique disponible.";
            if(!String.IsNullOrEmpty(e.Module))a.Evidence+="\nModule signalé  ·  "+e.Module;
            if(!String.IsNullOrEmpty(e.Code))a.Evidence+="   "+e.Code;
            if(e.Drop!=null)a.Evidence+="\n"+e.Drop;
            if(e.Software){
                a.Confidence=prior.Count>0?"Moyenne sur la répétition de l’incident. La cause reste incertaine.":"Faible sur la cause. Plusieurs installations peuvent partager ce nom.";
                a.Try=e.Kind==GameEvent.Crash?"Vérifie l’heure dans Fiabilité Windows. Après avoir sauvegardé ton travail, compare le démarrage du logiciel à vide et avec une copie de test.":
                    "Laisse les opérations en cours se terminer. Compare ensuite le délai sur un document de test ou une fenêtre vide.";
                a.Undo="Ferme la fenêtre de test et retrouve ton espace de travail habituel.";
            }else if(e.Kind==GameEvent.Stutter&&e.NearbyOverlay!=null){
                a.Evidence+="\nLancement ou apparition proche  ·  "+e.NearbyOverlay;
                a.Confidence="Faible sur la cause. La proximité dans le temps ne prouve pas l’effet de cette superposition.";
                a.Try="Hors enregistrement, masque uniquement la superposition "+e.NearbyOverlay+" et rejoue la même scène avec les mêmes réglages.";
                a.Undo="Réactive la superposition et compare à nouveau la même scène.";
            }else if(e.Kind==GameEvent.Stutter){
                a.Confidence=e.Drop==null?"Faible. Aucune mesure de cadence associée dans cet historique.":"Moyenne sur la baisse estimée. La cause reste inconnue.";
                a.Try="Note le préréglage graphique du jeu. Rejoue la même scène avec un niveau de qualité inférieur et compare les saccades.";
                a.Undo="Remets le préréglage initial avant le prochain essai.";
            }else if(web){
                a.Confidence="Faible sur la cause. Une boîte de dialogue peut attendre une réponse du système.";
                a.Try="Sur une page ordinaire, ouvre Enregistrer sous. Compare le délai avec un dossier local connu, puis annule sans enregistrer.";
                a.Undo="Reviens au dossier initial s’il était accessible. Laisse le navigateur ouvert.";
            }else if(shell){
                a.Confidence="Faible sur la cause. Un dossier ou une extension peut retarder la réponse.";
                a.Try="Une fois les transferts terminés, ouvre une autre fenêtre sur un dossier local connu et compare les délais.";
                a.Undo="Ferme uniquement cette fenêtre de test.";
            }else if(e.Kind==GameEvent.Crash){
                int same=String.IsNullOrEmpty(e.Module)?0:prior.Count(x=>CI.Equals(x.Module,e.Module));
                a.Confidence=same>0?"Moyenne sur la répétition du même module. Cela ne démontre pas sa responsabilité.":
                    "Faible sur la cause. Un rapport de plantage ne suffit pas à identifier le responsable.";
                if(same>0)a.Evidence+="\nMême module dans "+same+" cas antérieur"+(same>1?"s.":".");
                a.Try="Compare cet horaire dans Fiabilité Windows. Si le jeu le permet, teste ensuite une partie en mode fenêtré en conservant la même résolution.";
                a.Undo="Rétablis le mode d’affichage initial. Ne supprime aucun fichier du jeu.";
            }else{
                bool back=Rows.Where(x=>x.At>e.At&&CI.Equals(x.App,e.App)).OrderBy(x=>x.At).Select(x=>x.Kind).FirstOrDefault()==GameEvent.Back;
                if(back)a.Evidence+="\nUne reprise a été observée ensuite.";
                a.Confidence=back?"Moyenne sur un ralentissement temporaire. La cause reste incertaine.":"Faible sur la cause. Un chargement peut suffire à déclencher cette alerte.";
                a.Try="Au prochain chargement comparable, ferme uniquement les fenêtres de superposition non nécessaires, hors enregistrement. Compare le délai.";
                a.Undo="Rouvre les fenêtres de superposition après le test.";
            }
            yield return a;
        }
    }
}

sealed class AdviceView : UserControl {
    readonly Games games;
    readonly ComboBox select=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Observation à examiner"};
    readonly Label[] values=new Label[4];
    readonly Button settings=new Button{Text="Paramètres du logiciel",Size=new Size(194,36)};
    readonly TextBox search=new TextBox{Name="Recherche",AccessibleName="Rechercher un incident",Dock=DockStyle.Fill};
    readonly CheckBox useStart=DateSwitch("Du"),useEnd=DateSwitch("Au");
    readonly DateTimePicker start=DateFilter("Du"),end=DateFilter("Au");
    readonly Label count=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Color.FromArgb(0,98,107)};
    readonly Button preview=new Button{Name="Exporter",Text="Aperçu anonymisé…",Enabled=false,Size=new Size(176,36)};
    List<Advice> entries=new List<Advice>();
    bool resetting;
    int revision=-1,shellRevision=-1,flags=-1;
    static DateTimePicker DateFilter(string name){
        return new DateTimePicker{Name=name,AccessibleName=name,Enabled=false,Format=DateTimePickerFormat.Custom,
            CustomFormat="dd/MM/yyyy",Dock=DockStyle.Fill};
    }
    static CheckBox DateSwitch(string name){
        return new CheckBox{Name="Activer"+name,Text=name,AutoSize=true,Anchor=AnchorStyles.Left};
    }
    static Label Caption(string text){
        return new Label{Text=text,AutoSize=true,Anchor=AnchorStyles.Left};
    }
    TableLayoutPanel Filters(){
        var filters=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=7,RowCount=1,Margin=Padding.Empty};
        foreach(int width in new[]{-1,0,-1,133,-1,133,124})
            filters.ColumnStyles.Add(new ColumnStyle(width<0?SizeType.AutoSize:width==0?SizeType.Percent:SizeType.Absolute,width==0?100:Math.Max(width,0)));
        var reset=new Button{Name="Reinitialiser",Text="Réinitialiser",Dock=DockStyle.Fill};
        filters.Controls.Add(Caption("Recherche"),0,0);filters.Controls.Add(search,1,0);
        filters.Controls.Add(useStart,2,0);filters.Controls.Add(start,3,0);
        filters.Controls.Add(useEnd,4,0);filters.Controls.Add(end,5,0);
        filters.Controls.Add(reset,6,0);
        reset.Click+=delegate{ClearFilters();search.Focus();};
        search.TextChanged+=delegate{ApplyFilters();};
        useStart.CheckedChanged+=delegate{start.Enabled=useStart.Checked;ApplyFilters();};
        useEnd.CheckedChanged+=delegate{end.Enabled=useEnd.Checked;ApplyFilters();};
        start.ValueChanged+=delegate{ApplyFilters();};end.ValueChanged+=delegate{ApplyFilters();};
        return filters;
    }
    internal AdviceView(Games data,Action openSettings){
        games=data;Dock=DockStyle.Fill;AutoScroll=true;AutoScrollMinSize=new Size(780,600);
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,MinimumSize=new Size(780,600),ColumnCount=1,RowCount=10,Padding=new Padding(24,12,24,8)};
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        foreach(int px in new[]{42,34,38,32,38,-32,-22,-25,-21,52})layout.RowStyles.Add(new RowStyle(px>0?SizeType.Absolute:SizeType.Percent,Math.Abs(px)));
        Controls.Add(layout);
        layout.Controls.Add(new Label{Text="Conseils et diagnostics",Dock=DockStyle.Fill,Font=new Font("Segoe UI",17,FontStyle.Bold)},0,0);
        layout.Controls.Add(new Label{Text="Recherche par application, incident, source ou module. Coche une date pour limiter la période.",Dock=DockStyle.Fill},0,1);
        layout.Controls.Add(Filters(),0,2);layout.Controls.Add(count,0,3);
        layout.Controls.Add(select,0,4);
        var headers=new[]{"Indices disponibles","Niveau de confiance","Essai proposé","Retour en arrière"};
        for(int i=0;i<4;i++){
            var row=new TableLayoutPanel{BackColor=Color.White,Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Padding=new Padding(12,5,12,5)};
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,190));row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            row.Controls.Add(new Label{Dock=DockStyle.Fill,Text=headers[i],TextAlign=ContentAlignment.MiddleLeft,
                ForeColor=Color.FromArgb(0,98,107),Font=new Font("Segoe UI",10,FontStyle.Bold)},0,0);
            values[i]=new Label{Dock=DockStyle.Fill,UseMnemonic=false,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};
            row.Controls.Add(values[i],1,0);layout.Controls.Add(row,0,i+5);
        }
        var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(0,5,0,0)};
        var reports=new Button{Text="Voir les rapports",Size=new Size(158,36)};
        var reliability=new Button{Text="Fiabilité Windows",Size=new Size(161,36)};
        reports.Click+=delegate{games.OpenReports();};reliability.Click+=delegate{GameView.Reliability();};
        settings.Click+=delegate{openSettings();};
        preview.Click+=delegate{
            using(var dialog=new ExportPreview(DisplayedIncidents()))dialog.ShowDialog(this);
        };
        buttons.Controls.AddRange(new Control[]{preview,reports,reliability,settings});layout.Controls.Add(buttons,0,9);
        select.SelectedIndexChanged+=delegate{Describe();};
    }
    IEnumerable<GameEvent> DisplayedIncidents(){
        return select.Items.Cast<Advice>().Where(a=>a.Incident!=null).Select(a=>a.Incident);
    }
    void ClearFilters(){
        resetting=true;
        try{search.Clear();useStart.Checked=false;useEnd.Checked=false;}finally{resetting=false;}
        ApplyFilters();
    }
    void Describe(){
        var a=select.SelectedItem as Advice;
        if(a==null)return;
        values[0].Text=a.Evidence;values[1].Text=a.Confidence;values[2].Text=a.Try;values[3].Text=a.Undo;
        settings.Visible=a.Settings;
    }
    internal void SelectIncident(GameEvent incident){
        UpdateList();
        if(!DisplayedIncidents().Contains(incident))ClearFilters();
        var item=select.Items.Cast<Advice>().FirstOrDefault(a=>a.Incident==incident);
        if(item!=null)select.SelectedItem=item;
    }
    internal void UpdateList(){
        int state=(games.Filter.Active?1:0)|(games.ReaderError?2:0)|(games.DiskError?4:0)|(games.ScanError?8:0)|
            (games.SoftwareReadError?16:0)|(games.SoftwareWriteError?32:0);
        if(select.DroppedDown||(revision==games.Revision&&shellRevision==games.AdviceRevision&&flags==state))return;
        revision=games.Revision;shellRevision=games.AdviceRevision;flags=state;
        entries=games.Suggestions().ToList();
        ApplyFilters();
    }
    void ApplyFilters(){
        if(resetting)return;
        DateTime? from=useStart.Checked?start.Value.Date:(DateTime?)null;
        DateTime? to=useEnd.Checked?end.Value.Date:(DateTime?)null;
        string query=search.Text.Trim();
        var matches=entries.Where(a=>a.Matches(query,from,to)).ToList();
        int n=matches.Count(a=>a.Incident!=null),total=entries.Count(a=>a.Incident!=null);
        bool invalid=from>to;
        count.Text=invalid?"La date de début est postérieure à la date de fin.":
            total==0?"Aucun incident à exporter":
            n+" sur "+total+(total>1?" incidents":" incident")+"   ·   "+(n==0?"Aucun incident à exporter":"L’aperçu inclut tous les incidents affichés");
        count.ForeColor=invalid?Color.Firebrick:Color.FromArgb(0,98,107);
        preview.Enabled=n>0;
        if(matches.Count==0){
            bool filtered=query.Length>0||from.HasValue||to.HasValue;
            matches.Add(new Advice{Title=invalid?"Période incorrecte":filtered?"Aucun incident correspondant":"Aucun incident à examiner",
                Evidence=filtered?"Aucun incident ne correspond à ces filtres.":"Aucune anomalie exploitable dans les données locales.",
                Confidence="Données insuffisantes pour une hypothèse.",
                Try=filtered?"Modifie la période ou la recherche, ou clique sur Réinitialiser.":"En cas de ralentissement en jeu, utilise « Signaler des saccades » dans le menu du dossier jaune.",
                Undo="Aucun réglage à rétablir."});
        }
        select.DropDownWidth=Math.Max(select.Width,750);
        var old=select.SelectedItem as Advice;
        int index=old==null?-1:matches.FindIndex(a=>a.Incident==old.Incident&&a.Title==old.Title);
        select.BeginUpdate();
        try{select.Items.Clear();select.Items.AddRange(matches.ToArray());select.SelectedIndex=Math.Max(0,index);}
        finally{select.EndUpdate();}
    }
}
}
