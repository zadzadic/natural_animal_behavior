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
 readonly DecisionController controller=new();
 public WolfHunt Hunt {get;}
 public float Hunger=>state.Hunger;
 public void SetPack(long id){if(entity is EntityAgent agent){agent.HerdId=id;Save();}}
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
 home.Save(t);t.SetString("huntStatus",Hunt.Status);t.SetString("execution",gate?.Status??"Initializing");t.SetString("meleeDebug",gate?.DebugSummary??"Initializing");t.SetString("meleeEvents",gate?.DebugEvents??"");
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
 if(gate==null && entity.GetBehavior<Vintagestory.GameContent.EntityBehaviorTaskAI>() is { } ai)gate=new NativeAiGate(entity,ai,perception,profile,state,home,Hunt,controller);
 gate?.Tick(dt);if(entity.Alive&&entity.State==EnumEntityState.Active)controller.Advance(dt);elapsed+=dt;if(elapsed>=1){elapsed=0;Save();if(entity.Alive&&entity.State==EnumEntityState.Active&&entity.WatchedAttributes.GetTreeAttribute(Key) is ITreeAttribute t){perception.Update(entity,t,state);controller.Select(Options(),t,state.Hunger);Hunt.Update(perception,controller.Current.Goal,controller.Current.Target);home.Update(controller.Current.Goal==Goal.Explore);Save();}}}
 IEnumerable<Opportunity> Options(){
 if(state.Hunger>=1f){
 var nearest=perception.Encounters.Where(e=>e.Relationship==Relationship.PotentialPrey&&Hunt.CanJoin(e.TargetId)&&entity.World.GetEntityById(e.TargetId) is {Alive:true}).OrderBy(e=>e.Distance).FirstOrDefault();
 if(nearest!=null){yield return new(Goal.AcquireFood,nearest.TargetId,Response.Attack,2f,1,0,0);yield break;}
 }

 yield return new(Goal.Routine,0,Response.Ignore,.12f,1,.02f,0);
 if(home.Searching)yield return new(Goal.Explore,0,Response.Ignore,(state.HasShelter?.23f:.53f)*(1-state.Hunger)+.12f,1,.12f,0);
 if(Hunt.CanJoin(0))yield return new(Goal.SearchFood,0,Response.Ignore,.65f*state.Hunger*state.Hunger,1,.12f,0);
 foreach(var e in perception.Encounters){
 float proximity=Math.Clamp(1-e.Distance/32,0,1);
 float danger=e.Threat*proximity;
 float effort=.06f+e.Distance/180;
 if(e.Relationship==Relationship.PotentialPrey&&Hunt.CanJoin(e.TargetId)&&entity.World.GetEntityById(e.TargetId) is {} prey)
 yield return new(Goal.AcquireFood,e.TargetId,Response.Attack,state.Hunger*Hunt.Reward(prey)+Hunt.CooperationBenefit(e.TargetId),.85f,effort,Hunt.Risk(prey));
 if(e.Relationship!=Relationship.GroupMember){
 yield return new(Goal.Safety,e.TargetId,Response.Flee,danger*(1.4f-state.Health*.4f),1,.15f,0);
 yield return new(Goal.Information,e.TargetId,Response.Observe,(1-e.Familiarity)*.25f*proximity,1,.08f,danger*.2f);
 if(e.InsideTerritory&&!e.Provoked&&e.Relationship!=Relationship.PotentialPrey)yield return new(Goal.Territory,e.TargetId,Response.Attack,profile.TerritorialAggression*proximity*(1-e.Familiarity),state.Health,effort,danger*.5f);
 if(e.Provoked)yield return new(Goal.Safety,e.TargetId,Response.Attack,danger,state.Health,effort,danger*(1-state.Health));
 }
 }
 if(Hunt.Target is {} active&&active.Alive&&!perception.Encounters.Any(e=>e.TargetId==active.EntityId)&&perception.TryPosition(active.EntityId,out _,out _))yield return new(Goal.AcquireFood,active.EntityId,Response.Attack,state.Hunger*Hunt.Reward(active)+Hunt.CooperationBenefit(active.EntityId),.65f,.12f,Hunt.Risk(active));
 foreach(var target in Hunt.SharedTargets())if(!perception.Encounters.Any(e=>e.TargetId==target)&&Hunt.CanJoin(target)&&entity.World.GetEntityById(target) is {} shared&&WolfHunt.Eligible(entity,shared,profile))yield return new(Goal.AcquireFood,target,Response.Attack,state.Hunger*Hunt.Reward(shared)+Hunt.CooperationBenefit(target),.8f,.12f,Hunt.Risk(shared));
 }
 public override void OnEntityDespawn(EntityDespawnData reason){gate?.Dispose();gate=null;base.OnEntityDespawn(reason);}
 public override void OnEntityReceiveDamage(DamageSource source,ref float damage){
 if(damage<=0)return;
 var attacker=source.CauseEntity;
 var t=entity.WatchedAttributes.GetTreeAttribute(Key);
 if(attacker==null||attacker==entity||t==null||WolfPerception.Ignored(attacker))return;
 t.SetLong("lastAggressor",attacker.EntityId);
 t.SetDouble("lastAggressionHours",entity.World.Calendar.TotalHours);
 entity.WatchedAttributes.MarkPathDirty(Key);
 }
}
