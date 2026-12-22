using Vintagestory.API.Common;
using Vintagestory.API.Client;
using Vintagestory.API.Server;
using Vintagestory.API.Common.Entities;
namespace NaturalAnimalBehavior;
[ProtoBuf.ProtoContract]
public sealed class HungerRequest { [ProtoBuf.ProtoMember(1)] public long EntityId {get;set;} [ProtoBuf.ProtoMember(2)] public bool SetPack {get;set;} [ProtoBuf.ProtoMember(3)] public long PackId {get;set;} }
public sealed class NabModSystem : ModSystem {
 public SpeciesProfile Wolf {get;private set;}=new();
 Inspector? inspector;
 Familiarity? familiarity;
 public override void StartClientSide(ICoreClientAPI api) {
 api.Network.RegisterChannel("nab-debug").RegisterMessageType<HungerRequest>();
 Wolf=api.LoadModConfig<SpeciesProfile>("naturalanimalbehavior-wolf.json") ?? new SpeciesProfile();
 if(Wolf.SmellRange==64)Wolf.SmellRange=16;
 api.RegisterCommand("nab","Natural Animal Behavior inspector","inspect",(group,args)=>{
 if(args.PopWord()!="inspect")return;
 inspector ??= new Inspector(api,Wolf,id=>api.Network.GetChannel("nab-debug").SendPacket(new HungerRequest{EntityId=id}),(id,pack)=>api.Network.GetChannel("nab-debug").SendPacket(new HungerRequest{EntityId=id,SetPack=true,PackId=pack}));
 if(inspector.IsOpened())inspector.TryClose();else inspector.TryOpen(false);
 });
 }
 public override void Dispose(){inspector?.Dispose();base.Dispose();}
 public override void StartServerSide(ICoreServerAPI api) {
 api.Network.RegisterChannel("nab-debug").RegisterMessageType<HungerRequest>().SetMessageHandler<HungerRequest>((player,msg)=>{
 if(!player.HasPrivilege("controlserver"))return;
 var e=api.World.GetEntityById(msg.EntityId);
 if(e==null||!e.Alive||e.Pos.Dimension!=player.Entity.Pos.Dimension||e.Pos.XYZ.DistanceTo(player.Entity.Pos.XYZ)>256)return;
 var behavior=e.GetBehavior<WolfStateBehavior>();
 if(msg.SetPack){if(msg.PackId>=0)behavior?.SetPack(msg.PackId);}else behavior?.IncreaseHunger();
 });
 Wolf=api.LoadModConfig<SpeciesProfile>("naturalanimalbehavior-wolf.json") ?? new SpeciesProfile();
 if(Wolf.SmellRange==64)Wolf.SmellRange=16;
 api.StoreModConfig(Wolf,"naturalanimalbehavior-wolf.json");
 familiarity=new Familiarity(api);
 api.Event.OnEntityLoaded += AttachWolf;
 api.Event.OnEntitySpawn += AttachWolf;
 api.Event.OnEntitySpawn += e=>{if(e is not EntityAgent)NoiseBehavior.Emit(e);};
 api.Event.DidBreakBlock += (player,id,sel)=>NoiseBehavior.Emit(player.Entity);
 api.Logger.Notification("NAB 0.12.1 hunting loaded.");
 }
 void AttachWolf(Entity entity){
 if(entity is EntityAgent && entity.GetBehavior<NoiseBehavior>()==null)entity.AddBehavior(new NoiseBehavior(entity));
 if(entity.Code?.Path.StartsWith("wolf")!=true||entity.GetBehavior<WolfStateBehavior>()!=null)return;
 var behavior=new WolfStateBehavior(entity,Wolf,familiarity!);
 entity.AddBehavior(behavior);
 behavior.Restore();
 }
}