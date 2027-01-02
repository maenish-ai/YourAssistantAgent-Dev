using System;
using System.IO;
using System.Linq;
class Exchange {
    static void Main(){
        if(LocalTransfer.Allowed("a","b",true,true)||LocalTransfer.Allowed("a","a",false,true)||
           LocalTransfer.Allowed("a","a",true,false)||!LocalTransfer.Allowed("a","a",true,true))throw new Exception();
        using(var actions=File.OpenRead("actions.frame")){
            for(int id=1;id<=4;id++){
                var request=LocalTransfer.ReadAction(actions);
                if(request.Item1!=id||request.Item2!=(id==4?"مسودة ١٢٣":""))throw new Exception();
            }
            if(actions.ReadByte()!=-1)throw new Exception();
        }
        foreach(byte[] bad in new byte[][]{
            new byte[]{0,0,0},new byte[]{5,0,0},new byte[]{1,0,1,65},new byte[]{4,0,0},
            new byte[]{4,0,2,65},new byte[]{4,0,1,10},new byte[]{4,0,1,255},
            new byte[]{4,0,3,226,128,174},new byte[]{4,255,255},new byte[]{82,0,0},new byte[]{83,0,0}
        }){
            try{LocalTransfer.ReadAction(new MemoryStream(bad));throw new Exception();}
            catch(IOException){}catch(System.Text.DecoderFallbackException){}
        }
        byte[] data=new byte[LocalTransfer.Max];
        for(int i=0;i<data.Length;i++)data[i]=(byte)(i%251);
        using(var input=File.OpenRead("java.frame")){
            var file=LocalTransfer.Receive(input);
            if(file.Type!=2||!file.Data.SequenceEqual(data))throw new Exception();
        }
        using(var output=File.Create("win.frame"))
            LocalTransfer.Send(output,new LocalTransfer.FileData(3,data));
        using(var buffer=new MemoryStream()){
            LocalTransfer.Send(buffer,new LocalTransfer.FileData(1,new byte[]{42}));
            for(int i=0;i<buffer.Length;i++){
                var bytes=buffer.ToArray();
                bytes[i]^=255;
                try{LocalTransfer.Receive(new MemoryStream(bytes));throw new Exception();}
                catch(IOException){}
                try{LocalTransfer.Receive(new MemoryStream(buffer.ToArray(),0,i));throw new Exception();}
                catch(IOException){}
            }
        }
    }
}
