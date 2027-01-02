package ai.maenish.device;

import java.io.*;
import java.security.*;
import java.util.UUID;

// Only use inside authenticated, encrypted RFCOMM. The digest checks file integrity.
final class LocalTransfer {
    static final UUID SERVICE=UUID.fromString("5f60bd42-0d86-4ed2-b78a-1ff0a286c6a3");
    static final int MAX=8*1024*1024;
    static final int MAGIC=0x59414132;
    static final String[] TYPES={"bin","txt","zip","png","mp4"};
    static final class FileData {
        final int type;
        final byte[] data;
        FileData(int type,byte[] data){this.type=type;this.data=data;}
    }
    static boolean allowed(String expected,String actual,boolean bonded,boolean active){
        return active&&bonded&&expected!=null&&!expected.isEmpty()&&expected.equals(actual);
    }
    static byte[] readLocal(InputStream in)throws IOException{
        if(in==null)throw new IOException();
        ByteArrayOutputStream bytes=new ByteArrayOutputStream();
        byte[] chunk=new byte[16384];
        for(int n;(n=in.read(chunk))!=-1;){
            if(n==0||bytes.size()+n>MAX)throw new IOException();
            bytes.write(chunk,0,n);
        }
        if(bytes.size()==0)throw new IOException();
        return bytes.toByteArray();
    }
    static void send(OutputStream stream,FileData file)throws Exception{
        if(file.type<0||file.type>=TYPES.length||file.data.length<1||file.data.length>MAX)throw new IOException();
        DataOutputStream out=new DataOutputStream(stream);
        out.writeInt(MAGIC);
        out.writeByte(file.type);
        out.writeInt(file.data.length);
        out.write(MessageDigest.getInstance("SHA-256").digest(file.data));
        out.write(file.data);
        out.flush();
    }
    static FileData receive(InputStream stream)throws Exception{
        DataInputStream in=new DataInputStream(stream);
        if(in.readInt()!=MAGIC)throw new IOException();
        int type=in.readUnsignedByte(),size=in.readInt();
        if(type>=TYPES.length||size<1||size>MAX)throw new IOException();
        byte[] expected=new byte[32],data=new byte[size];
        in.readFully(expected);
        in.readFully(data);
        if(!MessageDigest.isEqual(expected,MessageDigest.getInstance("SHA-256").digest(data)))throw new IOException();
        return new FileData(type,data);
    }
}
