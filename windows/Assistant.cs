using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
[assembly:System.Reflection.AssemblyVersion("0.2.0.15")]

class Delivery { public string source_sha256 { get; set; } public string project_sha256 { get; set; } public string video_sha256 { get; set; } public string archive_sha256 { get; set; } }
class Job {
    public bool images, ad, calculator, campaign, draft;
    public string action { get; set; }
    public string project_state { get; set; }
    public Delivery delivery;
    public string image_state { get; set; }
    public bool local_note { get; set; }
    public string[] restaurant_fields { get; set; }
    public object resume_ticket { get; set; }
    public bool CanResume() {
        return image_state=="failed" && !String.IsNullOrWhiteSpace(prompt)
            && Regex.IsMatch(resume_ticket as string ?? "",@"\A[a-f0-9]{32}\z");
    }
    public object poll_after_seconds { get; set; }
    public object image_progress { get; set; }
    public string progress_text { get; set; }
    public string host, token, id, prompt, result, parent;
    public Job[] history;
    public string Display() {
        return "أنت • " + prompt + "\nالمساعد • " + (result ?? progress_text ?? "قيد التنفيذ…");
    }
}

static class Polling {
    public const int DefaultDelayMs = 2000;
    public const int MinDelaySeconds = 2;
    public const int MaxDelaySeconds = 15;
    public const int ImageMaxPolls = 400;
    public const int DefaultMaxPolls = 100;
    public const long ImageMaxWaitMs = (long)ImageMaxPolls * DefaultDelayMs;
    public const long DefaultMaxWaitMs = (long)DefaultMaxPolls * DefaultDelayMs;

    public static bool IsImageJob(Job response) {
        return response != null && response.image_state != null;
    }

    public static int DelayMillis(Job response) {
        if(response == null) return DefaultDelayMs;
        object retryAfter = null;
        var progress = response.image_progress as System.Collections.Generic.IDictionary<string, object>;
        if(progress != null && progress.ContainsKey("retry_after")) retryAfter = progress["retry_after"];
        return DelayMillis(response.image_state, response.poll_after_seconds, retryAfter);
    }

    public static int DelayMillis(string imageState, object pollAfterSeconds, object retryAfter) {
        if(imageState == null || imageState == "running") return DefaultDelayMs;
        int parsed = ParsePositiveSeconds(pollAfterSeconds);
        if(parsed > 0) return parsed * 1000;
        if(imageState == "queued" || imageState == "waiting") {
            int fallback = ParsePositiveSeconds(retryAfter);
            if(fallback > 0) return fallback * 1000;
        }
        return DefaultDelayMs;
    }

    public static int ParsePositiveSeconds(object raw) {
        if(raw == null || raw is bool) return 0;
        if(raw is byte || raw is sbyte || raw is short || raw is ushort || raw is int || raw is uint || raw is long) {
            long value = Convert.ToInt64(raw);
            if(value <= 0) return 0;
            if(value >= MaxDelaySeconds) return MaxDelaySeconds;
            return value < MinDelaySeconds ? MinDelaySeconds : (int)value;
        }
        if(raw is ulong) {
            ulong value = (ulong)raw;
            if(value == 0UL) return 0;
            if(value >= (ulong)MaxDelaySeconds) return MaxDelaySeconds;
            return value < (ulong)MinDelaySeconds ? MinDelaySeconds : (int)value;
        }
        if(raw is decimal) {
            // JavaScriptSerializer deserializes integer JSON literals larger than Int64.MaxValue as decimal.
            decimal value = (decimal)raw;
            if(value > (decimal)long.MaxValue && value == Math.Truncate(value)) return MaxDelaySeconds;
            return 0;
        }
        return 0;
    }

    public static int NextDelayMillis(bool imageJob, int count, long elapsedMs, int desiredDelayMs) {
        int maxPolls = imageJob ? ImageMaxPolls : DefaultMaxPolls;
        long maxWaitMs = imageJob ? ImageMaxWaitMs : DefaultMaxWaitMs;
        if(count >= maxPolls) return -1;
        long elapsed = elapsedMs < 0 ? 0 : elapsedMs;
        long remaining = maxWaitMs - elapsed;
        if(remaining <= 0) return -1;
        int bounded = desiredDelayMs < DefaultDelayMs ? DefaultDelayMs : Math.Min(desiredDelayMs, MaxDelaySeconds * 1000);
        return (int)Math.Min((long)bounded, remaining);
    }
}

class LicenseInfo { public string spdx_id { get; set; } }
class WikiPage {
    public string language { get; set; }
    public string pushed_at { get; set; }
    public string full_name { get; set; }
    public LicenseInfo license { get; set; }
    public bool archived { get; set; }
    public bool disabled { get; set; }
    public bool @private { get; set; }
    public long id { get; set; }
    public string title { get; set; }
    public string description { get; set; }
}
class WikiResults { public WikiPage[] items { get; set; } public WikiPage[] pages { get; set; } }
class Assistant : Form {
    const string VersionLabel = "0.2.0-preview.15";
    readonly System.Threading.CancellationTokenSource pollCancel = new System.Threading.CancellationTokenSource();
    dynamic speaker;
    void StopReading() {
        if(speaker==null) return;
        try { speaker.Speak("",3); }
        catch(Exception) {}
        finally { speaker=null; }
    }
    void ReadReply() {
        try {
            if(speaker!=null && speaker.Status.RunningState==2) { StopReading(); return; }
            string words=chat.SelectedText;
            if(String.IsNullOrWhiteSpace(words)) {
                words=chat.Text;
                const string mark="المساعد • ";
                int start=words.LastIndexOf(mark,StringComparison.Ordinal);
                if(start>=0) words=words.Substring(start+mark.Length);
            }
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
            status.Text="ثبّت صوتاً عربياً في ويندوز";
        } catch(Exception) { StopReading(); status.Text="تعذّرت القراءة بصوت النظام"; }
    }

