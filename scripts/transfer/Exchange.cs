using System;
using System.IO;
using System.Linq;
class Exchange {
    static void Main(){
        if(LocalTransfer.Allowed("a","b",true,true)||LocalTransfer.Allowed("a","a",false,true)||
           LocalTransfer.Allowed("a","a",true,false)||!LocalTransfer.Allowed("a","a",true,true))throw new Exception();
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
