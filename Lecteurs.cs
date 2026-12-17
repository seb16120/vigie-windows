using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Text;

namespace VeilleExplorateur {
sealed class DrivePlan {
    internal const string Allow="Autoriser",Ignore="Ignorer",Deny="Exclure le disque";
    internal readonly List<VolumeId> Ids;
    internal readonly string[] Choices;
    internal readonly string Home;
    readonly string dir,original;
    readonly List<string> retained=new List<string>();
    internal DrivePlan(string folder,List<VolumeId> ids,string data){
        dir=folder;Home=dir.Substring(0,2).ToUpperInvariant();Ids=ids;original=data;
        if(!ids.Any(v=>v.Letter==Home))throw new IOException("Le lecteur de Vigie n’est pas identifié.");
        var lines=(data??"").Split('\n');
        var rules=Volumes.Rules(lines);
        if(rules==null)throw new IOException("Volumes.txt est invalide. Consulte le guide avant de le corriger.");
        var keys=new HashSet<string>(ids.Select(v=>v.Rule(false)));
        if(keys.Count!=ids.Count||ids.GroupBy(v=>v.Letter).Any(g=>g.Count()>1))
            throw new IOException("Lettres ou identités ambiguës.");
        int n=0;
        foreach(string raw in lines){
            string line=raw.Trim();
            if(line=="")continue;
            if(line.StartsWith("#"))retained.Add(raw.TrimEnd('\r'));
            else{
                var rule=rules[n++];
                if(!keys.Contains(rule.Rule(false)))retained.Add(raw.TrimEnd('\r'));
            }
        }
        Choices=ids.Select(v=>{
            var exact=rules.Where(r=>r.Rule(false)==v.Rule(false)).ToList();
            if(exact.Count>1)throw new IOException("Plusieurs règles pour "+v.Letter+" dans Volumes.txt.");
            if(exact.Count==1)return exact[0].Denied?Deny:Allow;
            return data==null&&v.Letter==Home?Allow:Ignore;
        }).ToArray();
    }
    internal static DrivePlan Read(string dir){
        var ids=VolumeId.Snapshot();
        var home=Volumes.Home(dir,ids);
        if(!home.VerifiedDirectory(dir))throw new IOException("Dossier de Vigie non vérifié.");
        string path=Path.Combine(dir,"Volumes.txt");
        string data=home.Read(path,65536);
        if(data==null&&(home.Errors!=0||home.Refused!=0||home.Links!=0||File.Exists(path)))
            throw new IOException("Impossible de vérifier Volumes.txt. Aucun remplacement.");
        return new DrivePlan(dir,ids,data);
    }
    internal string[] Build(string[] values){
        if(values.Length!=Ids.Count)throw new InvalidOperationException();
        var lines=new List<string>(retained);
        for(int i=0;i<Ids.Count;i++){
            string choice=values[i];
            if(choice!=Allow&&choice!=Ignore&&choice!=Deny)throw new InvalidOperationException("Choix manquant.");
            if(Ids[i].Letter==Home&&choice!=Allow)throw new InvalidOperationException("Autorise "+Home+" pour le dossier de Vigie.");
            if(choice!=Ignore)lines.Add(Ids[i].Rule(choice==Deny));
        }
        var parsed=Volumes.Parse(lines,Ids);
        for(int i=0;i<Ids.Count;i++){
            bool active=parsed.Permits(Ids[i].Letter+@"\Vigie");
            if(active!=(values[i]==Allow))
                throw new InvalidOperationException("Conflit pour "+Ids[i].Letter+" Vérifie les exclusions du même disque et les anciennes lettres dans Volumes.txt.");
        }
        return lines.ToArray();
    }
    internal Volumes Save(string[] values){
        string[] lines=Build(values);
        string data=String.Join(Environment.NewLine,lines)+Environment.NewLine;
        if(Encoding.UTF8.GetByteCount(data)>65536)throw new IOException("Configuration trop longue.");
        var now=Read(dir);
        if(original!=now.original||!Ids.Select(x=>x.Rule(false)).SequenceEqual(now.Ids.Select(x=>x.Rule(false))))
            throw new IOException("La configuration ou les lecteurs ont changé. Rouvre cette fenêtre.");
        string path=Path.Combine(dir,"Volumes.txt"),temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        using(var writer=new StreamWriter(file,new UTF8Encoding(false)))writer.Write(data);
        try{
            if(original==null)File.Move(temp,path);
            else File.Replace(temp,path,path+"."+DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff")+".bak");
        }finally{if(File.Exists(temp))File.Delete(temp);}
        return Volumes.Parse(lines,now.Ids);
    }
}

sealed class DriveDialog : Form {
    internal Volumes Saved;
    internal DriveDialog(DrivePlan plan){
        Text="Gérer les lecteurs · Vigie pour Windows";StartPosition=FormStartPosition.CenterParent;
        Font=new Font("Segoe UI",10);ClientSize=new Size(780,480);MinimumSize=new Size(685,440);
        BackColor=Color.FromArgb(244,247,251);ForeColor=Color.FromArgb(22,42,66);
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(18),ColumnCount=1,RowCount=4};
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        foreach(int px in new[]{68,0,100,44})layout.RowStyles.Add(new RowStyle(px==0?SizeType.Percent:SizeType.Absolute,px==0?100:px));
        Controls.Add(layout);
        layout.Controls.Add(new Label{Dock=DockStyle.Fill,Text="Choisis où Vigie peut rechercher des jeux. Le lecteur "+plan.Home+" héberge Vigie et doit rester autorisé.\nLes titres déjà suivis restent dans le catalogue."},0,0);
        var grid=new DataGridView{Dock=DockStyle.Fill,BackgroundColor=Color.White,BorderStyle=BorderStyle.FixedSingle,
            AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToResizeRows=false,RowHeadersVisible=false,
            AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,SelectionMode=DataGridViewSelectionMode.CellSelect,
            EditMode=DataGridViewEditMode.EditOnEnter,AccessibleName="Découverte sur les lecteurs locaux"};
        grid.RowTemplate.Height=34;
        grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Lecteur",ReadOnly=true,FillWeight=18});
        grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Disque physique",ReadOnly=true,FillWeight=76});
        var choice=new DataGridViewComboBoxColumn{HeaderText="Découverte",FillWeight=46,FlatStyle=FlatStyle.Flat};
        choice.Items.AddRange(DrivePlan.Allow,DrivePlan.Ignore,DrivePlan.Deny);
        grid.Columns.Add(choice);
        foreach(DataGridViewColumn column in grid.Columns)column.SortMode=DataGridViewColumnSortMode.NotSortable;
        var disks=plan.Ids.Select(v=>v.Disk).Distinct().ToList();
        for(int i=0;i<plan.Ids.Count;i++){
            var id=plan.Ids[i];
            string model=(id.Model??"Disque local").Replace("Disk&Ven_","").Replace("&Prod_"," ").Replace('_',' ').Trim();
            grid.Rows.Add(id.Letter,"Support "+(disks.IndexOf(id.Disk)+1)+"  ·  "+model,plan.Choices[i]);
        }
        layout.Controls.Add(grid,0,1);
        layout.Controls.Add(new Label{Dock=DockStyle.Fill,Padding=new Padding(0,10,0,0),
            Text="Ignorer écarte ce volume. Exclure le disque bloque toutes ses partitions et réserve la lettre exclue.\nLes lecteurs non identifiés restent refusés. Les règles des supports absents sont conservées.\nVigie garde une copie du fichier précédent à chaque modification."},0,2);
        var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft};
        var cancel=new Button{Text="Annuler",DialogResult=DialogResult.Cancel,Size=new Size(120,35)};
        var save=new Button{Text="Enregistrer",Size=new Size(145,35),Name="Enregistrer"};
        buttons.Controls.AddRange(new Control[]{cancel,save});CancelButton=cancel;layout.Controls.Add(buttons,0,3);
        save.Click+=delegate{
            try{
                if(!grid.EndEdit())return;
                var values=grid.Rows.Cast<DataGridViewRow>().Select(r=>(string)r.Cells[2].Value).ToArray();
                var lines=plan.Build(values);
                string summary=Volumes.Parse(lines,plan.Ids).Summary;
                if(MessageBox.Show(this,summary+"\n\nAppliquer ces règles aux prochaines recherches sur ce PC ?",Text,
                    MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                Saved=plan.Save(values);DialogResult=DialogResult.OK;
            }catch(Exception ex){MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        };
    }
}
}
