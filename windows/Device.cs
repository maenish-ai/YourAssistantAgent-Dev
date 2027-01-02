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

[assembly:System.Reflection.AssemblyVersion("2.0.0.1")]
partial class Device : Form {
    const string Help="للمراجعة اكتب «سجل الجلسات». جرّب «ثلاث صور عن البحر» أو «فيديو متجر النور | خصم اليوم | اتصل الآن». اكتب «أدوات الصور» للمقارنة أو «مهاراتي» لتخطيط خطوات متتابعة. جرّب «قائمة خبز، تفاح» أو «احسب 120 - 35» أو «تذكر شراء القهوة». للإعلان اكتب العنوان | العرض | الدعوة. جرّب «برنامج محل هواتف باسم النور» ثم «أضف أقساط لآخر مشروع» أو «كرر آخر مشروع» أو «انس آخر مشروع».";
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
    dynamic speaker;
    void StopReading() {
        if(speaker==null) return;
        try { speaker.Speak("",3); }
        catch(Exception) {}
        finally { speaker=null; }
    }
    void ReadReply() {
        try {
            StopReading();
            string words=String.IsNullOrWhiteSpace(output.SelectedText)?output.Text:output.SelectedText;
            if(String.IsNullOrWhiteSpace(words)) return;
            speaker=Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpVoice",true));
            dynamic voices=speaker.GetVoices();
            for(int i=0;i<voices.Count;i++) {
                dynamic voice=voices.Item(i);
                int language;
                string locale=voice.GetAttribute("Language");
                if(Int32.TryParse(locale.Split(';')[0],System.Globalization.NumberStyles.HexNumber,
                        System.Globalization.CultureInfo.InvariantCulture,out language) && (language & 1023)==1) {
                    speaker.Voice=voice;
                    speaker.Speak(words.Substring(0,Math.Min(words.Length,3500)),19); // asynchronous, purge, plain text
                    return;
                }
            }
            StopReading();
            MessageBox.Show(this,"ثبّت صوتاً عربياً في ويندوز");
        } catch(Exception) { StopReading(); MessageBox.Show(this,"تعذّرت القراءة بصوت النظام"); }
    }

