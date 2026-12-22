using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
namespace NaturalAnimalBehavior;
public sealed class NoiseBehavior:EntityBehavior {
 public const string Key="nabNoiseUntil";
 public NoiseBehavior(Entity entity):base(entity){}
 public override string PropertyName()=>"nabNoise";
 public static void Emit(Entity e){e.Attributes.SetDouble(Key,e.World.ElapsedMilliseconds+2500);}
 public static bool Active(Entity e)=>e.Attributes.GetDouble(Key)>e.World.ElapsedMilliseconds;
 public override void OnEntityReceiveDamage(DamageSource source,ref float damage){
 if(damage<=0)return;Emit(entity);if(source.CauseEntity is Entity attacker)Emit(attacker);
 }
 public override void DidAttack(DamageSource source,EntityAgent targetEntity,ref EnumHandling handled){Emit(entity);}
}
