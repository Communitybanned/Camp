package camp.skins;

import java.util.*;
import java.util.function.Supplier;
import net.minecraft.network.Connection;
import net.minecraft.network.FriendlyByteBuf;
import net.minecraft.resources.ResourceLocation;
import net.minecraft.server.level.ServerPlayer;
import net.minecraftforge.api.distmarker.Dist;
import net.minecraftforge.common.MinecraftForge;
import net.minecraftforge.event.entity.player.PlayerEvent;
import net.minecraftforge.event.server.ServerStoppedEvent;
import net.minecraftforge.fml.common.Mod;
import net.minecraftforge.fml.loading.FMLEnvironment;
import net.minecraftforge.network.*;
import net.minecraftforge.network.simple.SimpleChannel;

@Mod("campskins")
public final class CampSkins {
    static final int SIZE = 1 + 64*64*4;
    static final SimpleChannel NET = NetworkRegistry.newSimpleChannel(
        new ResourceLocation("campskins","sync"), () -> "1",
        v -> "1".equals(v) || NetworkRegistry.ABSENT.version().equals(v) || NetworkRegistry.ACCEPTVANILLA.equals(v),
        v -> "1".equals(v) || NetworkRegistry.ABSENT.version().equals(v) || NetworkRegistry.ACCEPTVANILLA.equals(v));
    record Upload(byte[] data) {}
    record Skin(UUID id, byte[] data) {}
    private static final Map<Connection,Skin> online = new HashMap<>();

    public CampSkins() {
        NET.registerMessage(0,Upload.class,(p,b)->b.writeBytes(p.data),
            b->new Upload(read(b,true)), CampSkins::upload, Optional.of(NetworkDirection.PLAY_TO_SERVER));
        NET.registerMessage(1,Skin.class,(p,b)->{
            b.writeLong(p.id.getMostSignificantBits());
            b.writeLong(p.id.getLeastSignificantBits());
            b.writeBytes(p.data);
        }, b->new Skin(new UUID(b.readLong(),b.readLong()),read(b,false)),
        CampSkins::download,Optional.of(NetworkDirection.PLAY_TO_CLIENT));
        MinecraftForge.EVENT_BUS.addListener(CampSkins::logout);
        MinecraftForge.EVENT_BUS.addListener((ServerStoppedEvent e)->online.clear());
        if(FMLEnvironment.dist==Dist.CLIENT) ClientSide.init();
    }
    static byte[] read(FriendlyByteBuf b, boolean emptyAllowed) {
        if(emptyAllowed && !b.isReadable())return new byte[0];
        if(b.readableBytes()!=SIZE)throw new IllegalArgumentException("Invalid Camp skin size");
        byte[] raw=new byte[SIZE];
        b.readBytes(raw);
        if(raw[0]!=0 && raw[0]!=1)throw new IllegalArgumentException("Invalid model");
        return raw;
    }
    static void upload(Upload msg, Supplier<NetworkEvent.Context> source) {
        var ctx=source.get();
        ctx.setPacketHandled(true);
        ctx.enqueueWork(()->{
            var sender=ctx.getSender();
            Connection con=ctx.getNetworkManager();
            if(sender==null || !con.m_129536_() || online.containsKey(con))return;
            Skin skin=new Skin(sender.m_36316_().getId(),msg.data);
            for(Skin other:online.values())if(other.data.length>0)
                NET.sendTo(other,con,NetworkDirection.PLAY_TO_CLIENT);
            online.put(con,skin);
            if(skin.data.length>0)for(Connection target:online.keySet())
                NET.sendTo(skin,target,NetworkDirection.PLAY_TO_CLIENT);
        });
    }
    static void download(Skin msg,Supplier<NetworkEvent.Context> source) {
        var ctx=source.get();
        ctx.setPacketHandled(true);
        ctx.enqueueWork(()->ClientSide.show(ctx.getNetworkManager(),msg));
    }
    static void logout(PlayerEvent.PlayerLoggedOutEvent e){
        if(e.getEntity() instanceof ServerPlayer player)online.remove(player.f_8906_.f_9742_);
    }
}