    Device(){
        Text="مساعدي المحلي  •  2.0.0-preview.1";Font=new Font("Segoe UI",12);
        RightToLeft=RightToLeft.Yes;BackColor=Color.FromArgb(237,245,243);ForeColor=Color.FromArgb(21,60,66);
        StartPosition=FormStartPosition.CenterScreen;MinimumSize=new Size(530,580);ClientSize=new Size(650,630);
        var grid=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=8,Padding=new Padding(18)};
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));Controls.Add(grid);
        foreach(int height in new[]{54,85,52,0,56,56,56,48})
            grid.RowStyles.Add(height==0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,height));
        grid.Controls.Add(new Label {Text="مساعدي المحلي   •   الاتصال اختياري",Dock=DockStyle.Fill,Font=new Font("Segoe UI",16,FontStyle.Bold)},0,0);
        prompt.Dock=output.Dock=DockStyle.Fill;
        grid.Controls.Add(prompt,0,1);AddPair(grid,2,ActionButton("نفّذ على الجهاز",Execute),ActionButton("بلوتوث • ملفات وطلبات",TransferDialog));grid.Controls.Add(output,0,3);
        FormClosing+=delegate{StopReading();};
        AddPair(grid,7,ActionButton("قراءة النتيجة أو التحديد",ReadReply),ActionButton("إيقاف الصوت",StopReading));
        AddPair(grid,4,ActionButton("عرض وتعديل الملاحظات",EditNotes),ActionButton("حفظ النتيجة TXT",delegate{Save("assistant.txt",Encoding.UTF8.GetBytes(output.Text));}));
        AddPair(grid,5,ActionButton("تصميم إعلان PNG",delegate{Poster(prompt.Text.Trim());}),ActionButton("مشروع فواتير ZIP",delegate{Invoice(prompt.Text.Trim());}));
        AddPair(grid,6,ActionButton("فتح ملف TXT",ImportNotes),ActionButton("مسح الملاحظات",delegate{
            if(MessageBox.Show("حذف الملاحظات المحفوظة على الجهاز؟",Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes){
                File.Delete(notes);File.Delete(notes+".undo");output.Text="تم المسح";prompt.Clear();
            }
        }));
    }
    static void AddPair(TableLayoutPanel grid,int row,Button a,Button b){
        var panel=new TableLayoutPanel {Dock=DockStyle.Fill,RowCount=1,ColumnCount=2,Margin=Padding.Empty};
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        panel.Controls.Add(a,0,0);panel.Controls.Add(b,1,0);grid.Controls.Add(panel,0,row);
    }
    string ReadNotes(){return ReadPrivate(notes);}
    static string ReadPrivate(string notes){
        return File.Exists(notes)?Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(notes),null,DataProtectionScope.CurrentUser)):"";
    }
    void ShowNotes(){string s=ReadNotes();output.Text=s==""?"لا توجد ملاحظات":s;}
    void WriteNotes(string all){
        if(File.Exists(notes+".undo"))File.Delete(notes+".undo");
        WritePrivate(notes,all);
    }
    static string ImportMarker(string combined,int prefix){
        using(var hash=SHA256.Create())
            return prefix.ToString(CultureInfo.InvariantCulture)+":"+Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(combined)));
    }
    static string BeforeImport(string current,string marker){
        int prefix;
        if(!Int32.TryParse(marker.Split(':')[0],NumberStyles.None,CultureInfo.InvariantCulture,out prefix)||
           prefix<1||prefix>current.Length||marker!=ImportMarker(current,prefix))return null;
        return current.Substring(prefix);
    }
    void UndoImport(){
        string current=ReadNotes(),marker=ReadPrivate(notes+".undo");
        string original=BeforeImport(current,marker);
        if(original==null){output.Text="لا يوجد استيراد قابل للتراجع بعد آخر تعديل";return;}
        if(MessageBox.Show(this,"إزالة آخر نص مستورد فقط؟ سيبقى الملف الأصلي كما هو.",
            "تراجع عن الاستيراد",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
        if(ReadNotes()!=current||ReadPrivate(notes+".undo")!=marker){output.Text="تغيّرت الملاحظات، أعد المحاولة";return;}
        if(original=="")File.Delete(notes);else WritePrivate(notes,original);
        File.Delete(notes+".undo");
        ShowNotes();
    }
    static void WritePrivate(string notes,string all){
            Directory.CreateDirectory(Path.GetDirectoryName(notes));
            string temp=notes+Guid.NewGuid().ToString("N");
            try{
                File.WriteAllBytes(temp,ProtectedData.Protect(Encoding.UTF8.GetBytes(all),null,DataProtectionScope.CurrentUser));
                if(File.Exists(notes))File.Replace(temp,notes,null);else File.Move(temp,notes);
            }finally{File.Delete(temp);}
    }
    static string DecodeNotes(Stream stream){
        byte[] bytes=new byte[240001];
        int length=0;
        while(length<bytes.Length){
            int n=stream.Read(bytes,length,bytes.Length-length);
            if(n==0)break;
            length+=n;
        }
        if(length==bytes.Length)throw new InvalidDataException();
        string text=new UTF8Encoding(false,true).GetString(bytes,0,length);
        if(text.StartsWith("\uFEFF",StringComparison.Ordinal))text=text.Substring(1);
        text=text.Replace("\r\n","\n").Replace('\r','\n');
        if(text.Any(c=>Char.IsControl(c)&&c!='\t'&&c!='\n'))throw new InvalidDataException();
        if(String.IsNullOrWhiteSpace(text)||text.Length>60000)throw new InvalidDataException();
        return text.Replace("\n",Environment.NewLine);
    }
    static string CheckEdit(string original,string current,string draft){
        if(original!=current)return "تغيّرت الملاحظات. انسخ تعديلاتك وأعد فتح المحرر.";
        if(String.IsNullOrWhiteSpace(draft))return "للحذف الكامل استخدم مسح الملاحظات";
        if(draft.Length>60000)return "الحد الأقصى ٦٠ ألف حرف";
        if(draft.Any(c=>Char.IsControl(c)&&c!='\t'&&c!='\r'&&c!='\n'))return "النص يحتوي على محارف تحكم";
        return "";
    }
    void EditNotes(){
        string original=ReadNotes();
        using(var dialog=new Form{Text="ملاحظاتي على الجهاز",RightToLeft=RightToLeft.Yes,Size=new Size(510,450),StartPosition=FormStartPosition.CenterParent}){
            var editor=new TextBox{Multiline=true,AcceptsReturn=true,MaxLength=0,Text=original,Font=Font,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill};
            var save=new Button{Text="تأكيد حفظ التعديلات",Dock=DockStyle.Bottom,Height=44};
            var cancel=new Button{Text="إلغاء",DialogResult=DialogResult.Cancel,Dock=DockStyle.Bottom,Height=44};
            dialog.Controls.Add(editor);dialog.Controls.Add(save);dialog.Controls.Add(cancel);
            dialog.CancelButton=cancel;
            save.Click+=delegate{
                try{
                    string draft=editor.Text;
                    string error=CheckEdit(original,ReadNotes(),draft);
                    if(error!=""){MessageBox.Show(dialog,error);return;}
                    if(draft!=original)WriteNotes(draft);
                    dialog.DialogResult=DialogResult.OK;
                }catch(Exception){MessageBox.Show(dialog,"تعذّر الحفظ. انسخ تعديلاتك قبل الإغلاق.");}
            };
            if(dialog.ShowDialog(this)==DialogResult.OK)ShowNotes();
        }
    }
    static string MergeNotes(string incoming,string old){
        if(old=="")return incoming;
        return incoming+(incoming.EndsWith("\n",StringComparison.Ordinal)?"":Environment.NewLine)+old;
    }
    void ImportNotes(){
        using(var picker=new OpenFileDialog {Filter="Text (*.txt)|*.txt",CheckFileExists=true}){
            if(picker.ShowDialog(this)!=DialogResult.OK)return;
            string incoming;
            try{using(var input=picker.OpenFile())incoming=DecodeNotes(input);}
            catch(Exception){output.Text="اختر ملف TXT بترميز UTF-8 حتى ٢٤٠ كيلوبايت.";return;}
            string old=ReadNotes(),combined=MergeNotes(incoming,old);
            using(var preview=new Form {Text="معاينة ملف نصي",RightToLeft=RightToLeft.Yes,Size=new Size(490,420),StartPosition=FormStartPosition.CenterParent}){
                var add=new Button {Text="إضافة إلى ملاحظاتي",DialogResult=DialogResult.OK,Dock=DockStyle.Bottom,Height=44};
                var cancel=new Button {Text="إلغاء",DialogResult=DialogResult.Cancel,Dock=DockStyle.Bottom,Height=44};
                preview.Controls.Add(new TextBox{Text=incoming,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,Font=Font});
                preview.Controls.Add(new Button{Text="عرض دون إضافة للملاحظات",DialogResult=DialogResult.Ignore,Dock=DockStyle.Bottom,Height=44});
                preview.Controls.Add(add);preview.Controls.Add(cancel);preview.CancelButton=cancel;
                var choice=preview.ShowDialog(this);
                if(choice==DialogResult.Ignore){output.Text=incoming;return;}
                if(choice!=DialogResult.OK)return;
            }
            if(old==incoming||old.StartsWith(incoming.EndsWith("\n",StringComparison.Ordinal)?incoming:incoming+Environment.NewLine,StringComparison.Ordinal)){
                output.Text="النص موجود بالفعل في بداية الملاحظات";return;
            }
            if(combined.Length>60000){output.Text="مساحة الملاحظات لا تكفي، لم يتغير المحتوى.";return;}
            if(ReadNotes()!=old){output.Text="تغيّرت الملاحظات، أعد المعاينة.";return;}
            WritePrivate(notes+".undo",ImportMarker(combined,combined.Length-old.Length));
            WritePrivate(notes,combined);
            output.Text="تمت الإضافة. للتراجع قبل أي تعديل اكتب «تراجع عن الاستيراد»."+Environment.NewLine+combined;
        }
    }
    static string Fold(string s){
        return Regex.Replace(Regex.Replace(s,"[ـً-ٰٟ]",""),"[أإآٱ]","ا").Replace('ى','ي').ToLowerInvariant();
    }
    static string FindNotes(string notes,string query){
        var terms=Regex.Split(Fold(query),"\\s+").Where(x=>x.Length!=0).Distinct().Take(9).ToArray();
        if(terms.Length==0||terms.Length>8)return "أدخل من كلمة إلى ثماني كلمات";
        var hits=notes.Split('\n').Where(line=>{
            string text=Fold(line);
            return terms.All(term=>text.Contains(term));
        }).Select(x=>x.Trim()).Take(30).ToArray();
        return hits.Length==0?"لم أجد ملاحظة مطابقة":String.Join(Environment.NewLine,hits);
    }
    static string RestoreProject(string recipe,bool upgrade){
        if(!Regex.IsMatch(recipe,@"\A[12][ء-غف-ي٠-٩0-9 ]{1,40}\z")||recipe.Substring(1).Trim()=="")return "";
        return "برنامج محل هواتف"+(upgrade||recipe[0]=='2'?" بالأقساط":"")+" باسم "+recipe.Substring(1);
    }
    static int SceneIndex(string request){
        string q=Fold(request);
        if(!Regex.IsMatch(q,@"^(ثلاث|ثلاثة|٣|3) صور( |$)"))return -1;
        string[] terms={"قارب|شراع","منار","جبال|جبل|ثلج","غاب|اشجار","حديق|زهور|ورد","صحراء|كثبان"};
        for(int i=0;i<terms.Length;i++)if(Regex.IsMatch(q,terms[i]))return i+1;
        return 0;
    }
    void Images(int scene){
        if(MessageBox.Show(this,"حفظ صفحة محلية لاختيار مشهد عام من سبعة مشاهد؟ لن يُنسخ نص الطلب. التوليد الخارجي يتطلب موافقة إضافية في المتصفح.",
            "ثلاث صور",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
        using(var reader=new StreamReader(typeof(Device).Assembly.GetManifestResourceStream("images.html"),Encoding.UTF8)){
            var page=reader.ReadToEnd().Replace("SCENE_INDEX",scene.ToString(CultureInfo.InvariantCulture));
            if(Save("images.html",Encoding.UTF8.GetBytes(page),true))
                output.Text="افتح الصفحة واختر المشهد الأقرب لطلبك ثم راجع الوصف قبل الإرسال.";
        }
    }
    static string toolTopic(string request){
        string q=Fold(request);
        if(q.StartsWith("افتح ادوات "))q=q.Substring(5);
        if(!(q=="ادوات"||q.StartsWith("ادوات ")||q.StartsWith("ابحث عن ادوات ")||q.StartsWith("قارن ادوات ")))return "";
        if(q.Contains("فيديو")||q.Contains("مونتاج"))return "video-editing";
        if(q.Contains("صور")||q.Contains("رسم"))return "text-to-image";
        if(q.Contains("برمج")||q.Contains("برامج")||q.Contains("كود"))return "code-generation";
        return "help";
    }
    static string topicUrl(string topic){
        return topic=="video-editing"||topic=="code-generation"||topic=="text-to-image"?
            "https://github.com/topics/"+topic:"";
    }
    void OfferTopic(string topic){
        string url=topicUrl(topic);
        if(url==""||MessageBox.Show(this,"فتح صفحة عامة في المتصفح؟ سيرى GitHub الفئة وعنوان الاتصال دون نص طلبك.\n"+url,
            "بحث خارجي اختياري",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
        try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url){UseShellExecute=true});}
        catch(Exception){MessageBox.Show(this,"تعذر فتح المتصفح");}
    }
    static string toolReport(string topic,string table){
        string local;
        if(topic=="text-to-image")local="قالب إعلان PNG. جرّب «إعلان متجر النور | خصم اليوم | اتصل الآن». توليد مشهد جديد غير متاح محلياً.";
        else if(topic=="video-editing")local="قالب محلي من ثلاث صور. اكتب «فيديو متجر النور | خصم اليوم | اتصل الآن» ثم افتح ملف HTML في متصفح حديث لإنشاء MP4.";
        else if(topic=="code-generation")local="جرّب «برنامج محل هواتف باسم النور» لإنشاء قالب ZIP محلي دون إرسال بيانات.";
        else return "جرّب «أدوات الصور» أو «أدوات الفيديو» أو «أدوات البرمجة».";
        string report="على الجهاز\n"+local;
        string date="",matches="";
        foreach(string row in table.Split('\n')){
            string[] fields=row.TrimEnd('\r').Split('\t');
            if(fields.Length!=4||!(fields[0]==topic)||!Regex.IsMatch(row.TrimEnd('\r'),@"\A[a-z-]+\t[0-9]{4}-[0-9]{2}-[0-9]{2}\t[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+\t[A-Za-z0-9.+-]+\z"))continue;
            date=fields[1];
            matches+="\n\nhttps://github.com/"+fields[2]+"\nرخصة الكود حسب GitHub  "+
                (fields[3]=="NOASSERTION"?"غير معروفة":fields[3])+"  •  "+date;
        }
        if(matches.Length==0)return report+"\nتعذّر قراءة دليل البدائل. لم يُرسل شيء.";
        if(topic=="text-to-image")report+="\n\nPollinations Classic • تطابقت وثائق الحصة في "+date+
            "\nطلب صورة عام واحد كل ٤٥ ثانية على الأقل دون حساب ضمن الحصة. قد يُنشر الوصف والصورة. الحصة المتبقية ورخصة المخرجات غير معروفتين. لا إرسال تلقائياً."+
            "\nhttps://github.com/pollinations/pollinations/blob/master/APIDOCS.md\nhttps://pollinations.ai/terms\nhttps://pollinations.ai/privacy";
        return report+"\n\nمشاريع مرشحة للمراجعة فقط\nتكلفة الخدمة والحصة وشروط الأتمتة والخصوصية والتوافق مع ٤ جيجابايت غير مؤكدة لكل مشروع."+matches+
            "\n\nالجهاز المقترن غير متاح. لم يُثبّت أي برنامج. للبحث الخارجي اكتب «افتح أدوات» ثم الفئة وراجع الرابط قبل الموافقة.";
    }
    static string skillStep(string step,string previous){
        if(step.StartsWith("احسب ")){
            string expression=step.Substring(5).Trim().Replace("الناتج",previous);
            string value=Calc(expression);
            return Regex.IsMatch(value,@"^-?[0-9]+([.][0-9]+)?$")?value:"";
        }
        if(step.StartsWith("قائمة ")){
            string items=step.Substring(6).Trim().Replace("الناتج",previous);
            string result="";
            foreach(string item in items.Split('،',',')){
                if(item.Trim().Length==0)return "";
                result+=(result.Length==0?"":"\n")+"☐ "+item.Trim();
            }
            return result;
        }
        return "";
    }
    // Only replay pure local operations. Saved text is never dispatched to the general command handler.
    static string skillResult(string plan,int count){
        if(plan.Length>1200||Regex.IsMatch(plan,@"[\p{Cc}\p{Cf}|]"))return "";
        string[] steps=plan.Split('؛');
        if(steps.Length>8||count<1||count>steps.Length)return "";
        string previous="",report="";
        for(int i=0;i<count;i++){
            string step=steps[i].Trim();
            if(step.Length>160||(i==0&&step.Contains("الناتج")))return "";
            if(step.Contains("الناتج")&&!Regex.IsMatch(previous,@"^-?[0-9]+([.][0-9]+)?$"))return "";
            previous=skillStep(step,previous);
            if(previous.Length==0||previous.Length>1000)return "";
            report+=(i==0?"":"\n\n")+(i+1)+". "+step+"\n"+previous;
        }
        return report;
    }
    const string tips="اكتب «احفظ مهارة ميزانية: احسب ٣٠٠ - ٥٠؛ احسب الناتج × ٢؛ قائمة توفير الناتج، مراجعة» ثم «شغل مهارة ميزانية» و«تابع مهارة ميزانية». اكتب «مهاراتي» للعرض أو «احذف مهارة ميزانية» للحذف.";
    bool handleSkill(string command){
        bool list=command=="مهاراتي";
        bool save=command.StartsWith("احفظ مهارة ");
        bool remove=command.StartsWith("احذف مهارة ");
        bool resume=command.StartsWith("تابع مهارة ");
        if(!list&&!save&&!remove&&!resume&&!command.StartsWith("شغل مهارة "))return false;
        string file=Path.Combine(Path.GetDirectoryName(notes),"skills.dat");
        string old=ReadPrivate(file);
        if(list){ShowSkill(old.Length==0?tips:old+"\n\n"+tips);return true;}
        string body=command.Substring(command.IndexOf("مهارة ",StringComparison.Ordinal)+"مهارة ".Length).Trim();
        int colon=body.IndexOf(":");
        string name=(save&&colon>=0?body.Substring(0,colon):body).Trim();
        if(name.Length==0||!Regex.IsMatch(name,@"\A[ء-غف-ي٠-٩0-9 ]{1,30}\z")){ShowSkill(tips);return true;}
        string others="",found="";
        foreach(string row in old.Split('\n')){
            if(row.StartsWith(name+" | ",StringComparison.Ordinal))found=row.Substring(name.Length+3);
            else if(row.Length>0)others+=row+"\n";
        }
        if(!save&&found.Length==0){ShowSkill("هذه المهارة غير محفوظة");return true;}
        if(!save&&(found.Length<3||found[1]!=' ')){ShowSkill("أعد حفظ المهارة");return true;}
        string plan=save?(colon<0?"":body.Substring(colon+1).Trim()):found.Substring(2);
        string[] steps=plan.Split('؛');
        int done=resume?found[0]-'0':0;
        if(!remove&&skillResult(plan,steps.Length).Length==0){
            ShowSkill("راجع الخطوات. المسموح حتى ٨ عمليات حساب وقوائم محلية مفصولة بعلامة ؛\n"+tips);return true;
        }
        if(resume&&done==steps.Length){ShowSkill("اكتملت المهارة\n"+skillResult(plan,done));return true;}
        if(done<0||done>steps.Length){ShowSkill("أعد حفظ المهارة");return true;}
        int next=save||remove?0:done+1;
        string updated=(remove?"":name+" | "+next+" "+plan+"\n")+others;
        if(updated.Length>16000){ShowSkill("مساحة المهارات ممتلئة");return true;}
        string question=remove?"حذف المهارة وتقدمها؟":save?(found.Length>0?"استبدال المهارة وتصفير تقدمها؟":"حفظ الخطة على الجهاز؟"):
            "تنفيذ الخطوة "+next+" من "+steps.Length+"؟"+(!resume&&found[0]!='0'?" سيبدأ التنفيذ من جديد.":"");
        string message=remove?"تم حذف المهارة":save?"حُفظت المهارة. اكتب شغل مهارة "+name:
            skillResult(plan,next)+(next==steps.Length?"\nاكتملت المهارة":"\nتابع مهارة "+name);
        if(MessageBox.Show(this,question+"\n"+plan.Replace("؛","\n"),name,MessageBoxButtons.OKCancel,
                MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.OK){
            if(ReadPrivate(file)!=old){output.Text="تغيّرت المهارات، أعد الطلب";return true;}
            WritePrivate(file,updated);
            output.Text=message.Replace("\n",Environment.NewLine);
        }
        return true;
    }
    void ShowSkill(string text){output.Text=text.Replace("\n",Environment.NewLine);}
    void Execute(){
        string s=prompt.Text.Trim();
        if(s=="سجل الجلسات"){output.Text=sessionLog.Count==0?"السجل فارغ":String.Join(Environment.NewLine,sessionLog);return;}
        string topic=toolTopic(s);
        if(topic!=""){
            using(var reader=new StreamReader(typeof(Device).Assembly.GetManifestResourceStream("tools.tsv"),Encoding.UTF8))
                output.Text=toolReport(topic,reader.ReadToEnd()).Replace("\n",Environment.NewLine);
            if(Fold(s).StartsWith("افتح ادوات "))OfferTopic(topic);
            return;
        }
        int scene=SceneIndex(s);if(scene>=0){Images(scene);return;}
        if(s=="تراجع عن الاستيراد"){UndoImport();return;}
        if(handleSkill(s))return;
        string project=Path.Combine(Path.GetDirectoryName(notes),"last-project.dat");
        if(Regex.IsMatch(s,@"^[اإ]نس[َ]? [آا]خر مشروع$")){
            if(MessageBox.Show(this,"مسح وصف المشروع فقط وإبقاء الملفات؟","آخر مشروع",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.OK){
                if(File.Exists(project))File.Delete(project);
                output.Text="مُسح وصف المشروع";
            }
            return;
        }
        if(Regex.IsMatch(s,@"^(?:كرر |[أا]ضف [أا]قساط ل)?[آا]خر مشروع$")){
            bool show=s.StartsWith("آخر")||s.StartsWith("اخر");
            s=RestoreProject(ReadPrivate(project),s.Contains("قساط"));
            if(s==""){output.Text="لا يوجد مشروع محفوظ";return;}
            if(show){output.Text=s;return;}
        }
        string expr=Regex.Replace(s,@"(?i)^(?:احسب(?: +لي)?|أحسب(?: +لي)?|كم +يساوي|قديش +بيطلع|calculate|/calc|/احسب) +","");
        if(expr!=s)output.Text=Calc(Regex.Replace(expr,"[؟?]$","").Trim());
        else if(s.StartsWith("قائمة "))output.Text=String.Join(Environment.NewLine,Regex.Split(s.Substring(6),"[،,;؛\\n]").Where(x=>x.Trim()!="").Select(x=>"☐ "+x.Trim()));
        else if(s.StartsWith("تذكر ")||s.StartsWith("احفظ ")){
            string note="• "+s.Substring(5).Trim(), all=note+Environment.NewLine+ReadNotes();
            if(all.Length>60000){output.Text="الملاحظات ممتلئة. احفظها في ملف قبل المسح.";return;}
            WriteNotes(all);
            prompt.Clear();output.Text="حُفظت على الجهاز\r\n"+note;
        }else if(s=="ملاحظاتي")ShowNotes();
        else if(s=="تعديل الملاحظات")EditNotes();
        else if(s.StartsWith("فيديو "))Video(s.Substring(6));
        else if(s.StartsWith("إعلان "))Poster(s.Substring(6).Trim());
        else if(s.StartsWith("فواتير "))Invoice(s.Substring(7).Trim());
        else if(s.StartsWith("ابحث في ملاحظاتي "))output.Text=FindNotes(ReadNotes(),s.Substring("ابحث في ملاحظاتي ".Length).Trim());
        else if(Regex.IsMatch(s,@"(?:محل|متجر) (?:ال)?(?:هواتف|تليفونات|جوالات|موبايلات)")){
            var parts=Regex.Split(s," باسم ");
            string shop=parts.Length==2?parts[1].Trim():"متجر الهواتف";
            if(parts.Length>2||!Regex.IsMatch(shop,@"\A[ء-غف-ي٠-٩0-9 ]{1,40}\z")){
                output.Text="اكتب اسم المتجر بالعربية حتى ٤٠ حرفاً";return;
            }
            bool payments=Regex.IsMatch(parts[0],"[أا]قساط");
            if(MessageBox.Show(this,"إنشاء مشروع محلي للمخزون والمبيعات والفواتير والديون والتقارير"+(payments?" والأقساط":"")+
                ". سنحفظ اسم المتجر والإصدار محلياً بعد التحقق. فك الضغط في مجلد جديد وافتح index.html. لن تُنقل بيانات متجر سابق إلا باسترجاع نسخة JSON.",
                shop,MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.OK)
                {
                    if(Save(payments?"phones-v2.zip":"phones-v1.zip",InvoiceZip(shop,true,payments),true)){
                        try{WritePrivate(project,(payments?"2":"1")+shop);output.Text="تم التحقق وحفظ وصف آخر مشروع";}
                        catch(Exception){output.Text="تم التحقق من الملف وتعذر حفظ وصف المشروع";}
                    }
                }
            return;
        }
        else output.Text=Help;
    }
    // Local grammar based on d6dbf38, agent/calculator.py. Never evaluate input as code.
    sealed class Arithmetic {
        readonly string source;
        public int pos;
        public Arithmetic(string s){source=s;}
        public bool take(char c){
            while(pos<source.Length && source[pos]==' ')pos++;
            if(pos==source.Length || source[pos]!=c)return false;
            pos++;return true;
        }
        public decimal sum(){
            decimal value=product();
            for(;;){
                if(take('+'))value=value+product();
                else if(take('-'))value=value-product();
                else return value;
            }
        }
        decimal product(){
            decimal value=atom();
            for(;;){
                if(take('*'))value=value*atom();
                else if(take('/')){
                    decimal denominator=atom();
                    if(denominator==0)throw new DivideByZeroException();
                    value=value/denominator;
                }else return value;
            }
        }
        decimal atom(){
            if(take('+'))return atom();
            if(take('-'))return -atom();
            if(take('(')){
                decimal n=sum();
                if(!take(')'))throw new FormatException();
                return n;
            }
            int start=pos;
            while(pos<source.Length && "0123456789.".IndexOf(source[pos])>=0)pos++;
            if(start==pos || pos-start>20)throw new FormatException();
            return decimal.Parse(source.Substring(start,pos-start),CultureInfo.InvariantCulture);
        }
    }
    static string Calc(string text){
        if(text.Length>160)return "التعبير طويل";
        string s=Regex.Replace(text.Replace('٫','.').Replace('×','*').Replace('÷','/').Replace('−','-').Replace('٪','%').Replace('\t',' '),@"\d",m=>Char.GetNumericValue(m.Value[0]).ToString(CultureInfo.InvariantCulture));
        s=Regex.Replace(s,@"(?i)^([+-]?(?:[0-9]+(?:[.][0-9]+)?|[.][0-9]+)) *% *(?:من|of) +([+-]?(?:[0-9]+(?:[.][0-9]+)?|[.][0-9]+))$","($1/100)*($2)");
        try{
            var a=new Arithmetic(s);
            decimal result=a.sum();
            a.take(' ');
            if(a.pos!=s.Length)throw new FormatException();
            return Math.Round(result,10,MidpointRounding.AwayFromZero).ToString("0.##########",CultureInfo.InvariantCulture);
        }catch(DivideByZeroException){return "القسمة على صفر غير ممكنة";}
        catch(OverflowException){return "النتيجة أكبر من النطاق المتاح";}
        catch(FormatException){return "تأكد من الأرقام والأقواس والعمليات";}
    }
    static bool Matches(Stream saved,byte[] expected){
        byte[] buffer=new byte[8192];
        int offset=0;
        while(offset<expected.Length){
            int n=saved.Read(buffer,0,Math.Min(buffer.Length,expected.Length-offset));
            if(n<=0)return false;
            for(int i=0;i<n;i++)if(buffer[i]!=expected[offset+i])return false;
            offset+=n;
        }
        return saved.ReadByte()==-1;
    }
    bool Save(string name,byte[] bytes,bool fresh=false){
        using(var picker=new SaveFileDialog{FileName=name,Filter="File (*"+Path.GetExtension(name)+")|*"+Path.GetExtension(name)}){
            if(picker.ShowDialog(this)!=DialogResult.OK)return false;
            if(fresh&&File.Exists(picker.FileName)){output.Text="اختر اسماً جديداً لحماية النسخة السابقة";return false;}
            using(var file=new FileStream(picker.FileName,fresh?FileMode.CreateNew:FileMode.Create,FileAccess.Write))
                file.Write(bytes,0,bytes.Length);
            using(var saved=File.OpenRead(picker.FileName)){
                if(!Matches(saved,bytes))throw new IOException();
            }
            MessageBox.Show("تم الحفظ والتحقق من الملف");return true;
        }
    }
    void Invoice(string shop){
        if(!Regex.IsMatch(shop,@"\A[ء-غف-ي٠-٩0-9 ]{1,40}\z")){output.Text="اكتب اسم المتجر بالعربية فقط";return;}
        Save("invoice.zip",InvoiceZip(shop));
    }
    static byte[] InvoiceZip(string shop,bool phones=false,bool payments=false){
        if(!Regex.IsMatch(shop,@"\A[ء-غف-ي٠-٩0-9 ]{1,40}\z")||shop.Trim().Length==0)throw new ArgumentException();
        string[] files=phones?new[]{"index.html","README.txt","test.cjs"}:new[]{"index.html","calculator.wat","tests.csv"};
        using(var output=new MemoryStream()){
            using(var zip=new ZipArchive(output,ZipArchiveMode.Create,true)){
                foreach(string name in files){
                    using(var reader=new StreamReader(typeof(Device).Assembly.GetManifestResourceStream((phones?"shop.":"")+name),Encoding.UTF8))
                    using(var writer=new StreamWriter(zip.CreateEntry(name).Open(),new UTF8Encoding(false)))
                    {
                        string content=reader.ReadToEnd().Replace("اسم المنشأة",shop);
                        if(phones&&payments)content=content.Replace("const installments=false;","const installments=true;");
                        writer.Write(content);
                    }
                }
            }
            return output.ToArray();
        }
    }
    static byte[] AdPart(string name){
        using(var input=typeof(Device).Assembly.GetManifestResourceStream("ad."+name))
        using(var data=new MemoryStream()){
            input.CopyTo(data);
            return data.ToArray();
        }
    }
    static byte[] AdEditor(string request){
        var lines=request.Split('|').Select(x=>x.Trim()).ToArray();
        if(lines.Length!=3||lines.Any(x=>x.Length<1||x.Length>32||x.Any(Char.IsControl)))throw new ArgumentException();
        return Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(AdPart("editor.html"))
            .Replace("/*LICENSE*/","/*"+Encoding.UTF8.GetString(AdPart("LICENSE.txt"))+"*/")
            .Replace("/*MUX*/",Encoding.UTF8.GetString(AdPart("mux.js")))
            .Replace("WIND64",Convert.ToBase64String(AdPart("wind.aac")))
            .Replace("LINES64",Convert.ToBase64String(Encoding.UTF8.GetBytes(String.Join("\n",lines)))));
    }
    void Video(string request){
        byte[] editor;
        try{editor=AdEditor(request);}
        catch(ArgumentException){output.Text="فيديو متجر النور | خصم اليوم | اتصل الآن • حتى ٣٢ حرفاً للعبارة";return;}
        if(Save("advert.html",editor,true))
            output.Text="افتح القالب المحفوظ في Chrome أو Edge واختر ثلاث صور ثم أنشئ واحفظ MP4. المدة ٣٠ ثانية مع صوت هواء.";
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
                if(Environment.GetEnvironmentVariable("DEVICE_UPGRADE_CHECK")=="1"&&app.ReadNotes()!="ترقية تجريبية")return 20;
                foreach(string old in new[]{"","ملاحظاتي السابقة","  سطر\r\nثانٍ  "}){
                    string merged=MergeNotes("  تجربة نقل الملاحظات\nسطر ثانٍ 📘  ",old);
                    string marker=ImportMarker(merged,merged.Length-old.Length);
                    if(BeforeImport(merged,marker)!=old||BeforeImport(merged+"!",marker)!=null||
                        BeforeImport(merged,"bad")!=null)return 19;
                }
                using(var memo=new MemoryStream(Encoding.UTF8.GetBytes("\uFEFFملاحظة\r\nثانية")))
                    if(DecodeNotes(memo)!="ملاحظة"+Environment.NewLine+"ثانية")return 6;
                foreach(var bad in new[]{new byte[240001],new byte[0],new byte[]{65,0,66},new byte[]{195,40}}){
                    try{using(var invalid=new MemoryStream(bad))DecodeNotes(invalid);return 7;}
                    catch(InvalidDataException){}catch(DecoderFallbackException){}
                }
                using(var catalog=new StreamReader(typeof(Device).Assembly.GetManifestResourceStream("tools.tsv"),Encoding.UTF8)){
                    string table=catalog.ReadToEnd();
                    foreach(string topic in new[]{"text-to-image","video-editing","code-generation"})
                        if(!toolReport(topic,table).Contains("رخصة الكود"))return 14;
                    if(topicUrl(toolTopic("افتح أدوات الصور طلب خاص"))!="https://github.com/topics/text-to-image"||
                        topicUrl("../")!=""||toolTopic("تذكر أدوات الفيديو")!="")return 15;
                }
                if(SceneIndex("ثلاث صور عن قارب")!=1||SceneIndex("تذكر ثلاث صور")!=-1||
                    typeof(Device).Assembly.GetManifestResourceStream("images.html")==null)return 18;
                string html=Encoding.UTF8.GetString(AdEditor("عنوان|عرض|</script><script>bad()"));
                if(html.Contains("bad()")||html.Contains("LINES64")||html.Contains("WIND64")||
                    !html.Contains("Mp4Muxer")||html.Length<300000)return 16;
                try{AdEditor("أ||ج");return 17;}catch(ArgumentException){}
                const string plan="احسب ٣٠٠ - ٥٠؛ احسب الناتج × ٢؛ قائمة توفير الناتج، مراجعة";
                if(!skillResult(plan,1).EndsWith("250")||!skillResult(plan,2).EndsWith("500")||
                   !skillResult(plan,3).Contains("توفير 500")||skillResult(plan,4)!="")return 12;
                foreach(string invalid in new[]{"احسب الناتج","احسب 1/0","قائمة أ،","احذف مهارة ميزانية","احسب 1|2"})
                    if(skillResult(invalid,1)!="")return 13;
                if(CheckEdit("أ","ب","ج")==""||CheckEdit("أ","أ"," ").Length==0||
                    CheckEdit("","","ملاحظة")!=""||CheckEdit("","",new string('x',60001))=="")return 11;
                if(RestoreProject("1النور",true)!="برنامج محل هواتف بالأقساط باسم النور"||
                    RestoreProject("2النور",false)!=RestoreProject("1النور",true)||RestoreProject("1<bad>",false)!="")return 10;
                if(FindNotes("شراء هاتف أحمد\nشراء شاحن","احمد هاتف")!="شراء هاتف أحمد")return 9;
                byte[] sample={1,2,3};
                using(var exact=new MemoryStream(sample))
                using(var extra=new MemoryStream(new byte[]{1,2,3,4}))
                using(var shortFile=new MemoryStream(new byte[]{1,2}))
                    if(!Matches(exact,sample)||Matches(extra,sample)||Matches(shortFile,sample))return 4;
                app.prompt.Text="قديش بيطلع ١٥٪ من ٢٠٠؟";app.Execute();
                if(app.output.Text!="30"||Calc("(٢ + ٣) × ٤")!="20")return 5;
                app.prompt.Text="احسب ١٢ × ٥";app.Execute();
                if(app.output.Text!="60"||Calc("1/0")!="القسمة على صفر غير ممكنة")return 1;
                if(Render(new[]{"متجر الورد","خصم ٢٠٪","اطلب اليوم"}).Length<1000)return 2;
                foreach(bool payments in new[]{false,true}){
                    using(var z=new ZipArchive(new MemoryStream(InvoiceZip("متجر النور",true,payments)),ZipArchiveMode.Read))
                    using(var reader=new StreamReader(z.GetEntry("index.html").Open())){
                        string content=reader.ReadToEnd();
                        if(z.Entries.Count!=3||!content.Contains("متجر النور")||!content.Contains("const installments="+(payments?"true":"false")+";"))return 8;
                    }
                }
                using(var z=new ZipArchive(new MemoryStream(InvoiceZip("متجر الورد")),ZipArchiveMode.Read))
                    if(z.Entries.Count!=3||z.GetEntry("index.html")==null)return 3;
            }
            return 0;
        }
        Application.Run(new Device());return 0;
    }
}
