using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
namespace NaturalAnimalBehavior;
public sealed class WolfStateBehavior : EntityBehavior {
 readonly SpeciesProfile profile;
 readonly AnimalState state=new();
 readonly WolfPerception perception;
 NativeAiGate? gate;
 readonly WolfHome home;
 public WolfHunt Hunt {get;}
 public float Hunger=>state.Hunger;
 public void IncreaseHunger(){state.UpdateHunger(profile,entity.World.Calendar.TotalHours);state.Hunger=Math.Clamp(state.Hunger+.1f,0,1);Save();}
 public void Feed(float amount){state.Feed(amount);entity.WatchedAttributes.SetDouble("lastMealEatenTotalHours",entity.World.Calendar.TotalHours);Save();}
 float elapsed;
 public const string Key="nabState";
 public WolfStateBehavior(Entity entity,SpeciesProfile profile,Familiarity familiarity):base(entity){this.profile=profile;perception=new WolfPerception(profile,familiarity);home=new WolfHome(entity,profile,state);Hunt=new WolfHunt(entity,state,profile);}
 public override string PropertyName()=>Key;
 public void Restore(){
 var t=entity.WatchedAttributes.GetTreeAttribute(Key);
 state.EntityId=entity.EntityId;
 if(t!=null){
 state.Hunger=t.GetFloat("hunger");
 state.HomeX=t.GetDouble("homeX");state.HomeY=t.GetDouble("homeY");state.HomeZ=t.GetDouble("homeZ");
 state.HasTerritory=t.GetBool("hasTerritory");
 state.LastUpdateHours=t.GetDouble("lastHours",entity.World.Calendar.TotalHours);
 state.HasShelter=t.GetBool("hasShelter");
 state.ShelterX=t.GetDouble("shelterX");state.ShelterY=t.GetDouble("shelterY");state.ShelterZ=t.GetDouble("shelterZ");
 }else{
 state.HomeX=entity.Pos.X;state.HomeY=entity.Pos.Y;state.HomeZ=entity.Pos.Z;
 state.HasTerritory=false;
 }
 state.HasTerritory=state.HasShelter;
 if(t!=null)home.Restore(t);
 Save();
 }
 void Save(){
 if(!entity.Alive)return;
 state.UpdateHunger(profile,entity.World.Calendar.TotalHours);
 var health=entity.WatchedAttributes.GetTreeAttribute("health");
 state.Health=Math.Clamp((health?.GetFloat("currenthealth")??1)/Math.Max(.01f,health?.GetFloat("maxhealth")??1),0,1);
 state.GroupId=(entity as EntityAgent)?.HerdId??0;
 var t=entity.WatchedAttributes.GetTreeAttribute(Key);
 if(t==null){t=new TreeAttribute();entity.WatchedAttributes[Key]=t;}
 home.Save(t);t.SetString("huntStatus",Hunt.Status);
 t.SetFloat("hunger",state.Hunger);
 t.SetDouble("lastHours",state.LastUpdateHours??0);
 t.SetLong("groupId",state.GroupId);
 t.SetDouble("homeX",state.HomeX);t.SetDouble("homeY",state.HomeY);t.SetDouble("homeZ",state.HomeZ);
 t.SetBool("hasTerritory",state.HasTerritory);
 t.SetBool("hasShelter",state.HasShelter);
 t.SetDouble("shelterX",state.ShelterX);t.SetDouble("shelterY",state.ShelterY);t.SetDouble("shelterZ",state.ShelterZ);
 t.SetFloat("territoryRadius",profile.TerritoryRadius);t.SetFloat("homeRangeRadius",profile.HomeRangeRadius);
 t.SetFloat("vision",profile.VisionRange);t.SetFloat("hearing",profile.HearingRange);t.SetFloat("smell",profile.SmellRange);t.SetFloat("fov",profile.FieldOfView);
 entity.WatchedAttributes.MarkPathDirty(Key);
 }
 public override void OnGameTick(float dt){
 if(gate==null && entity.GetBehavior<Vintagestory.GameContent.EntityBehaviorTaskAI>() is { } ai)gate=new NativeAiGate(entity,ai,perception,profile,state,home,Hunt);
 gate?.Tick(dt);elapsed+=dt;if(elapsed>=1){elapsed=0;if(entity.Alive&&entity.State==EnumEntityState.Active){Hunt.Update(perception,perception.Selected.Id==0||perception.SelectedMotivation==Motivation.Play);home.Update(perception.Selected.Id==0&&Hunt.Target==null);}Save();if(entity.Alive && entity.WatchedAttributes.GetTreeAttribute(Key) is ITreeAttribute t){perception.Update(entity,t,state);entity.WatchedAttributes.MarkPathDirty(Key);}}}
 public override void OnEntityDespawn(EntityDespawnData reason){gate?.Dispose();gate=null;base.OnEntityDespawn(reason);}
 public override void OnEntityReceiveDamage(DamageSource source,ref float damage){
 if(damage<=0)return;
 var attacker=source.CauseEntity;
 var t=entity.WatchedAttributes.GetTreeAttribute(Key);
 if(attacker==null||attacker==entity||t==null)return;
 t.SetLong("lastAggressor",attacker.EntityId);
 t.SetDouble("lastAggressionHours",entity.World.Calendar.TotalHours);
 entity.WatchedAttributes.MarkPathDirty(Key);
 }
}