    protected override void OnFormClosing(FormClosingEventArgs e) {
        StopReading();
        pollCancel.Cancel();
        base.OnFormClosing(e);
    }
    protected override void Dispose(bool disposing) {
        if(disposing) pollCancel.Dispose();
        base.Dispose(disposing);
    }
    readonly TextBox host = new TextBox(), token = new TextBox(), prompt = new TextBox();
    readonly RichTextBox chat = new RichTextBox();
    readonly ComboBox choices = new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList, Enabled=false};
    string[] targets = new string[0];
    readonly Button direct=new Button(), projects = new Button(), search = new Button(), export = new Button(), follow = new Button(), sync = new Button(), send = new Button(), restore = new Button(), demo = new Button();
    readonly Button calculate = new Button(), makeAd = new Button(), images = new Button(), download = new Button();
    Job ready;
    Job[] attachments=new Job[0];
    void SelectAttachment() {
        int index=choices.SelectedIndex;
        ready=follow.Enabled && index>=0 && index<attachments.Length ? attachments[index] : null;
        bool video=ready!=null && ready.delivery.video_sha256!=null;
        bool calc=ready!=null && ready.delivery.project_sha256!=null;
        download.Enabled=ready!=null;
        download.Text=calc?"حفظ المشروع":video?(ready.delivery.source_sha256!=null?"MP4 أو ZIP":"حفظ MP4"):ready!=null?"حفظ الصور ZIP":"حفظ المرفق";
        demo.Visible=ready==null || video || calc;
        makeAd.Visible=ready!=null && !video && !calc;
        if(follow.Enabled && index>=0)
            status.Text=ready==null?"الرد المختار بلا مرفق":calc?"مشروع الحاسبة جاهز للحفظ":video?"الفيديو جاهز للحفظ":"للإعلان اكتب اسمك التجاري | وصف قصير | دعوة للتواصل";
    }
    readonly Label status = new Label();
    static string Secret(string code) { return code.Substring(code.LastIndexOf('.')+1); }

    static async Task<byte[]> ReadLimited(Stream input, long length, int limit, System.Threading.CancellationToken cancel) {
        if(length < -1 || length==0 || length>limit) throw new IOException();
        if(length>0) {
            var data=new byte[(int)length];
            for(int offset=0;offset<data.Length;) {
                int n=await input.ReadAsync(data,offset,data.Length-offset,cancel).ConfigureAwait(false);
                if(n<=0) throw new IOException();
                offset+=n;
            }
            if(await input.ReadAsync(new byte[1],0,1,cancel).ConfigureAwait(false)!=0) throw new IOException();
            return data;
        }
        using(var body=new MemoryStream()) {
            var buffer=new byte[8192];
            int count;
            while((count=await input.ReadAsync(buffer,0,buffer.Length,cancel).ConfigureAwait(false))>0) {
                if(body.Length+count>limit) throw new IOException();
                body.Write(buffer,0,count);
            }
            if(body.Length==0) throw new IOException();
            return body.ToArray();
        }
    }
    sealed class PairedBody : ByteArrayContent {
        public readonly byte[] Data;
        public PairedBody(byte[] data) : base(data) { Data=data; }
    }
    static async Task<byte[]> GetAttachment(HttpClient http, string url) {
        using(var timer=new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(30)))
        using(var response=await http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,timer.Token).ConfigureAwait(false)) {
            response.EnsureSuccessStatusCode();
            var paired=response.Content as PairedBody;
            if(paired!=null) return paired.Data;
            using(var input=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
            using(timer.Token.Register(input.Dispose))
                return await ReadLimited(input,response.Content.Headers.ContentLength??-1,4194304,timer.Token).ConfigureAwait(false);
        }
    }

    // Framework HttpClientHandler lacks per-request TLS callbacks on some versions.
    sealed class PairedHandler : HttpMessageHandler {
        readonly string fingerprint;
        public PairedHandler(string code) { fingerprint=code.Split('.')[1]; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, System.Threading.CancellationToken cancel) {
            if(req.RequestUri.Scheme!="https") throw new IOException();
            var web=(System.Net.HttpWebRequest)System.Net.WebRequest.Create(req.RequestUri);
            web.AllowAutoRedirect=false;
            web.Proxy=null;
            web.KeepAlive=false;
            web.ConnectionGroupName=fingerprint;
            web.Method=req.Method.Method;
            web.ServerCertificateValidationCallback=(sender,cert,chain,errors)=>{
                if(cert==null || (errors & ~System.Net.Security.SslPolicyErrors.RemoteCertificateChainErrors)!=0) return false;
                using(var leaf=new System.Security.Cryptography.X509Certificates.X509Certificate2(cert))
                using(var hash=SHA256.Create()) {
                    var now=DateTime.UtcNow;
                    return now>=leaf.NotBefore.ToUniversalTime() && now<=leaf.NotAfter.ToUniversalTime()
                        && BitConverter.ToString(hash.ComputeHash(leaf.RawData)).Replace("-","").ToLowerInvariant()==fingerprint;
                }
            };
            foreach(var pair in req.Headers) web.Headers[pair.Key]=String.Join(",",pair.Value);
            using(cancel.Register(web.Abort)) {
                if(req.Content!=null) {
                    byte[] data=await req.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                    web.ContentType=req.Content.Headers.ContentType.ToString();
                    web.ContentLength=data.Length;
                    using(var output=await web.GetRequestStreamAsync().ConfigureAwait(false))
                        await output.WriteAsync(data,0,data.Length,cancel).ConfigureAwait(false);
                }
                using(var response=(System.Net.HttpWebResponse)await web.GetResponseAsync().ConfigureAwait(false))
                using(var input=response.GetResponseStream()) {
                    int limit=req.RequestUri.AbsolutePath.StartsWith("/artifacts/")?4194304:131072;
                    byte[] bytes=await ReadLimited(input,response.ContentLength,limit,cancel).ConfigureAwait(false);
                    return new HttpResponseMessage(response.StatusCode) {Content=new PairedBody(bytes)};
                }
            }
        }
    }
    static HttpClient PrivateClient(string code, int limit) {
        if(!Regex.IsMatch(code,@"\A(?:m1[.][a-f0-9]{64}[.])?[A-Za-z0-9_-]{32,128}\z")) throw new IOException();
        var http=code.StartsWith("m1.",StringComparison.Ordinal)
            ? new HttpClient(new PairedHandler(code))
            : new HttpClient(new HttpClientHandler {AllowAutoRedirect=false,UseCookies=false});
        http.MaxResponseContentBufferSize=limit;
        http.Timeout=TimeSpan.FromSeconds(limit==131072?15:30);
        return http;
    }

    readonly JavaScriptSerializer json = new JavaScriptSerializer();
    readonly string file =
#if CI_TEST
        Environment.GetCommandLineArgs().Contains("--verify-resume")
            ? Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".dat") :
