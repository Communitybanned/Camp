package camp.skins;

import java.lang.reflect.Field;
import java.nio.file.*;
import java.util.*;
import com.mojang.authlib.minecraft.MinecraftProfileTexture.Type;
import com.mojang.blaze3d.platform.NativeImage;
import net.minecraft.client.Minecraft;
import net.minecraft.client.multiplayer.PlayerInfo;
import net.minecraft.client.renderer.texture.DynamicTexture;
import net.minecraft.network.Connection;
import net.minecraft.resources.ResourceLocation;
import net.minecraftforge.client.event.ClientPlayerNetworkEvent;
import net.minecraftforge.common.MinecraftForge;
import net.minecraftforge.event.TickEvent;
import net.minecraftforge.network.NetworkDirection;

final class ClientSide {
    private record Entry(ResourceLocation texture,String model){}
    private static final Map<UUID,Entry> skins=new HashMap<>();
    private static Field textures,model;
    private static Connection session;
    static void init(){
        try{
            textures=PlayerInfo.class.getDeclaredField("f_105299_");
            model=PlayerInfo.class.getDeclaredField("f_105303_");
            textures.setAccessible(true);
            model.setAccessible(true);
        }catch(ReflectiveOperationException e){e.printStackTrace();return;}
        MinecraftForge.EVENT_BUS.addListener(ClientSide::login);
        MinecraftForge.EVENT_BUS.addListener(ClientSide::logout);
        MinecraftForge.EVENT_BUS.addListener(ClientSide::tick);
    }
    static void login(ClientPlayerNetworkEvent.LoggingIn event){
        var c=event.getConnection();
        if(c==null || !CampSkins.NET.isRemotePresent(c))return;
        session=c;
        byte[] raw=new byte[0];
        try{
            Path path=Path.of(".camp-skin");
            if(Files.isRegularFile(path) && Files.size(path)==CampSkins.SIZE)
                raw=Files.readAllBytes(path);
        }catch(java.io.IOException e){e.printStackTrace();}
        CampSkins.NET.sendTo(new CampSkins.Upload(raw),c,NetworkDirection.PLAY_TO_SERVER);
    }
    static void show(Connection c,CampSkins.Skin msg){
        if(c!=session || (skins.size()>=128 && !skins.containsKey(msg.id())))return;
        var id=new ResourceLocation("campskins","skin/"+msg.id());
        byte[] b=msg.data();
        var img=new NativeImage(64,64,false);
        for(int i=0;i<4096;i++){
            int p=i*4+1;
            int color=(b[p+3]<<24)|((b[p]&255)<<16)|((b[p+1]&255)<<8)|(b[p+2]&255);
            img.m_84988_(i%64,i/64,color);
        }
        Minecraft.m_91087_().m_91097_().m_118495_(id,new DynamicTexture(img));
        skins.put(msg.id(),new Entry(id,b[0]==1?"slim":"default"));
    }
    @SuppressWarnings("unchecked")
    static void tick(TickEvent.ClientTickEvent e){
        if(e.phase!=TickEvent.Phase.END || session==null || skins.isEmpty())return;
        var connection=Minecraft.m_91087_().m_91403_();
        if(connection==null || connection.m_104910_()!=session)return;
        // The asynchronous skin loader may finish after a Camp packet arrives.
        for(var item:skins.entrySet()){
            PlayerInfo info=connection.m_104949_(item.getKey());
            if(info==null)continue;
            try{
                var map=(Map<Type,ResourceLocation>)textures.get(info);
                Entry skin=item.getValue();
                if(!skin.texture.equals(map.get(Type.SKIN)))map.put(Type.SKIN,skin.texture);
                if(!skin.model.equals(model.get(info)))model.set(info,skin.model);
            }catch(IllegalAccessException ex){session=null;ex.printStackTrace();return;}
        }
    }
    static void logout(ClientPlayerNetworkEvent.LoggingOut event){
        session=null;
        for(var entry:skins.values())Minecraft.m_91087_().m_91097_().m_118513_(entry.texture);
        skins.clear();
    }
}
