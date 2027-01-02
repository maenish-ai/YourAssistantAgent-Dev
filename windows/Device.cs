using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Security.Cryptography;
using System.Linq;

[assembly:System.Reflection.AssemblyVersion("0.3.0.1")]
class Device : Form {
    const string Help="جرّب «قائمة خبز، تفاح» أو «احسب 120 - 35» أو «تذكر شراء القهوة». للإعلان اكتب العنوان | العرض | الدعوة. للفواتير اكتب اسم المتجر.";
    readonly TextBox prompt=new TextBox {Multiline=true,MaxLength=4000,ScrollBars=ScrollBars.Vertical};
    readonly TextBox output=new TextBox {Multiline=true,ReadOnly=true,Text=Help,BackColor=Color.White,ScrollBars=ScrollBars.Vertical};
    readonly string notes=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MaenishDevice","notes.dat");
    static readonly Color Teal=Color.FromArgb(20,105,95);
    Button ActionButton(string title,Action action){
        var b=new Button {Text=title,BackColor=Teal,ForeColor=Color.White,FlatStyle=FlatStyle.Flat,Dock=DockStyle.Fill};
        b.FlatAppearance.BorderSize=0;
        b.Click+=delegate {try{action();} catch(Exception){MessageBox.Show("تعذرت العملية. تحقق من الملف والمساحة المتاحة.");}};
        return b;
    }
    Device(){
        Text="مساعدي المحلي  •  0.3.0-local.1";Font=new Font("Segoe UI",12);
        RightToLeft=RightToLeft.Yes;BackColor=Color.FromArgb(237,245,243);ForeColor=Color.FromArgb(21,60,66);
        StartPosition=FormStartPosition.CenterScreen;MinimumSize=new Size(530,580);ClientSize=new Size(650,630);
        var grid=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=7,Padding=new Padding(18)};
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));Controls.Add(grid);
        foreach(int height in new[]{54,85,52,0,56,56,56})
            grid.RowStyles.Add(height==0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,height));
        grid.Controls.Add(new Label {Text="مساعدي المحلي   •   على هذا الجهاز فقط",Dock=DockStyle.Fill,Font=new Font("Segoe UI",16,FontStyle.Bold)},0,0);
        prompt.Dock=output.Dock=DockStyle.Fill;
        grid.Controls.Add(prompt,0,1);grid.Controls.Add(ActionButton("نفّذ على الجهاز",Execute),0,2);grid.Controls.Add(output,0,3);
        AddPair(grid,4,ActionButton("ملاحظاتي",ShowNotes),ActionButton("حفظ النتيجة TXT",delegate{Save("assistant.txt",Encoding.UTF8.GetBytes(output.Text));}));
        AddPair(grid,5,ActionButton("تصميم إعلان PNG",delegate{Poster(prompt.Text.Trim());}),ActionButton("مشروع فواتير ZIP",delegate{Invoice(prompt.Text.Trim());}));
        AddPair(grid,6,ActionButton("أمثلة",delegate{output.Text=Help;}),ActionButton("مسح الملاحظات",delegate{
            if(MessageBox.Show("حذف الملاحظات المحفوظة على الجهاز؟",Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes){
                File.Delete(notes);output.Text="تم المسح";prompt.Clear();
            }
        }));
    }
    static void AddPair(TableLayoutPanel grid,int row,Button a,Button b){
        var panel=new TableLayoutPanel {Dock=DockStyle.Fill,RowCount=1,ColumnCount=2,Margin=Padding.Empty};
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        panel.Controls.Add(a,0,0);panel.Controls.Add(b,1,0);grid.Controls.Add(panel,0,row);
    }
    string ReadNotes(){
        return File.Exists(notes)?Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(notes),null,DataProtectionScope.CurrentUser)):"";
    }
    void ShowNotes(){string s=ReadNotes();output.Text=s==""?"لا توجد ملاحظات":s;}
    void Execute(){
        string s=prompt.Text.Trim();
        if(s.StartsWith("احسب "))output.Text=Calc(s.Substring(5).Trim());
        else if(s.StartsWith("قائمة "))output.Text=String.Join(Environment.NewLine,Regex.Split(s.Substring(6),"[،,;؛\\n]").Where(x=>x.Trim()!="").Select(x=>"☐ "+x.Trim()));
        else if(s.StartsWith("تذكر ")||s.StartsWith("احفظ ")){
            string note="• "+s.Substring(5).Trim(), all=note+Environment.NewLine+ReadNotes();
            if(all.Length>60000){output.Text="الملاحظات ممتلئة. احفظها في ملف قبل المسح.";return;}
            Directory.CreateDirectory(Path.GetDirectoryName(notes));
            string temp=notes+Guid.NewGuid().ToString("N");
            try{
                File.WriteAllBytes(temp,ProtectedData.Protect(Encoding.UTF8.GetBytes(all),null,DataProtectionScope.CurrentUser));
                if(File.Exists(notes))File.Replace(temp,notes,null);else File.Move(temp,notes);
            }finally{File.Delete(temp);}
            prompt.Clear();output.Text="حُفظت على الجهاز\r\n"+note;
        }else if(s=="ملاحظاتي")ShowNotes();
        else if(s.StartsWith("إعلان "))Poster(s.Substring(6).Trim());
        else if(s.StartsWith("فواتير "))Invoice(s.Substring(7).Trim());
        else output.Text=Help;
    }
    static string Calc(string text){
        string s=Regex.Replace(text.Replace('٫','.'),@"\d",m=>Char.GetNumericValue(m.Value[0]).ToString(CultureInfo.InvariantCulture));
        Match m1=Regex.Match(s,@"\A(-?[0-9]{1,14}(?:[.][0-9]{1,6})?) *([-+*/×÷]) *(-?[0-9]{1,14}(?:[.][0-9]{1,6})?)\z");
        if(!m1.Success)return "مثال للحساب  25 × 4";
        decimal a=Decimal.Parse(m1.Groups[1].Value,CultureInfo.InvariantCulture), b=Decimal.Parse(m1.Groups[3].Value,CultureInfo.InvariantCulture),r;
        switch(m1.Groups[2].Value){
            case "+":r=a+b;break;
            case "-":r=a-b;break;
            case "×":case "*":r=a*b;break;
            default:if(b==0)return "القسمة على صفر غير ممكنة";r=Math.Round(a/b,10,MidpointRounding.AwayFromZero);break;
        }
        return r.ToString("0.############################",CultureInfo.InvariantCulture);
    }
    void Save(string name,byte[] bytes){
        using(var picker=new SaveFileDialog{FileName=name,Filter="File (*"+Path.GetExtension(name)+")|*"+Path.GetExtension(name)}){
            if(picker.ShowDialog(this)!=DialogResult.OK)return;
            File.WriteAllBytes(picker.FileName,bytes);
            if(!File.ReadAllBytes(picker.FileName).SequenceEqual(bytes))throw new IOException();
            MessageBox.Show("تم الحفظ والتحقق من الملف");
        }
    }
    void Invoice(string shop){
        if(!Regex.IsMatch(shop,@"\A[ء-غف-ي٠-٩0-9 ]{1,40}\z")){output.Text="اكتب اسم المتجر بالعربية فقط";return;}
        Save("invoice.zip",InvoiceZip(shop));
    }
    static byte[] InvoiceZip(string shop){
        using(var output=new MemoryStream()){
            using(var zip=new ZipArchive(output,ZipArchiveMode.Create,true)){
                foreach(string name in new[]{"index.html","calculator.wat","tests.csv"}){
                    using(var reader=new StreamReader(typeof(Device).Assembly.GetManifestResourceStream(name),Encoding.UTF8))
                    using(var writer=new StreamWriter(zip.CreateEntry(name).Open(),new UTF8Encoding(false)))
                        writer.Write(reader.ReadToEnd().Replace("اسم المنشأة",shop));
                }
            }
            return output.ToArray();
        }
    }
    void Poster(string s){
        string[] lines=s.Split('|').Select(line=>line.Trim()).ToArray();
        if(lines.Length!=3||lines.Any(line=>line.Length==0||line.Length>32||line.Contains("\n"))){
            output.Text="اكتب ثلاث عبارات حتى ٣٢ حرفاً لكل منها. مثال  متجر الورد | خصم ٢٠٪ | اطلب اليوم";return;
        }
        Save("poster.png",Render(lines));
    }
    static byte[] Render(string[] lines){
        using(var bitmap=new Bitmap(1080,1350))
        using(var g=Graphics.FromImage(bitmap))
        using(var gold=new SolidBrush(Color.FromArgb(239,191,116)))
        using(var ink=new SolidBrush(Color.FromArgb(16,57,70)))
        using(var accent=new SolidBrush(Color.FromArgb(23,83,92)))
        using(var format=new StringFormat(StringFormatFlags.DirectionRightToLeft|StringFormatFlags.NoWrap))
        using(var bytes=new MemoryStream()){
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(ink.Color);g.FillEllipse(accent,420,-390,960,960);g.FillEllipse(gold,94,184,132,132);
            g.FillRectangle(gold,178,945,724,165);g.FillEllipse(gold,96,945,165,165);g.FillEllipse(gold,819,945,165,165);
            format.Alignment=format.LineAlignment=StringAlignment.Center;
            for(int i=0;i<3;i++){
                using(var font=new Font("Segoe UI",i==1?112:68,FontStyle.Bold,GraphicsUnit.Pixel))
                using(var fitted=new Font("Segoe UI",font.Size*Math.Min(1f,800f/g.MeasureString(lines[i],font).Width),FontStyle.Bold,GraphicsUnit.Pixel)){
                    Brush color=i==0?Brushes.White:i==1?gold:ink;
                    g.DrawString(lines[i],fitted,color,new PointF(540,new int[]{490,740,1028}[i]),format);
                }
            }
            bitmap.Save(bytes,ImageFormat.Png);return bytes.ToArray();
        }
    }
    [STAThread] static int Main(string[] args){
        Application.EnableVisualStyles();
        if(args.Contains("--smoke")){
            using(var app=new Device()){
                app.prompt.Text="احسب ١٢ × ٥";app.Execute();
                if(app.output.Text!="60"||Calc("1/0")!="القسمة على صفر غير ممكنة")return 1;
                if(Render(new[]{"متجر الورد","خصم ٢٠٪","اطلب اليوم"}).Length<1000)return 2;
                using(var z=new ZipArchive(new MemoryStream(InvoiceZip("متجر الورد")),ZipArchiveMode.Read))
                    if(z.Entries.Count!=3||z.GetEntry("index.html")==null)return 3;
            }
            return 0;
        }
        Application.Run(new Device());return 0;
    }
}