#endif
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MaenishCloud","job.dat");

    static byte[] InvoiceZip(string shop) {
        if(String.IsNullOrWhiteSpace(shop) || !Regex.IsMatch(shop,@"\A[ء-غف-ي0-9 ]{1,40}\z")) throw new ArgumentException();
        using(var output=new MemoryStream()) {
            using(var zip=new ZipArchive(output,ZipArchiveMode.Create,true)) {
                foreach(string name in new[]{"index.html","calculator.wat","tests.csv"}) {
                    using(var source=typeof(Assistant).Assembly.GetManifestResourceStream(name))
                    using(var reader=new StreamReader(source,Encoding.UTF8))
                    using(var writer=new StreamWriter(zip.CreateEntry(name).Open(),new UTF8Encoding(false)))
                        writer.Write(reader.ReadToEnd().Replace("اسم المنشأة",shop));
                }
            }
            return output.ToArray();
        }
    }

    void SaveInvoice() {
        string shop=prompt.Text.Trim();
        if(!Regex.IsMatch(shop,@"\A[ء-غف-ي0-9 ]{1,40}\z")) {
            status.Text="اكتب اسم المتجر فقط بالعربية حتى ٤٠ حرفاً، مثل متجر الورد";
            return;
        }
        try {
            using(var picker=new SaveFileDialog {FileName="invoice.zip",Filter="ZIP (*.zip)|*.zip",DefaultExt="zip"}) {
                if(picker.ShowDialog(this)!=DialogResult.OK) return;
                byte[] bytes=InvoiceZip(shop);
                using(var sha=SHA256.Create()) {
                    string digest=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
                    status.Text=SaveVerified(picker.FileName,bytes,digest)+" • فك الضغط وافتح index.html";
                }
            }
        } catch(Exception) { status.Text="تعذر إنشاء الفواتير أو التحقق من الحفظ"; }
    }

    Assistant() {
        Text = "مساعدي السحابي • " + VersionLabel;
        ClientSize = new Size(640,750);
        MinimumSize = new Size(480,700);
        Font = new Font("Segoe UI",11);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(237,245,243);
        ForeColor = Color.FromArgb(16,63,67);
        RightToLeft = RightToLeft.Yes;
        Padding = new Padding(22);
        var grid = new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=1, RowCount=15 };
        Controls.Add(grid);
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        var actions=new TableLayoutPanel { RowCount=1, ColumnCount=3, Margin=System.Windows.Forms.Padding.Empty };
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,33));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,33));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,34));
        actions.Controls.Add(projects,2,0);
        projects.Dock=send.Dock=search.Dock=DockStyle.Fill;
        actions.Controls.Add(send,0,0);
        actions.Controls.Add(search,1,0);
        var media=new TableLayoutPanel { RowCount=1, ColumnCount=3, Margin=System.Windows.Forms.Padding.Empty };
        foreach (Button b in new[] {images,download,demo}) {
            media.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,33));
            b.Dock=DockStyle.Fill;
            media.Controls.Add(b);
        }
        media.Controls.Remove(demo);
        var slot=new Panel {Dock=DockStyle.Fill, Margin=System.Windows.Forms.Padding.Empty};
        slot.Controls.Add(demo);
        slot.Controls.Add(makeAd);
        media.Controls.Add(slot,2,0);
        makeAd.Dock=DockStyle.Fill;
        makeAd.Visible=false;
        makeAd.Text="إعلان ٣٠ ثانية";
        makeAd.Click += async delegate {
            if(ready==null || ready.host!=host.Text.Trim().TrimEnd('/') || ready.token!=token.Text.Trim()) return;
            var parts=prompt.Text.Split('|');
            if(parts.Length!=3 || parts.Any(t=>!Regex.IsMatch(t.Trim(),@"^[ء-غف-ْ٠-٩0-9 ،؟!.]{1,24}$") || !Regex.IsMatch(t,@"[ء-غف-ي]"))) {
                MessageBox.Show("اكتب ثلاث عبارات عربية حتى ٢٤ حرفاً لكل عبارة، مثلاً شراع | رحلة عند الشروق | راسلنا للحجز");
                return;
            }
            await Run(false,false,false,false,ready.id);
        };
        images.Text="إنشاء ٣ صور";
        images.Click += async delegate {
            if (Encoding.UTF8.GetByteCount(prompt.Text.Trim())>1200 || Regex.IsMatch(prompt.Text.Trim(),@"[\r\n]")) {
                status.Text="اكتب وصفاً بسطر واحد حتى ١٢٠٠ بايت"; return;
            }
            if(MessageBox.Show(this,"سيُرسل الوصف إلى Pollinations Classic المجاني وقد يُحفظ مع الصور علناً. لا تضع معلومات خاصة.\n\n"+prompt.Text.Trim(),"إنشاء ثلاث صور",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)
                await Run(false,false,false,true);
        };
        download.Text="حفظ الصور ZIP";
        download.Enabled=false;
        download.Click += async delegate { await DownloadImages(ready); };
        token.TextChanged += delegate { makeAd.Visible=false; demo.Visible=true; download.Enabled=false; };
        var files=new TableLayoutPanel {RowCount=1,ColumnCount=3,Margin=System.Windows.Forms.Padding.Empty};
        files.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,30));
        files.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,33));
        files.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,37));
        var invoice=new Button { Text="فواتير ZIP دون خادم", Dock=DockStyle.Fill };
        invoice.Click += delegate { SaveInvoice(); };
        send.EnabledChanged += delegate { invoice.Enabled=send.Enabled; };
        files.Controls.Add(invoice,2,0);
        files.Controls.Add(export,0,0);
        files.Controls.Add(calculate,1,0);
        export.Dock=calculate.Dock=DockStyle.Fill;
        calculate.Text="إنشاء مشروع حاسبة";
        calculate.Click += async delegate {
            if(prompt.Text.Split('|').Length!=4) {
                MessageBox.Show("اكتب اسم الحاسبة واسمَي المدخلين والمعادلة. مثال: حاسبة الخصم | السعر | النسبة | x*(1-y/100)");
                return;
            }
            await Run(false,false,false,false,null,true);
        };
        var pair=new TableLayoutPanel { ColumnCount=3, RowCount=1, Margin=System.Windows.Forms.Padding.Empty };
        foreach(int percent in new[]{33,34,33}) pair.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,percent));
        var tools=new Button {Text="المكتبة والصوت",Dock=DockStyle.Fill};
        var menu=new ContextMenuStrip();
        menu.Items.Add("ملفاتي",null,async delegate { if(sync.Enabled) await Run(false,library:"ملفاتي"); });
        menu.Items.Add("مهاراتي",null,async delegate { if(sync.Enabled) await Run(false,library:"مهاراتي"); });
        menu.Items.Add("حالة الأدوات",null,async delegate { if(sync.Enabled) await Run(false,library:"حالة الأدوات"); });
        menu.Items.Add("قراءة الرد أو إيقاف الصوت",null,delegate { ReadReply(); });
        tools.Click+=delegate { menu.Show(tools,0,tools.Height); };
        tools.Disposed+=delegate { menu.Dispose(); };
        direct.Text="اسأل بدون خادم";
        direct.Dock=sync.Dock=DockStyle.Fill;
        pair.Controls.Add(direct);
        pair.Controls.Add(sync);
        pair.Controls.Add(tools);
        send.EnabledChanged += delegate { direct.Enabled=send.Enabled; };
        direct.Click += async delegate { await AskPublic(); };
        Control[] controls = { new Label {Text=Text, Font=new Font("Segoe UI",16,FontStyle.Bold)},
            new Label {Text="عنوان الخادم الموثوق  •  HTTPS"},host,
            new Label {Text="مفتاح الاتصال أو رمز الاقتران"},token,chat,prompt,actions,choices,follow,restore,pair,media,files,status };
        int[] heights = {48,30,36,30,36,0,60,42,36,42,42,42,42,42,46};
        for (int i=0;i<controls.Length;i++) {
            grid.RowStyles.Add(i==5 ? new RowStyle(SizeType.Percent,100) : new RowStyle(SizeType.Absolute,heights[i]));
            controls[i].Dock=DockStyle.Fill;
            grid.Controls.Add(controls[i],0,i);
        }
        host.RightToLeft=token.RightToLeft=RightToLeft.No;
        host.TextChanged += delegate { token.Clear(); };
        token.UseSystemPasswordChar=true;
        chat.ReadOnly=true;
        chat.DetectUrls=true;
        chat.LinkClicked += (sender,e) => {
            if (!Regex.IsMatch(e.LinkText,@"^https://github[.]com/[a-zA-Z0-9-]{1,39}/(?![.]{1,2}$)[a-zA-Z0-9._-]{1,100}$") && !Regex.IsMatch(e.LinkText,@"^https://ar[.]wikipedia[.]org/[?]curid=[0-9]+$")) return;
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(e.LinkText){UseShellExecute=true}); }
            catch(Exception) { status.Text="تعذّر فتح الرابط"; }
        };
        projects.Text="مشاريع GitHub";
        projects.Click += async delegate { await SearchPublic(true); };
        search.Text="بحث ويكيبيديا";
        search.Click += async delegate { await SearchPublic(false); };
        chat.BackColor=Color.White;
        chat.Text="جديد • مكتبة ومهارات وقراءة صوتية. جرّب «اكتشف أدوات الصور». اكتب اسم المتجر واضغط «فواتير ZIP دون خادم» لإنشاء مشروع محلي.";
        prompt.Multiline=true;
        export.Text="حفظ TXT أو CSV";
        export.Click += delegate {
            var selectedCsv=csv;
            using(var picker=new SaveFileDialog {FileName="assistant", Filter=selectedCsv==null ? "Text (*.txt)|*.txt" : "Text (*.txt)|*.txt|CSV (*.csv)|*.csv", DefaultExt="txt"}) {
                if(picker.ShowDialog(this)!=DialogResult.OK) return;
                try {
                    if (picker.FilterIndex==2 && selectedCsv!=null) File.WriteAllText(picker.FileName,selectedCsv,new UTF8Encoding(true));
                    else SaveTranscript(picker.FileName);
                    status.Text="تم حفظ الملف";
                }
                catch(Exception) { status.Text="تعذّر حفظ الملف"; }
            }
        };
        send.Text="إرسال ذكي";
        follow.Text="متابعة الرد المختار";
        choices.SelectedIndexChanged += delegate { SelectAttachment(); };
        follow.EnabledChanged += delegate { choices.Enabled=follow.Enabled; SelectAttachment(); };
        follow.Enabled=false;
        token.TextChanged += delegate { follow.Enabled=false; };
        follow.Click += async delegate { await Run(false,false,true); };
        send.BackColor=Color.FromArgb(0,104,92);
        send.ForeColor=Color.White;
        sync.Text="تحديث سجل الجهازين";
        sync.Click += async delegate { await Run(false,true); };
        restore.Text="استعادة آخر مهمة";
        demo.Text="قائمة محلية";
        demo.Click += delegate { follow.Enabled=false; csv=null; chat.Text=Checklist(prompt.Text); status.Text="تجربة محلية بدون نموذج أو اتصال"; };
        send.Click += async delegate {
            string text=prompt.Text.Trim();
            if(text.StartsWith("ابحث عن مشاريع ",StringComparison.Ordinal)) await SearchPublic(true,text.Substring("ابحث عن مشاريع ".Length).Trim());
            else if(text.StartsWith("ابحث عن ",StringComparison.Ordinal)) await SearchPublic(false,text.Substring("ابحث عن ".Length).Trim());
            else if(text=="اكتشف أدوات الصور") await SearchPublic(true,"topic:text-to-image");
            else if(text=="اكتشف أدوات الفيديو") await SearchPublic(true,"topic:text-to-video");
            else if(text=="اكتشف أدوات الصوت") await SearchPublic(true,"topic:text-to-speech");
            else await Run(false);
        };
        restore.Click += async delegate { await Run(true); };
        Shown += async delegate { if (!Environment.GetCommandLineArgs().Contains("--smoke") && File.Exists(file)) await Run(true); };
    }

    static string WikiUrl(string query) {
        return "https://ar.wikipedia.org/w/rest.php/v1/search/page?q="+Uri.EscapeDataString(query)+"&limit=5";
    }
    string csv;
    static string Cell(string text) {
        var value=Regex.Replace(text ?? "",@"[\p{Cc}\p{Cf}\p{Z}]+"," ").Trim();
        if(value.Length>0 && "=+-@＝＋－＠".IndexOf(value[0])>=0) value="'"+value;
        return "\"" + value.Replace("\"","\"\"") + "\"";
    }
    static string GithubUrl(string query) {
        return "https://api.github.com/search/repositories?q="+Uri.EscapeDataString(query+" archived:false")+"&per_page=5";
    }
    string RenderWiki(string body, bool github=false) {
        var data=json.Deserialize<WikiResults>(body);
        var pages=github ? data.items : data.pages;
        var text=new StringBuilder("ويكيبيديا العربية");
        var rows=new StringBuilder("العنوان,الوصف,المصدر\r\n");
        if(github) {
            text=new StringBuilder("مشاريع GitHub • راجع الترخيص وتكاليف التشغيل");
            rows=new StringBuilder("المشروع,الوصف,الترخيص,اللغة,آخر دفع UTC,المصدر\r\n");
        }
        int count=0;
        foreach(var page in pages.Where(x=>x.id>0).Take(5)) {
            string license="غير محدد";
            string language=String.IsNullOrWhiteSpace(page.language) ? "غير محدد" : page.language;
            DateTime pushed;
            var culture=System.Globalization.CultureInfo.InvariantCulture;
            string date=DateTime.TryParseExact(page.pushed_at,"yyyy-MM-dd'T'HH:mm:ss'Z'",culture,
                System.Globalization.DateTimeStyles.None,out pushed) ? pushed.ToString("yyyy-MM-dd",culture) : "غير محدد";
            if(github) {
                page.title=page.full_name;
                if(page.archived || page.disabled || page.@private || !Regex.IsMatch(page.title??"", @"^[a-zA-Z0-9-]{1,39}/(?![.]{1,2}\z)[a-zA-Z0-9._-]{1,100}\z")) continue;
                string code=page.license==null ? "" : page.license.spdx_id;
                if(Regex.IsMatch(code??"", @"^[a-zA-Z0-9.+-]{1,64}\z") && code!="NOASSERTION" && code!="NONE") license=code;
            }
            if(String.IsNullOrWhiteSpace(page.title)) continue;
            text.Append("\n\n").Append(++count).Append(" • ").Append(page.title);
            if(!String.IsNullOrWhiteSpace(page.description)) text.Append("\n").Append(page.description);
            if(github) text.Append("\nالترخيص • ").Append(license).Append(" • ").Append(language).Append("\nآخر دفع UTC • ").Append(date);
            string link=github ? "https://github.com/"+page.title : "https://ar.wikipedia.org/?curid="+page.id.ToString(System.Globalization.CultureInfo.InvariantCulture);
            text.Append("\n").Append(link);
            rows.Append(Cell(page.title)).Append(',').Append(Cell(page.description)).Append(',');
            if(github) rows.Append(Cell(license)).Append(',').Append(Cell(language)).Append(',').Append(Cell(date)).Append(',');
            rows.Append(Cell(link)).Append("\r\n");
        }
        csv=count>0 ? rows.ToString() : null;
        if(count==0) text.Append("\nلم نجد نتائج");
        return text.ToString();
    }
    static async Task<string> FetchPublic(string query, bool github) {
            using(var web=new HttpClient(new HttpClientHandler {AllowAutoRedirect=false,UseCookies=false})) {
                web.Timeout=TimeSpan.FromSeconds(15);
                web.MaxResponseContentBufferSize=131072;
                web.DefaultRequestHeaders.UserAgent.ParseAdd("MaenishAssistant/0.1 (https://github.com/maenish-ai/YourAssistantAgent)");
                return await web.GetStringAsync(github ? GithubUrl(query) : WikiUrl(query)).ConfigureAwait(false);
            }
    }
    static string PublicBody(string question) {
        return new JavaScriptSerializer().Serialize(new { messages=new[] { new { role="user", content=question } } });
    }
    async Task AskPublic() {
        string q=prompt.Text.Trim();
        if(q.Length==0 || q.Length>2000 || new[]{host.Text.Trim(),Secret(token.Text.Trim())}.Any(x=>x.Length>0 && q.Contains(x))) {
            status.Text="اكتب سؤالاً عاماً حتى ٢٠٠٠ حرف دون العنوان أو المفتاح"; return;
        }
        if(MessageBox.Show(this,"سؤال عام فقط. تجنّب البيانات الخاصة. الحصة المشتركة ٣٠ رداً يومياً.\n\n"+q,
            "إرسال إلى Pollinations Classic؟",MessageBoxButtons.YesNo,MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
        follow.Enabled=projects.Enabled=search.Enabled=send.Enabled=sync.Enabled=restore.Enabled=calculate.Enabled=makeAd.Enabled=images.Enabled=demo.Enabled=false;
        status.Text="بانتظار Pollinations…";
        try {
            string dir=Path.GetDirectoryName(file);
            Directory.CreateDirectory(dir);
            string stamp=Path.Combine(dir,"direct.wait");
            if(File.Exists(stamp) && long.Parse(File.ReadAllText(stamp))>DateTime.UtcNow.Ticks) {
                status.Text="انتظر انتهاء مهلة الخدمة قبل السؤال التالي"; return;
            }
            File.WriteAllText(stamp,DateTime.UtcNow.AddSeconds(46).Ticks.ToString());
            using(var http=new HttpClient(new HttpClientHandler { AllowAutoRedirect=false, UseCookies=false })) {
                http.Timeout=TimeSpan.FromSeconds(60);
                http.MaxResponseContentBufferSize=65536;
                using(var response=await http.PostAsync("https://text.pollinations.ai/",new StringContent(PublicBody(q),Encoding.UTF8,"application/json"))) {
                    var retry=response.Headers.RetryAfter;
                    if(retry!=null) {
                        var until=retry.Date ?? DateTimeOffset.UtcNow.Add(retry.Delta ?? TimeSpan.Zero);
                        if(until.UtcDateTime.Ticks>long.Parse(File.ReadAllText(stamp)))
                            File.WriteAllText(stamp,until.UtcDateTime.Ticks.ToString());
                    }
                    if((int)response.StatusCode==402 || (int)response.StatusCode==429) {
                        status.Text="الخدمة المجانية مشغولة أو انتهت الحصة. حاول لاحقاً"; return;
                    }
                    if((int)response.StatusCode!=200 || response.Content.Headers.ContentType.MediaType!="text/plain") throw new IOException();
                    string reply=(await response.Content.ReadAsStringAsync()).Trim();
                    if(reply.Length==0) throw new IOException();
                    csv=null;
                    chat.Text=reply;
                    status.Text="رد Pollinations • راجع المعلومات قبل استخدامها";
                }
            }
        } catch(Exception) { status.Text="تعذّر الحصول على رد نصي. حاول لاحقاً"; }
        finally { projects.Enabled=search.Enabled=send.Enabled=sync.Enabled=restore.Enabled=calculate.Enabled=makeAd.Enabled=images.Enabled=demo.Enabled=true; }
    }
    async Task SearchPublic(bool github,string requested=null) {
        string query=requested ?? prompt.Text.Trim();
        if(query.Length==0 || query.Length>160 || Regex.IsMatch(query,@"[\p{Cc}\p{Cf}]")) {
            status.Text="اكتب عبارة بحث في سطر واحد حتى ١٦٠ حرفاً"; return;
        }
        if(MessageBox.Show(this,"سيُرسل هذا النص فقط للبحث العام. تجنّب المعلومات الخاصة.\n\n"+query,
            github?"إرسال إلى GitHub؟":"إرسال إلى ويكيبيديا العربية؟",MessageBoxButtons.YesNo,MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
        follow.Enabled=projects.Enabled=search.Enabled=send.Enabled=sync.Enabled=restore.Enabled=calculate.Enabled=makeAd.Enabled=images.Enabled=demo.Enabled=false;
        status.Text="جارٍ البحث…";
        try {
            chat.Text=RenderWiki(await FetchPublic(query, github),github);
            status.Text=github ? "نتائج GitHub" : "نتائج ويكيبيديا العربية";
        } catch(Exception) { status.Text="تعذّر البحث. حاول لاحقاً"; }
        finally { projects.Enabled=search.Enabled=send.Enabled=sync.Enabled=restore.Enabled=calculate.Enabled=makeAd.Enabled=images.Enabled=demo.Enabled=true; }
    }
    void SaveTranscript(string path) {
        File.WriteAllText(path,chat.Text,new UTF8Encoding(true));
    }
    static string Checklist(string text) {
        if (String.IsNullOrWhiteSpace(text)) text="خبز، حليب، تفاح";
        return String.Join(Environment.NewLine,text.Split('،',',','\n').Select(x=>x.Trim()).Where(x=>x.Length>0).Select(x=>"☐ "+x));
    }
    void Save(Job job) {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        var bytes=ProtectedData.Protect(Encoding.UTF8.GetBytes(json.Serialize(job)),null,DataProtectionScope.CurrentUser);
        File.WriteAllBytes(file+".tmp",bytes);
        if (File.Exists(file)) File.Replace(file+".tmp",file,null);
        else File.Move(file+".tmp",file);
    }
    Job Read() {
        return json.Deserialize<Job>(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser)));
    }
#if CI_TEST
    DialogResult? simulatedChoice;
    bool? liveApproval;
    bool liveCampaign;
    static void MeasureClient(string phase, int bytes) {
        using(var process=System.Diagnostics.Process.GetCurrentProcess()) {
            string line=String.Format("ClientMemory Windows phase={0} bytes={1} rssKiB={2} peakWorkingSetKiB={3}",
                phase,bytes,process.WorkingSet64/1024,process.PeakWorkingSet64/1024);
            File.AppendAllText(Path.Combine(Environment.GetEnvironmentVariable("RUNNER_TEMP"),"client-memory.log"),line+Environment.NewLine);
        }
    }
#endif
    static string SaveVerified(string path,byte[] bytes,string digest) {
        File.WriteAllBytes(path,bytes);
        using(var file=File.OpenRead(path))
        using(var sha=SHA256.Create()) {
            if(file.Length!=bytes.Length || BitConverter.ToString(sha.ComputeHash(file)).Replace("-","").ToLowerInvariant()!=digest)
                throw new IOException();
        }
        return "تم التحقق من الحفظ • "+digest.Substring(0,12);
    }
    async Task DownloadImages(Job job) {
        if(job==null || job.host!=host.Text.Trim().TrimEnd('/') || job.token!=token.Text.Trim()) return;
        bool video=job.delivery.video_sha256!=null;
        bool originals=false;
        if(video && Regex.IsMatch(job.delivery.source_sha256??"",@"^[a-f0-9]{64}\z")) {
            var choice=
#if CI_TEST
                simulatedChoice ??
#endif
                MessageBox.Show(this,"نعم لحفظ الإعلان MP4\nلا لحفظ الصور الثلاث ZIP","اختيار الملف",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
            if(choice!=DialogResult.Yes && choice!=DialogResult.No) return;
            originals=choice==DialogResult.No;
            video=!originals;
        }
        download.Enabled=false;
        string name=job.delivery.project_sha256!=null?"project.zip":video?"ad.mp4":"images.zip";
        try {
            using(var http=PrivateClient(job.token,4194304))
            using(var sha=SHA256.Create())
            using(var picker=new SaveFileDialog {FileName=name,Filter=video?"MP4 (*.mp4)|*.mp4":"ZIP (*.zip)|*.zip"}) {
                http.MaxResponseContentBufferSize=4194304;
                http.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",Secret(job.token));
                var bytes=await GetAttachment(http,job.host+"/artifacts/"+Guid.ParseExact(job.id,"D").ToString()+"/"+name);
                string digest=originals?job.delivery.source_sha256:job.delivery.project_sha256??job.delivery.video_sha256??job.delivery.archive_sha256;
                if(BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant()!=digest)
                    throw new IOException();
#if CI_TEST
                if(liveApproval==true) {
                    if(name!="images.zip" && name!="ad.mp4") throw new IOException();
                    picker.FileName=Path.Combine(Environment.GetEnvironmentVariable("CI_PROOF"),name);
                }
                if(Environment.GetCommandLineArgs().Contains("--verify-restart") || Environment.GetCommandLineArgs().Contains("--relay-receive")) {
                    if(Environment.GetCommandLineArgs().Contains("--relay-receive")) {
                        if((video && bytes.Length!=4194304) || (name=="images.zip" && bytes.Length<3145728))
                            throw new IOException();
                        MeasureClient(name,bytes.Length);
                    }
                    string temporary=Path.GetTempFileName();
                    try {
                        if(!SaveVerified(temporary,bytes,digest).EndsWith(digest.Substring(0,12))) throw new IOException();
                        Console.WriteLine("Verified saved "+name+" "+digest.Substring(0,12));
                    } finally { File.Delete(temporary); }
                    if(video) status.Text=bytes.Length>8 && Encoding.ASCII.GetString(bytes,4,4)=="ftyp" ? "MP4 verified" : "MP4 invalid";
                    else status.Text=bytes.Length>4 && bytes[0]==80 && bytes[1]==75 ? "ZIP verified" : "ZIP invalid";
                    return;
                }
#endif
                if(ready!=job || IsDisposed) return;
#if CI_TEST
                if(liveApproval!=true)
#endif
                    if(picker.ShowDialog(this)!=DialogResult.OK) return;
                string destination=picker.FileName;
                status.Text="جارٍ الحفظ والتحقق…";
                string receipt=await Task.Run(()=>SaveVerified(destination,bytes,digest));
                if(ready==job && !IsDisposed) status.Text=receipt;
            }
        } catch(Exception) { status.Text="تعذّر تنزيل الملف أو التحقق منها أو حفظها"; }
        finally { if(ready==job) download.Enabled=true; }
    }
    static string RestaurantDraft(string[] values) {
        if(values==null || values.Length!=3 || values.Any(v=>v==null ||
            !Regex.IsMatch(v,@"\A[ء-غف-ْ٠-٩0-9 ،؟!.]{1,24}\z") || !Regex.IsMatch(v,"[ء-غف-ي]"))) return null;
        return "فيديو إعلاني لمطعم | "+String.Join(" | ",values);
    }

    string EditRestaurant(string[] fields) {
        if(fields==null || fields.Length!=3 || fields.Any(v=>v==null)) return null;
        int focus=Array.IndexOf(fields,"");
        if(focus<0) return null;
        using(var form=new Form {Text="أكمل إعلان المطعم • ٣٠ ثانية",ClientSize=new Size(410,310),
            Font=this.Font,StartPosition=FormStartPosition.CenterParent,RightToLeft=RightToLeft.Yes,
            FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}) {
            var labels=new[]{"اسم المطعم","الطبق أو العرض","دعوة للحجز أو الطلب"};
            var boxes=new TextBox[3];
            for(int i=0;i<3;i++) {
                form.Controls.Add(new Label {Text=labels[i],Left=16,Top=8+i*69,Width=376,Height=28});
                boxes[i]=new TextBox {Text=fields[i],Left=16,Top=37+i*69,Width=376,TabIndex=i};
                form.Controls.Add(boxes[i]);
            }
            var review=new Button {Text="مراجعة الخطة",Left=222,Top=258,Width=170,Height=42,TabIndex=3};
            var cancel=new Button {Text="إلغاء",Left=16,Top=258,Width=130,Height=42,DialogResult=DialogResult.Cancel,TabIndex=4};
            form.Controls.AddRange(new Control[]{review,cancel,new Label {Text="حتى ٢٤ حرفاً عربياً لكل حقل",Left=16,Top=217,Width=376,Height=33}});
            form.CancelButton=cancel;
            form.ActiveControl=boxes[focus];
            string draft=null;
            review.Click+=delegate {
                draft=RestaurantDraft(boxes.Select(b=>b.Text.Trim()).ToArray());
                if(draft==null) MessageBox.Show(form,"أكمل كل حقل بالعربية حتى ٢٤ حرفاً دون فاصل عمودي");
                else form.DialogResult=DialogResult.OK;
            };
            return form.ShowDialog(this)==DialogResult.OK ? draft : null;
        }
    }

    async Task Run(bool resume, bool latest=false, bool replyToLast=false, bool createImages=false, string source=null, bool project=false, string library=null) {
        makeAd.Visible=false;
        demo.Visible=true;
        ready=null;
        download.Enabled=false;
        csv=null;
        bool canFollow=follow.Enabled;
        follow.Enabled=false;
        projects.Enabled=search.Enabled=sync.Enabled=send.Enabled=restore.Enabled=calculate.Enabled=makeAd.Enabled=images.Enabled=demo.Enabled=host.Enabled=token.Enabled=false;
        try {
            Job job;
            if (resume) {
                if (!File.Exists(file)) { status.Text="لا توجد مهمة محفوظة"; return; }
                job=Read();
                host.Text=job.host;
                token.Text=job.token;
                if(job.draft) { prompt.Text=job.prompt; status.Text="مسودة لم تُنفذ"; return; }
            } else {
                job=new Job {calculator=project,images=createImages,ad=source!=null,parent=source,host=host.Text.Trim().TrimEnd('/'),token=token.Text.Trim(),id=Guid.NewGuid().ToString(),prompt=library??prompt.Text.Trim()};
                if (!Regex.IsMatch(job.host,@"^https://[a-zA-Z0-9.-]+(:[0-9]{1,5})?$") ||
                    !Regex.IsMatch(job.token,@"^(?:m1[.][a-f0-9]{64}[.])?[a-zA-Z0-9_-]{32,128}$") || (!latest && (job.prompt.Length==0 || Encoding.UTF8.GetByteCount(job.prompt)>8192))) {
                    follow.Enabled=canFollow; status.Text="تحقق من عنوان HTTPS والمفتاح ونص الرسالة"; return;
                }
                if(replyToLast) {
                    var prior=Read();
                    if(!canFollow || prior.host!=job.host || prior.token!=job.token || prior.prompt!=null)
                        throw new IOException();
                    if(choices.SelectedIndex<0 || targets[0]!=prior.id) throw new IOException();
                    job.parent=targets[choices.SelectedIndex];
                }
                if(latest) { job.id="latest"; job.prompt=null; }
                else if(library==null) { Save(job); prompt.Clear(); }
            }
            status.Text="جارٍ الاتصال…";
            bool resumeSent=false;
            var waitClock=System.Diagnostics.Stopwatch.StartNew();
            using(var client=PrivateClient(job.token,131072))
            for(int i=0;!IsDisposed;i++) {
                int delayMs=Polling.DefaultDelayMs;
                var path=job.prompt!=null && job.parent!=null ? "/follow/"+job.id+"/"+job.parent : "/jobs/"+job.id;
                if(job.calculator && job.prompt!=null) path="/projects/"+job.id;
                else if(job.ad && job.prompt!=null) path="/ads/"+job.id+"/"+job.parent;
                else if(job.images && job.prompt!=null) path=(job.campaign?"/campaigns/":"/images/")+job.id;
                using(var req=new HttpRequestMessage(job.prompt==null?HttpMethod.Get:HttpMethod.Put,job.host+path)) {
                    if(job.images && job.prompt!=null) req.Headers.Add("X-Public-Consent","pollinations-public-v1");
                    if(job.prompt!=null && path.StartsWith("/jobs/")) req.Headers.Add("X-Plan","arabic-v1");
                    req.Headers.Add("X-Recent-Jobs","1");
                    req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",Secret(job.token));
                    if(job.prompt!=null) req.Content=new StringContent(job.prompt,Encoding.UTF8,"text/plain");
                    using(var response=await client.SendAsync(req)) {
                        int code=(int)response.StatusCode;
                        if(code!=200 && code!=202) throw new IOException();
                        var reply=json.Deserialize<Job>(await response.Content.ReadAsStringAsync());
                        if(reply.prompt==null || (code==200)!=(reply.result!=null)) throw new IOException();
                        if(library!=null) {
                            if(!reply.local_note || reply.prompt!=library || reply.action!="clarify") throw new IOException();
                            chat.Text=reply.result;
                            status.Text="مكتبة المحرّك";
                            return;
                        }
                        if(reply.action!=null) {
                            if(code!=200 || job.prompt==null || job.prompt!=reply.prompt || !path.StartsWith("/jobs/")) throw new IOException();
                            if(reply.action=="open_file") {
                                if(!job.prompt.StartsWith("افتح ملف ") || job.draft) throw new IOException();
                                job.id=Guid.ParseExact(reply.result,"D").ToString();
                                job.prompt=null;
                                Save(job);
                                waitClock.Restart();
                                continue;
                            }
                            job.draft=true;
                            Save(job);
                            bool calcPlan=reply.action=="calculator", campaignPlan=reply.action=="campaign";
                            if(reply.action=="clarify") {
                                chat.Text=reply.result; prompt.Text=job.prompt; status.Text="وضّح الطلب";
                                if(reply.local_note) {
                                    prompt.Clear();
                                    status.Text="مكتبة المحرّك";
                                    return;
                                }
                                string updated=EditRestaurant(reply.restaurant_fields);
                                if(updated==null) return;
                                job.prompt=updated;
                                Save(job);
                                prompt.Text=updated;
                                waitClock.Restart();
                                continue;
                            }
                            if(!calcPlan && !campaignPlan && reply.action!="images") throw new IOException();
                            var parts=reply.result.Split('\n');
                            if(parts.Length!=(campaignPlan?2:1) || reply.result.Length>800) throw new IOException();
                            string review=calcPlan?"إنشاء واختبار حاسبة على خادمك وحفظها بصيغة ZIP.\n\n"+reply.result:
                                "توليد ٣ صور. سيُرسل الوصف التالي إلى Pollinations Classic وقد يُخزّن علناً. تجنّب المعلومات الخاصة.\n\n"+parts[0]+
                                (campaignPlan?"\n\nتركيب إعلان ٣٠ ثانية على خادمك بهذه العبارات\n"+parts[1]:"");
                            bool accepted;
#if CI_TEST
                            if(liveApproval.HasValue) {
                                string expected="Watercolor painting of a white lighthouse with a red roof on a rocky island at sunset, turquoise sea";
                                if(liveCampaign) expected+="\nرحلة إلى المنارة | اكتشف التفاصيل | تواصل معنا اليوم";
                                if(job.host!="https://127.0.0.1:8790" || reply.action!=(liveCampaign?"campaign":"images") ||
                                   reply.result!=expected) throw new IOException();
                                accepted=liveApproval.Value;
                            } else
#endif
                            accepted=MessageBox.Show(this,review,"مراجعة الخطة قبل التنفيذ",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
                            if(!accepted) {
                                prompt.Text=job.prompt; status.Text="لم تُنفذ الخطة"; return;
                            }
                            job.draft=false;
                            job.calculator=calcPlan;
                            job.images=!calcPlan;
                            job.campaign=campaignPlan;
                            job.prompt=reply.result;
                            Save(job);
                            waitClock.Restart();
                            continue;
                        }
                        if(reply.image_state!=null && !job.ad) job.images=true;
                        if(job.id=="latest") {
                            Guid parsed;
                            if(!Guid.TryParseExact(reply.id,"D",out parsed)) throw new IOException();
                            job.id=parsed.ToString();
                            Save(job);
                        }
                        if(job.prompt!=null) { job.prompt=null; Save(job); }
                        var turns=(reply.history ?? new Job[0]).Concat(new[] {reply});
                        chat.Text=String.Join("\n\n",turns.Select(item=>item.Display()));
                        chat.SelectionStart=chat.TextLength;
                        chat.ScrollToCaret();
                        if(code==200) {
                            if(!resumeSent && reply.CanResume() && req.Method==HttpMethod.Get &&
                                MessageBox.Show(this,"سيُرسل الوصف مجدداً إلى Pollinations Classic وقد يُحفظ علناً مع الصور. تجنّب المعلومات الخاصة.\\n\\n"+reply.prompt,
                                    "استئناف الصور الناقصة؟",MessageBoxButtons.YesNo,MessageBoxIcon.Question,
                                    MessageBoxDefaultButton.Button2)==DialogResult.Yes) {
                                resumeSent=true;
                                status.Text="جارٍ التحقق من الاستئناف…";
                                using(var resumeRequest=new HttpRequestMessage(HttpMethod.Put,job.host+"/images/"+Guid.ParseExact(job.id,"D")+"/resume")) {
                                    resumeRequest.Headers.Authorization=new AuthenticationHeaderValue("Bearer",Secret(job.token));
                                    resumeRequest.Headers.Add("X-Public-Consent","pollinations-public-v1");
                                    resumeRequest.Content=new StringContent((string)reply.resume_ticket,Encoding.UTF8,"text/plain");
                                    // Reconcile via GET even if the response was lost.
                                    try { using(var ack=await client.SendAsync(resumeRequest)) {} }
                                    catch(HttpRequestException) {}
                                    catch(TaskCanceledException) {}
                                    catch(IOException) {}
                                    catch(System.Net.WebException) {}
                                }
                                waitClock.Restart();
                                continue;
                            }
                            reply.id=job.id;
                            var eligible=turns.Reverse().Where(t=>t.result!=null && !String.IsNullOrEmpty(t.id)).ToArray();
                            targets=eligible.Select(t=>Guid.ParseExact(t.id,"D").ToString()).ToArray();
                            choices.Items.Clear();
                            attachments=new Job[eligible.Length];
                            for(int n=0;n<eligible.Length;n++) {
                                var label=eligible[n].prompt.Replace("\n"," ").Replace("\r"," ");
                                var d=eligible[n].delivery;
                                if(d!=null && Regex.IsMatch(d.project_sha256??d.video_sha256??d.archive_sha256??"",@"^[a-f0-9]{64}\z")) {
                                    attachments[n]=new Job {id=targets[n],host=job.host,token=job.token,delivery=d};
                                    label=(d.project_sha256!=null?"[مشروع] ":d.video_sha256!=null?"[فيديو] ":"[صور] ")+label;
                                }
                                choices.Items.Add((n==0?"الحالي": "سابق "+n)+" • "+label.Substring(0,Math.Min(60,label.Length)));
                            }
                            choices.SelectedIndex=0;
                            follow.Enabled=true;
                            SelectAttachment();
                            return;
                        }
                        bool imageWait=job.images || Polling.IsImageJob(reply);
                        delayMs=Polling.NextDelayMillis(imageWait,i,waitClock.ElapsedMilliseconds,Polling.DelayMillis(reply));
                        if(delayMs<=0) break;
                        status.Text=reply.progress_text??"استلم الخادم طلبك…";
                    }
                }
                try { await Task.Delay(delayMs,pollCancel.Token); }
                catch(TaskCanceledException) { return; }
            }
            if(!IsDisposed) status.Text="استعد المهمة لاحقاً";
        } catch(Exception) { if(!IsDisposed) status.Text="تعذّر الاتصال أو فتح التخزين الآمن. جرّب الاستعادة"; }
        finally { if(!IsDisposed) projects.Enabled=search.Enabled=sync.Enabled=send.Enabled=restore.Enabled=calculate.Enabled=makeAd.Enabled=images.Enabled=demo.Enabled=host.Enabled=token.Enabled=true; }
    }
#if CI_TEST
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr GetActiveWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr GetDlgItem(IntPtr window, int id);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr w, IntPtr l);

    async Task<bool> VerifyResumeDialog(bool accept) {
        bool clicked=false;
        using(var timer=new System.Windows.Forms.Timer {Interval=100}) {
            timer.Tick += delegate {
                var dialog=GetActiveWindow();
                if(dialog==IntPtr.Zero || dialog==Handle) return;
                var button=GetDlgItem(dialog,accept?6:7); // IDYES / IDNO
                if(button==IntPtr.Zero) return;
                timer.Stop();
                clicked=true;
                SendMessage(button,0x00F5,IntPtr.Zero,IntPtr.Zero); // BM_CLICK
            };
            timer.Start();
            await Run(false,true);
        }
        return clicked && chat.Text.Contains(accept?"resume-complete":"paused")
            && Read().resume_ticket==null && !json.Serialize(Read()).Contains("0123456789abcdef0123456789abcdef");
    }
#endif
    [STAThread] static int Main(string[] args) {
        System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
        Application.EnableVisualStyles();
        using(var app=new Assistant()) {
#if CI_TEST
            if(args.Contains("--live-images") && args.Contains("--smoke") && Environment.GetEnvironmentVariable("GITHUB_ACTIONS")=="true") {
                int result=1;
                app.Shown += async delegate {
                    app.host.Text="https://127.0.0.1:8790";
                    app.token.Text=Environment.GetEnvironmentVariable("CI_PAIR");
                    app.liveCampaign=Environment.GetEnvironmentVariable("CI_CAMPAIGN")=="yes";
                    app.prompt.Text=app.liveCampaign?"اعملي فيديو إعلاني عربي 30 ثانية لرحلة إلى المنارة":"اعملي 3 صور مختلفة عن منارة";
                    app.liveApproval=false;
                    await app.Run(false);
                    if(app.status.Text=="لم تُنفذ الخطة" && !app.download.Enabled) {
                        app.liveApproval=true;
                        await app.Run(false);
                        if(app.ready!=null && app.liveCampaign && app.ready.delivery.video_sha256!=null &&
                           app.ready.delivery.source_sha256!=null) {
                            app.simulatedChoice=DialogResult.Yes;
                            await app.DownloadImages(app.ready);
                            if(app.status.Text.StartsWith("تم التحقق من الحفظ • ")) {
                                app.simulatedChoice=DialogResult.No;
                                await app.DownloadImages(app.ready);
                                if(app.status.Text.StartsWith("تم التحقق من الحفظ • ")) result=0;
                            }
                        } else if(app.ready!=null && !app.liveCampaign && app.ready.delivery.archive_sha256!=null) {
                            await app.DownloadImages(app.ready);
                            if(app.status.Text.StartsWith("تم التحقق من الحفظ • ")) result=0;
                        }
                    }
                    app.Close();
                };
                Application.Run(app);
                return result;
            }
            if(args.Contains("--public-probe")) {
                foreach(bool github in new[] {false,true}) {
                    string source=github?"GitHub":"Wikipedia";
                    string endpoint=github?"https://github.com/":"https://ar.wikipedia.org/?curid=";
                    string body;
                    try { body=FetchPublic(github?"video editor":"عمان",github).GetAwaiter().GetResult(); }
                    catch(HttpRequestException) { File.AppendAllText("probe.log",source+" unavailable\n"); continue; }
                    catch(TaskCanceledException) { File.AppendAllText("probe.log",source+" timeout\n"); continue; }
                    string rendered=app.RenderWiki(body,github);
                    if(!rendered.Contains(endpoint) || app.csv==null || !app.csv.Contains(endpoint)) return 5;
                    File.AppendAllText("probe.log",source+" live CSV OK\n");
                }
                return 0;
            }
            if(args.Contains("--verify-resume") || args.Contains("--verify-sync") || args.Contains("--verify-restart") || args.Contains("--relay-send") || args.Contains("--relay-receive")) {
                // Trust only this run's exact leaf, inside the separate test executable.
                System.Net.ServicePointManager.ServerCertificateValidationCallback =
                    (sender, cert, chain, errors) => {
                        if (cert == null || (errors & ~System.Net.Security.SslPolicyErrors.RemoteCertificateChainErrors) != 0)
                            return false;
                        using (var hash = SHA256.Create()) {
                            var digest = BitConverter.ToString(hash.ComputeHash(cert.GetRawCertData())).Replace("-", "").ToLowerInvariant();
                            return digest == Environment.GetEnvironmentVariable("TEST_CERT_HASH");
                        }
                    };
                int exit=1;
                app.Shown += async delegate {
                    if(args.Contains("--verify-resume")) {
                        app.host.Text="https://localhost:8791";
                        app.token.Text=Environment.GetEnvironmentVariable("AGENT_TOKEN");
                        if(await app.VerifyResumeDialog(false) && await app.VerifyResumeDialog(true)) exit=0;
                        File.Delete(app.file);
                        app.Close();
                        return;
                    }
                    if(args.Contains("--verify-restart")) {
                        for(int i=0;i<150 && !app.follow.Enabled;i++) await Task.Delay(100);
                        var saved=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".txt");
                        app.SaveTranscript(saved);
                        var text=File.ReadAllText(saved);
                        if(app.follow.Enabled && text.Contains("ماذا في القائمة؟") && text.Contains("غير متصل")
                            && !text.Contains(Environment.GetEnvironmentVariable("AGENT_TOKEN"))) {
                            app.prompt.Text="حاسبة الخصم | السعر | النسبة | x*(1-y/100)";
                            await app.Run(false,false,false,false,null,true);
                            if(app.download.Enabled && app.ready!=null && app.ready.delivery.project_sha256!=null) {
                                await app.DownloadImages(app.ready);
                                if(app.status.Text=="ZIP verified") exit=0;
                            }
                        }
                        app.Close();
                        return;
                    }
                    app.host.Text="https://localhost:8787";
                    app.token.Text=Environment.GetEnvironmentVariable("AGENT_TOKEN");
                    if(args.Contains("--relay-send")) {
                        app.prompt.Text="بدي حاسبة";
                        await app.Run(false);
                        if(!app.Read().draft || app.status.Text!="وضّح الطلب") { app.Close(); return; }
                        app.prompt.Text="حاسبة المساحة | الطول | العرض | x*y";
                        await app.Run(false,false,false,false,null,true);
                        if(app.ready!=null && app.ready.delivery.project_sha256!=null) exit=0;
                        app.Close();
                        return;
                    }
                    if(args.Contains("--relay-receive")) MeasureClient("start",0);
                    await app.Run(false,true);
                    if(args.Contains("--relay-receive")) {
                        if(app.chat.Text.Contains("CI android") && app.choices.Items.Count==4 && !app.download.Enabled) {
                            for(int n=3;n>=1;n--) {
                                app.choices.SelectedIndex=n;
                                if(app.ready==null || !app.download.Enabled || app.makeAd.Visible!=(n==2)) break;
                                var delivery=app.ready.delivery;
                                if((n==3 && delivery.project_sha256==null) || (n==2 && delivery.archive_sha256==null)
                                   || (n==1 && delivery.video_sha256==null)) break;
                                if(n==1) {
                                    if(delivery.source_sha256==null) break;
                                    app.simulatedChoice=DialogResult.Yes;
                                }
                                await app.DownloadImages(app.ready);
                                if(app.status.Text!=(n==1?"MP4 verified":"ZIP verified")) break;
                                if(n==1) {
                                    app.simulatedChoice=DialogResult.No;
                                    await app.DownloadImages(app.ready);
                                    if(app.status.Text!="ZIP verified" || !app.download.Enabled) break;
                                    app.choices.SelectedIndex=0;
                                    if(!app.download.Enabled && app.ready==null) {
                                        app.host.Text="https://localhost:8788";
                                        app.token.Text=Environment.GetEnvironmentVariable("AGENT_TOKEN");
                                        await app.Run(false,true);
                                        if(app.choices.Items.Count!=1 || app.ready==null ||
                                           app.ready.delivery.project_sha256==null || !app.chat.Text.Contains("استلام خاص")) break;
                                        await app.DownloadImages(app.ready);
                                        if(app.status.Text!="ZIP verified") break;
                                        app.host.Text="https://127.0.0.1:8789";
                                        string pin=File.ReadAllText(Path.Combine(Environment.GetEnvironmentVariable("RUNNER_TEMP"),"session-pin.txt")).Trim();
                                        string secret=Environment.GetEnvironmentVariable("AGENT_TOKEN");
                                        // A wrong pin must fail TLS, even for an otherwise reachable server.
                                        using(var bad=PrivateClient("m1."+new String('0',64)+"."+secret,131072)) {
                                            try {
                                                await bad.GetAsync("https://127.0.0.1:8789/jobs/latest");
                                                break;
                                            } catch(System.Net.WebException error) {
                                                if(error.Response!=null) break;
                                            } catch(HttpRequestException) { }
                                        }
                                        app.token.Text="m1."+pin+"."+secret;
                                        app.prompt.Text="حاسبة المساحة | الطول | العرض | x*y";
                                        await app.Run(false,false,false,false,null,true);
                                        if(app.choices.Items.Count!=1 || app.ready==null ||
                                           app.ready.delivery.project_sha256==null || !app.chat.Text.Contains("حاسبة المساحة")) break;
                                        await app.DownloadImages(app.ready);
                                        if(app.status.Text=="ZIP verified") exit=0;
                                    }
                                }
                            }
                        }
                        app.Close();
                        return;
                    }
                    if(app.chat.Text.Contains("☐ خبز") && app.chat.Text.Contains("☐ حليب") && app.Read().id=="12345678-1234-1234-1234-123456789abc") {
                        app.choices.SelectedIndex=1;
                        app.prompt.Text="ماذا في القائمة؟";
                        await app.Run(false,false,true);
                        if(app.follow.Enabled && app.Read().parent=="12345678-1234-1234-1234-123456789abb"
                            && app.chat.Text.Contains("غير متصل")) exit=0;
                    }
                    app.Close();
                };
                Application.Run(app);
                return exit;
            }
#endif
            if(args.Contains("--smoke")) {
                if(!VerifyPolling()) return 34;
                using(var sample=new MemoryStream(InvoiceZip("متجر الورد")))
                using(var zip=new ZipArchive(sample,ZipArchiveMode.Read))
                using(var reader=new StreamReader(zip.GetEntry("index.html").Open(),Encoding.UTF8)) {
                    string page=reader.ReadToEnd();
                    if(zip.Entries.Count!=3 || !page.Contains("<h1>متجر الورد</h1>") || !page.Contains("WebAssembly.instantiate")) return 32;
                }
                try { InvoiceZip("<script>"); return 33; } catch(ArgumentException) {}
                foreach(int length in new[]{-2,-1,0,1,2,3,4}) {
                    bool valid=length==-1 || length==2;
                    try {
                        using(var stream=new MemoryStream(new byte[]{7,8})) {
                            var bytes=ReadLimited(stream,length,3,System.Threading.CancellationToken.None).GetAwaiter().GetResult();
                            if(!valid || bytes.Length!=2 || bytes[1]!=8) return 12;
                        }
                    } catch(IOException) { if(valid) return 12; }
                }
                if(PublicBody("a\"b")!=@"{""messages"":[{""role"":""user"",""content"":""a\""b""}]}") return 9;
                var repos=app.RenderWiki(@"{""items"": [{""id"": 1, ""full_name"": ""demo/tool"", ""language"": ""C++"", ""pushed_at"": ""2025-01-02T05:30:00Z"", ""license"": {""spdx_id"": ""MIT""}, ""html_url"": ""https://invalid.example/"", ""description"": ""=1+1""}, {""id"": 2, ""full_name"": ""bad/..""}, {""id"": 3, ""full_name"": ""demo/other"", ""license"": null}, {""id"": 4, ""full_name"": ""demo/hidden"", ""private"": true}, {""id"": 5, ""full_name"": ""demo/old"", ""archived"": true}]}",true);
                if(!repos.Contains("https://github.com/demo/tool") || !app.csv.Contains("MIT") || !app.csv.Contains("C++") || !app.csv.Contains("2025-01-02") || !app.csv.Contains("'=1+1")
                    || !repos.Contains("غير محدد") || repos.Contains("invalid.example") || repos.Contains("bad/")
                    || repos.Contains("demo/old") || repos.Contains("demo/hidden") || GithubUrl("a&x").Contains("&x")) return 4;
                var wiki=app.RenderWiki(@"{""pages"":[{""id"":42,""title"":""عمان"",""description"":""مدينة""}]}");
                if(app.csv!="العنوان,الوصف,المصدر\r\n\"عمان\",\"مدينة\",\"https://ar.wikipedia.org/?curid=42\"\r\n"
                    || Cell("\t\u200f=1+2")!="\"'=1+2\"" || Cell("أ,\"ب\"\nج")!="\"أ,\"\"ب\"\" ج\"") return 3;
                if(!wiki.Contains("عمان") || !wiki.Contains("https://ar.wikipedia.org/?curid=42")
                    || WikiUrl("a&x").Contains("&x") || !app.RenderWiki(@"{""pages"":[]}").Contains("لم نجد")) return 2;
                app.prompt.Text="خبز، حليب";
                app.Visible=true;
                app.demo.PerformClick();
                return app.chat.Text.Replace("\r","")=="☐ خبز\n☐ حليب" ? 0 : 1;
            }
            Application.Run(app);
        }
        return 0;
    }
    static bool VerifyPolling() {
        if(RestaurantDraft(new[]{"دار الياسمين","مشاوي","احجز الآن"})!="فيديو إعلاني لمطعم | دار الياسمين | مشاوي | احجز الآن"
            || RestaurantDraft(new[]{"مطعم","","احجز"})!=null || RestaurantDraft(new[]{"مطعم","عرض | زائد","احجز"})!=null) return false;
        var partialJob=new Job { prompt="sea",image_state="failed",resume_ticket=new string('a',32) };
        if(!partialJob.CanResume()) return false;
        partialJob.image_state="waiting";
        if(partialJob.CanResume()) return false;
        partialJob.image_state="failed";
        partialJob.resume_ticket="bad";
        if(partialJob.CanResume()) return false;
        var parser = new JavaScriptSerializer();
        foreach(string state in new[]{"queued","waiting"}) {
            var preferred = parser.Deserialize<Job>("{\"prompt\":\"p\",\"result\":null,\"image_state\":\""+state+"\",\"poll_after_seconds\":7,\"image_progress\":{\"retry_after\":46}}");
            if(Polling.DelayMillis(preferred) != 7000) return false;
            var fallback = parser.Deserialize<Job>("{\"prompt\":\"p\",\"result\":null,\"image_state\":\""+state+"\",\"image_progress\":{\"retry_after\":12}}");
            if(Polling.DelayMillis(fallback) != 12000) return false;
            var capped = parser.Deserialize<Job>("{\"prompt\":\"p\",\"result\":null,\"image_state\":\""+state+"\",\"image_progress\":{\"retry_after\":3600}}");
            if(Polling.DelayMillis(capped) != 15000) return false;
        }
        foreach(string state in new[]{"packaging","offline","running"}) {
            var nonRetry = parser.Deserialize<Job>("{\"prompt\":\"p\",\"result\":null,\"image_state\":\""+state+"\",\"image_progress\":{\"retry_after\":46}}");
            if(Polling.DelayMillis(nonRetry) != 2000) return false;
        }
        var running = parser.Deserialize<Job>("{\"prompt\":\"p\",\"result\":null,\"image_state\":\"running\",\"poll_after_seconds\":15,\"image_progress\":{\"retry_after\":46}}");
        if(!Polling.IsImageJob(running) || Polling.DelayMillis(running) != 2000) return false;
        var text = parser.Deserialize<Job>("{\"prompt\":\"p\",\"result\":null,\"poll_after_seconds\":15,\"progress_text\":\"الانتظار 90 ثانية على الأقل\"}");
        if(Polling.IsImageJob(text) || Polling.DelayMillis(text) != 2000) return false;
        var translated = parser.Deserialize<Job>("{\"prompt\":\"p\",\"result\":null,\"image_state\":\"waiting\",\"progress_text\":\"مهلة حدّ الطلبات • الانتظار 90 ثانية على الأقل\"}");
        if(Polling.DelayMillis(translated) != 2000) return false;
        if(Polling.DelayMillis(null) != 2000) return false;
        if(Polling.DelayMillis("waiting", 0, 0) != 2000) return false;
        if(Polling.DelayMillis("waiting", -5, -10) != 2000) return false;
        if(Polling.DelayMillis("waiting", 1, 1) != 2000) return false;
        if(Polling.DelayMillis("waiting", 2, 2) != 2000) return false;
        if(Polling.DelayMillis("waiting", 3, null) != 3000) return false;
        if(Polling.DelayMillis("waiting", 15, null) != 15000) return false;
        if(Polling.DelayMillis("waiting", 16, null) != 15000) return false;
        if(Polling.DelayMillis("waiting", int.MaxValue, null) != 15000) return false;
        if(Polling.DelayMillis("waiting", long.MaxValue, null) != 15000) return false;
        if(Polling.DelayMillis("waiting", long.MinValue, null) != 2000) return false;
        if(Polling.DelayMillis("waiting", ulong.MaxValue, null) != 15000) return false;
        if(Polling.DelayMillis("waiting", 12.5m, null) != 2000) return false;
        if(Polling.DelayMillis("waiting", 15.0m, null) != 2000) return false;
        object[] malformed = new object[]{null, "", "10", "abc", true, false, 12.5, 15.0, new object[0], new System.Collections.Generic.Dictionary<string,object>()};
        foreach(object bad in malformed) {
            if(Polling.DelayMillis("waiting", bad, bad) != 2000) return false;
            if(Polling.DelayMillis("waiting", bad, 9) != 9000) return false;
        }
        var badProgress = parser.Deserialize<Job>("{\"prompt\":\"p\",\"result\":null,\"image_state\":\"waiting\",\"image_progress\":\"not-an-object\"}");
        if(Polling.DelayMillis(badProgress) != 2000) return false;
        var badPollJson = parser.Deserialize<Job>("{\"prompt\":\"p\",\"result\":null,\"image_state\":\"waiting\",\"poll_after_seconds\":\"10\",\"image_progress\":{\"retry_after\":9}}");
        if(Polling.DelayMillis(badPollJson) != 9000) return false;
        var hugeDec = parser.Deserialize<Job>("{\"prompt\":\"p\",\"result\":null,\"image_state\":\"waiting\",\"poll_after_seconds\":999999999999999999999999}");
        if(Polling.DelayMillis(hugeDec) != 15000) return false;
        var hugeDouble = parser.Deserialize<Job>("{\"prompt\":\"p\",\"result\":null,\"image_state\":\"waiting\",\"poll_after_seconds\":99999999999999999999999999999999999999}");
        int hugeDoubleDelay = Polling.DelayMillis(hugeDouble);
        if(hugeDoubleDelay != 2000 && hugeDoubleDelay != 15000) return false;
        long elapsed = 0;
        int count = 0;
        while(true) {
            int delay = Polling.NextDelayMillis(true, count, elapsed, 15000);
            if(delay < 0) break;
            if(delay < 1 || delay > 15000) return false;
            elapsed += delay;
            count++;
            if(elapsed > Polling.ImageMaxWaitMs || count > Polling.ImageMaxPolls) return false;
        }
        if(elapsed != Polling.ImageMaxWaitMs || count != 54) return false;
        if(Polling.NextDelayMillis(true, 10, 795000, 15000) != 5000) return false;
        if(Polling.NextDelayMillis(true, 10, 800000, 15000) != -1) return false;
        if(Polling.NextDelayMillis(true, 400, 1000, 15000) != -1) return false;
        if(Polling.NextDelayMillis(false, 99, 198000, 2000) != 2000) return false;
        if(Polling.NextDelayMillis(false, 100, 1000, 2000) != -1) return false;
        if(Polling.NextDelayMillis(false, 5, 200000, 2000) != -1) return false;
        if(Polling.NextDelayMillis(true, 0, -500, 500) != 2000) return false;
        if(Polling.NextDelayMillis(true, 0, 0, 99999) != 15000) return false;
        return true;
    }
}
