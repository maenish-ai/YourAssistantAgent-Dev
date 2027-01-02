package ai.maenish.device;
import java.io.*;
import java.util.Arrays;

public class Exchange {
    public static void main(String[] args)throws Exception{
        if(LocalTransfer.allowed("a","b",true,true)||LocalTransfer.allowed("a","a",false,true)
            ||LocalTransfer.allowed("a","a",true,false)||!LocalTransfer.allowed("a","a",true,true))throw new AssertionError();
        byte[] data=new byte[LocalTransfer.MAX];
        for(int i=0;i<data.length;i++)data[i]=(byte)(i%251);
        if(args.length==0){
            try(OutputStream out=new FileOutputStream("java.frame")){
                LocalTransfer.send(out,new LocalTransfer.FileData(2,data));
            }
        }else{
            try(InputStream in=new FileInputStream("win.frame")){
                LocalTransfer.FileData file=LocalTransfer.receive(in);
                if(file.type!=3||!Arrays.equals(file.data,data))throw new AssertionError();
            }
        }
        ByteArrayOutputStream out=new ByteArrayOutputStream();
        LocalTransfer.send(out,new LocalTransfer.FileData(1,new byte[]{42}));
        for(int i=0;i<out.size();i++){
            byte[] bytes=out.toByteArray();
            bytes[i]^=(byte)0xff;
            try{LocalTransfer.receive(new ByteArrayInputStream(bytes));throw new AssertionError();}
            catch(IOException expected){}
            try{LocalTransfer.receive(new ByteArrayInputStream(out.toByteArray(),0,i));throw new AssertionError();}
            catch(IOException expected){}
        }
    }
}
