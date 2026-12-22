using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
namespace NaturalAnimalBehavior;
public sealed class BiteHoldBehavior : EntityBehavior {
 readonly Dictionary<long,Entity> holders=new();
 readonly Dictionary<long,(long Until,Action Hit)> expected=new();
 public BiteHoldBehavior(Entity entity):base(entity){}
 public override string PropertyName()=>"nabBiteHold";
 static double Volume(Entity e)=>e.CollisionBox.XSize*e.CollisionBox.YSize*e.CollisionBox.ZSize;
 public static double Ratio(Entity attacker,Entity target)=>Volume(target)/Math.Max(.0001,Volume(attacker));
 public void ExpectBite(Entity attacker,Action hit)=>expected[attacker.EntityId]=(entity.World.ElapsedMilliseconds+5000,hit);
 public void Hold(Entity attacker){holders[attacker.EntityId]=attacker;entity.Stats.Set("walkspeed","nabhold",-1f);}
 public bool HeldBy(Entity attacker)=>holders.ContainsKey(attacker.EntityId);
 public void Release(Entity attacker){holders.Remove(attacker.EntityId);expected.Remove(attacker.EntityId);if(holders.Count==0)entity.Stats.Remove("walkspeed","nabhold");}
 public override void OnEntityReceiveDamage(DamageSource source,ref float damage){
 if(damage<=0||(source.CauseEntity??source.SourceEntity) is not {} attacker)return;
 if(expected.Remove(attacker.EntityId,out var pending)&&pending.Until>=entity.World.ElapsedMilliseconds)pending.Hit();
 }
 public override void OnGameTick(float dt){
 foreach(var h in holders.Values.ToArray())if(!entity.Alive||!h.Alive||h.State!=EnumEntityState.Active||h.Pos.Dimension!=entity.Pos.Dimension||h.Pos.XYZ.DistanceTo(entity.Pos.XYZ)>2.5)Release(h);
 foreach(var id in expected.Where(x=>x.Value.Until<entity.World.ElapsedMilliseconds).Select(x=>x.Key).ToArray())expected.Remove(id);
 if(holders.Count>0){entity.Pos.Motion.X=entity.Pos.Motion.Z=0;}
 }
 public override void OnEntityDespawn(EntityDespawnData reason){holders.Clear();expected.Clear();entity.Stats.Remove("walkspeed","nabhold");base.OnEntityDespawn(reason);}
}
