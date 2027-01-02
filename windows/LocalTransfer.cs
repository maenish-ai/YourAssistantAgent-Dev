using System.Windows.Forms;
using InTheHand.Net.Sockets;
using System.Threading.Tasks;
using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Security.Cryptography;

// Only use inside authenticated, encrypted RFCOMM. The digest checks file integrity.
internal static class LocalTransfer {
    internal static readonly Guid Service=new Guid("5f60bd42-0d86-4ed2-b78a-1ff0a286c6a3");
    internal const int Max=8*1024*1024;
    const int Magic=0x59414132;
    internal static readonly string[] Types={"bin","txt","zip","png","mp4"};
    internal sealed class FileData {
        internal readonly int Type;
        internal readonly byte[] Data;
        internal FileData(int type,byte[] data){Type=type;Data=data;}
    }
    internal static bool Allowed(string expected,string actual,bool bonded,bool active){
        return active&&bonded&&!String.IsNullOrEmpty(expected)&&expected==actual;
    }
    internal static void Send(Stream stream,FileData file){
        if(file.Type<0||file.Type>=Types.Length||file.Data.Length<1||file.Data.Length>Max)throw new IOException();
        byte[] magic=BitConverter.GetBytes(IPAddress.HostToNetworkOrder(Magic));
        byte[] size=BitConverter.GetBytes(IPAddress.HostToNetworkOrder(file.Data.Length));
        stream.Write(magic,0,4);
        stream.WriteByte((byte)file.Type);
        stream.Write(size,0,4);
        using(var sha=SHA256.Create())stream.Write(sha.ComputeHash(file.Data),0,32);
        stream.Write(file.Data,0,file.Data.Length);
        stream.Flush();
    }
    internal static readonly string[] Actions={"فتح الحاسبة","فتح GitHub في المتصفح","اختيار ملف TXT على الكمبيوتر","إدخال مسودة في المساعد"};
    internal static Tuple<int,string> ReadAction(Stream stream){
        int id=stream.ReadByte(),hi=stream.ReadByte(),lo=stream.ReadByte();
        if(id<1||id>Actions.Length||hi<0||lo<0)throw new IOException();
        int count=hi*256+lo;
        if(id==4?(count<1||count>1200):count!=0)throw new IOException();
        string draft=new System.Text.UTF8Encoding(false,true).GetString(Read(stream,count));
        if(id==4&&(String.IsNullOrWhiteSpace(draft)||draft.Length>300||
            System.Text.RegularExpressions.Regex.IsMatch(draft,@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]")))throw new IOException();
        return Tuple.Create(id,draft);
    }
    static byte[] Read(Stream stream,int count){
        byte[] data=new byte[count];
        int pos=0;
        while(pos<count){
            int n=stream.Read(data,pos,count-pos);
            if(n<=0)throw new EndOfStreamException();
            pos+=n;
        }
        return data;
    }
    internal static FileData Receive(Stream stream){
        if(IPAddress.NetworkToHostOrder(BitConverter.ToInt32(Read(stream,4),0))!=Magic)throw new IOException();
        int type=stream.ReadByte();
        int size=IPAddress.NetworkToHostOrder(BitConverter.ToInt32(Read(stream,4),0));
        if(type<0||type>=Types.Length||size<1||size>Max)throw new IOException();
        byte[] expected=Read(stream,32),data=Read(stream,size);
        using(var sha=SHA256.Create())if(!sha.ComputeHash(data).SequenceEqual(expected))throw new IOException();
        return new FileData(type,data);
    }
}

partial class Device {
    LocalTransfer.FileData PickTransfer(Form parent){
        using(var picker=new OpenFileDialog{CheckFileExists=true,Multiselect=false}){
            if(picker.ShowDialog(parent)!=DialogResult.OK)return null;
            int kind=Array.IndexOf(LocalTransfer.Types,Path.GetExtension(picker.FileName).TrimStart('.').ToLowerInvariant());
            using(var file=File.OpenRead(picker.FileName)){
                if(file.Length<1||file.Length>LocalTransfer.Max)throw new IOException();
                using(var reader=new BinaryReader(file)){
                    byte[] bytes=reader.ReadBytes((int)file.Length);
                    if(bytes.Length!=file.Length)throw new IOException();
                    return new LocalTransfer.FileData(Math.Max(0,kind),bytes);
                }
            }
        }
    }
    readonly System.Collections.Generic.Queue<string> sessionLog=new System.Collections.Generic.Queue<string>();
    void RecordSession(string action){
        if(sessionLog.Count>=50)sessionLog.Dequeue();
        sessionLog.Enqueue(DateTime.Now.ToString("HH:mm:ss")+"  "+action);
    }
    void ReviewAction(Tuple<int,string> request){
        string title=LocalTransfer.Actions[request.Item1-1];
        string detail=request.Item1==4?"\r\nاستبدال حقل الإدخال فقط دون تنفيذ\r\n"+request.Item2:"";
        if(MessageBox.Show(this,title+detail,"طلب من الهاتف • انتهى الاتصال",MessageBoxButtons.OKCancel,
           MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK){
            RecordSession("رفض الإجراء");output.Text="رُفض الطلب";return;
        }
        RecordSession("موافقة • "+title);
        switch(request.Item1){
            case 1:System.Diagnostics.Process.Start(Path.Combine(Environment.SystemDirectory,"calc.exe"));break;
            case 2:System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://github.com/"){UseShellExecute=true});break;
            case 3:ImportNotes();break;
            case 4:prompt.Text=request.Item2;prompt.Focus();break;
            default:throw new InvalidDataException();
        }
    }
    LocalTransfer.FileData PreviewAssistant(Form parent){
        if(Width>2400||Height>1800){MessageBox.Show(parent,"صغّر نافذة المساعد ثم أعد المحاولة");return null;}
        using(var image=new System.Drawing.Bitmap(Width,Height))
        using(var buffer=new MemoryStream())
        using(var preview=new Form{Text="راجع كل النص الظاهر قبل المشاركة",Width=760,Height=660,
                RightToLeft=RightToLeft.Yes,StartPosition=FormStartPosition.CenterParent}){
            DrawToBitmap(image,new System.Drawing.Rectangle(0,0,Width,Height));
            var cancel=new Button{Text="إلغاء",Dock=DockStyle.Bottom,Height=42,DialogResult=DialogResult.Cancel};
            preview.Controls.Add(new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,Image=image});
            preview.Controls.Add(new Button{Text="متابعة مشاركة هذه اللقطة فقط",Dock=DockStyle.Bottom,Height=42,DialogResult=DialogResult.OK});
            preview.Controls.Add(cancel);preview.CancelButton=cancel;
            if(preview.ShowDialog(parent)!=DialogResult.OK)return null;
            image.Save(buffer,System.Drawing.Imaging.ImageFormat.Png);
            if(buffer.Length>LocalTransfer.Max)throw new IOException();
            return new LocalTransfer.FileData(3,buffer.ToArray());
        }
    }
    void TransferDialog(){
        try{
            BluetoothDeviceInfo[] peers;
            using(var scan=new BluetoothClient())peers=scan.PairedDevices.Where(p=>p.Authenticated).ToArray();
            if(peers.Length==0){output.Text="اقرن الهاتف من إعدادات بلوتوث أولاً";return;}
            using(var dialog=new Form{Text="بلوتوث • ملف أو طلب واحد",Width=500,Height=460,
                    RightToLeft=RightToLeft.Yes,StartPosition=FormStartPosition.CenterParent}){
                var info=new Label{Text="اختر جهازك المقترن. ابدأ من الهاتف أولاً واختر الاتجاه المعاكس. تنتهي الجلسة خلال دقيقتين.",Dock=DockStyle.Fill,Font=Font};
                var list=new ComboBox{Dock=DockStyle.Bottom,DropDownStyle=ComboBoxStyle.DropDownList,Font=Font};
                foreach(var p in peers)list.Items.Add(p.DeviceAddress+" • "+p.DeviceName);
                var send=ActionButton("اختر ملفاً وأرسل",delegate{});
                var receive=ActionButton("استقبل ملفاً",delegate{});
                var share=ActionButton("معاينة ومشاركة لقطة نافذة المساعد",delegate{});
                var review=ActionButton("مراجعة طلب من الهاتف",delegate{});
                var stop=ActionButton("إيقاف وإغلاق",dialog.Close);
                foreach(var b in new[]{send,receive,share,review,stop}){b.Dock=DockStyle.Bottom;b.Height=46;}
                dialog.Controls.AddRange(new Control[]{info,list,send,receive,share,review,stop});
                Tuple<int,string> request=null;
                LocalTransfer.FileData incoming=null;
                BluetoothClient client=null;
                using(var timer=new Timer{Interval=120000}){
                    timer.Tick+=delegate{dialog.Close();};
                    dialog.FormClosing+=delegate{
                        timer.Stop();
                        if(client!=null){try{client.Close();}catch(Exception){}}
                    };
                    EventHandler run=async delegate(object sender,EventArgs args){
                        if(list.SelectedIndex<0){info.Text="اختر الجهاز أولاً";return;}
                        var peer=peers[list.SelectedIndex];
                        try{
                            bool reviewing=sender==review;
                            var outgoing=sender==send?PickTransfer(dialog):sender==share?PreviewAssistant(dialog):null;
                            if((sender==send||sender==share)&&outgoing==null)return;
                            if(MessageBox.Show(dialog,(reviewing?"مراجعة طلب واحد من ":outgoing==null?"استقبال ملف من ":"إرسال الملف إلى ")+peer.DeviceAddress+"؟",
                                "تأكيد الجهاز",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
                            share.Enabled=review.Enabled=send.Enabled=receive.Enabled=list.Enabled=false;
                            RecordSession(reviewing?"بدء استقبال طلب":sender==share?"مشاركة لقطة المساعد":"بدء نقل ملف");
                            info.Text="جلسة نقل نشطة مع "+peer.DeviceAddress;
                            client=new BluetoothClient();
                            timer.Start();
                            var result=await Task.Run(delegate{
                                client.Authenticate=true;
                                client.Encrypt=true;
                                string expected=peer.DeviceAddress.ToString();
                                if(!client.PairedDevices.ToArray().Any(p=>LocalTransfer.Allowed(expected,p.DeviceAddress.ToString(),p.Authenticated,true)))throw new IOException();
                                client.Connect(peer.DeviceAddress,LocalTransfer.Service);
                                if(!client.Authenticate||!client.Encrypt)throw new IOException();
                                using(var stream=client.GetStream()){
                                    if(reviewing){
                                        stream.WriteByte(66);stream.Flush();
                                        if(stream.ReadByte()!=65)throw new IOException();
                                        request=LocalTransfer.ReadAction(stream);
                                        stream.WriteByte(6);stream.Flush();
                                        return (LocalTransfer.FileData)null;
                                    }
                                    stream.WriteByte((byte)(outgoing==null?82:83));stream.Flush();
                                    if(stream.ReadByte()!=(outgoing==null?83:82))throw new IOException();
                                    if(outgoing!=null){
                                        LocalTransfer.Send(stream,outgoing);
                                        if(stream.ReadByte()!=6)throw new IOException();
                                        return (LocalTransfer.FileData)null;
                                    }
                                    var data=LocalTransfer.Receive(stream);
                                    stream.WriteByte(6);stream.Flush();
                                    return data;
                                }
                            });
                            if(dialog.IsDisposed||!dialog.Visible)return;
                            incoming=result;
                            dialog.DialogResult=DialogResult.OK;
                        }catch(Exception){
                            if(!dialog.IsDisposed&&dialog.Visible)dialog.DialogResult=DialogResult.Abort;
                        }
                    };
                    send.Click+=run;receive.Click+=run;review.Click+=run;share.Click+=run;
                    var outcome=dialog.ShowDialog(this);
                    if(outcome!=DialogResult.OK){RecordSession("إغلاق أو توقف");output.Text="توقف النقل. تحقق من الاقتران والاتجاه وحجم الملف.";return;}
                }
                RecordSession("انتهاء الاتصال");
                if(request!=null){ReviewAction(request);return;}
                if(incoming==null)output.Text="تحقق الجهاز الآخر من الملف. يبقى اختيار مكان الحفظ.";
                else if(!Save("received."+LocalTransfer.Types[incoming.Type],incoming.Data,true))output.Text="لم يُحفظ الملف المستلم";
            }
        }catch(Exception){output.Text="تعذّر استخدام بلوتوث. تحقق من المحول والاقتران.";}
    }
}
