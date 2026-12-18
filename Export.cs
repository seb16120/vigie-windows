using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace VeilleExplorateur {
static class DiagnosticExport {
    internal static string Category(GameEvent e){
        if(e.Software)return "Logiciel";
        if(String.Equals(e.App,"explorer.exe",StringComparison.OrdinalIgnoreCase))return "Explorateur";
        return Browser.NameFor(e.App)!=null?"Navigateur":"Jeu";
    }
    // Ne jamais recopier de champ libre du journal, du filtre ou des rapports locaux.
    static string Source(string source){
        switch(source){
            case "Windows 1000":return "Windows 1000";
            case "Windows 1001":return "Windows 1001";
            case "Windows 1002":return "Windows 1002";
            case "Signalement":return "Signalement manuel";
            case "LoL · FPS":return "Estimation de cadence";
            default:return "Autre observation";
        }
    }
    internal static string Summary(IEnumerable<GameEvent> incidents){
        var groups=incidents.Where(e=>e.Kind==GameEvent.Crash||e.Kind==GameEvent.Slow||
            e.Kind==GameEvent.Hang||e.Kind==GameEvent.Stutter)
            .GroupBy(e=>new {Area=Category(e),e.Kind,Origin=Source(e.Source)})
            .OrderBy(g=>g.Key.Area).ThenBy(g=>g.Key.Kind).ThenBy(g=>g.Key.Origin).ToList();
        if(groups.Count==0)return "";
        int total=groups.Sum(g=>g.Count());
        var lines=new List<string>{"# Vigie pour Windows — Bilan des incidents","",
            total+(total==1?" incident retenu":" incidents retenus"),""};
        foreach(var group in groups)
            lines.Add("- "+group.Key.Area+" · "+group.Key.Kind+" · "+group.Key.Origin+" — "+group.Count());
        lines.Add("");lines.Add("Ces observations ne permettent pas à elles seules de déterminer la cause des incidents.");
        return String.Join(Environment.NewLine,lines);
    }
}

sealed class ExportPreview : Form {
    readonly string snapshot;
    internal ExportPreview(IEnumerable<GameEvent> incidents){
        snapshot=DiagnosticExport.Summary(incidents);
        Text="Aperçu de l’export anonymisé";StartPosition=FormStartPosition.CenterParent;
        Font=new Font("Segoe UI",10);MinimumSize=new Size(520,360);ClientSize=new Size(704,476);
        BackColor=Color.FromArgb(244,247,251);ForeColor=Color.FromArgb(22,42,66);
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=3,ColumnCount=1,Padding=new Padding(16)};
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,50));
        layout.Controls.Add(new Label{AutoSize=true,Dock=DockStyle.Fill,Padding=new Padding(0,0,0,10),
            Text="Vérifie le texte complet avant de l’enregistrer. Les noms, dates et détails techniques privés sont omis. Vigie n’envoie rien."},0,0);
        layout.Controls.Add(new TextBox{Name="TexteExport",AccessibleName="Contenu du fichier Markdown",Multiline=true,ReadOnly=true,
            BackColor=Color.White,ForeColor=ForeColor,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,Text=snapshot},0,1);
        var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(0,5,0,0)};
        var cancel=new Button{Text="Annuler",DialogResult=DialogResult.Cancel,Size=new Size(102,36)};
        var save=new Button{Text="Enregistrer sous…",Enabled=snapshot.Length>0,Size=new Size(176,36)};
        save.Click+=delegate{ChooseFile();};
        CancelButton=cancel;buttons.Controls.AddRange(new Control[]{cancel,save});
        layout.Controls.Add(buttons,0,2);Controls.Add(layout);
        ActiveControl=cancel;
    }
    internal void SaveNew(string path){
        if(snapshot.Length==0||!String.Equals(Path.GetExtension(path),".md",StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Vérifie le contenu et l’extension .md du fichier.");
        using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        using(var writer=new StreamWriter(file,new UTF8Encoding(false)))writer.Write(snapshot);
    }
    void ChooseFile(){
        using(var dialog=new SaveFileDialog{Title="Créer un nouveau fichier Markdown",FileName="Vigie-incidents.md",
            Filter="Markdown (*.md)|*.md",DefaultExt="md",RestoreDirectory=true,OverwritePrompt=false}){
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            try{SaveNew(dialog.FileName);DialogResult=DialogResult.OK;}
            catch(Exception ex){MessageBox.Show(this,"Enregistrement impossible. Choisis un nouveau nom en .md dans un dossier accessible.\n\n"+ex.Message,
                Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }
    }
}
}
