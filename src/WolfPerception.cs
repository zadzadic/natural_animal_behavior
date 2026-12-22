using System.Numerics;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
namespace NaturalAnimalBehavior;
public sealed class WolfPerception {
 sealed record Contact(long Id,string Code,Vector3 Position,float Sight,float Smell,float Hearing,double LastSeen,float Memory);
 readonly Dictionary<long,Contact> contacts=new();
 readonly SpeciesProfile profile;
 readonly Familiarity familiarity;
 sealed record Visit(string Player,long Pack,double Start,bool Hostile);
 readonly Dictionary<long,Visit> visits=new();
 readonly HashSet<long> finished=new();
 public bool TryWary(out Vec3d pos){foreach(var d in decisions)if(d.Value.Decision.Response==Response.Wary&&TryPosition(d.Key,out pos,out bool sensed)&&sensed)return true;pos=new Vec3d();return false;}
 public sealed record ActiveObjective(long Id,Motivation Motivation,int Priority,Response Response,double Started,float SafeDistance);
 public ActiveObjective? Objective {get;private set;}
 public string Transition {get;private set;}="Initial";
 readonly Dictionary<long,double> blocked=new();
 int failures;
 double lastNow;
 public void PathFailed(){if(Objective==null)return;if(++failures>=Math.Max(1,profile.PathRetries)){blocked[Objective.Id]=lastNow;Release("Path retries exhausted");}}
 public void PathSucceeded(){failures=0;}
 void Release(string reason){Objective=null;failures=0;Transition=reason;Selected=(0,Response.Ignore);SelectedMotivation=Motivation.None;}
 public bool TryPosition(long id,out Vec3d pos,out bool sensed){if(contacts.TryGetValue(id,out var c)){pos=new Vec3d(c.Position.X,c.Position.Y-.65,c.Position.Z);sensed=c.Sight+c.Smell+c.Hearing>0;return true;}pos=new Vec3d();sensed=false;return false;}
 readonly Dictionary<long,Encounter> encounters=new();
 readonly Dictionary<long,double> aggressionEvents=new();
 int hungerBand=-1;
 float previousHealth=1;

 public bool AllowsHunt=>Objective==null||Objective.Priority>=6||Objective.Response is Response.Observe or Response.Investigate or Response.Play or Response.Wary;
 public Motivation SelectedMotivation {get;private set;}
 public (long Id,Response Response) Selected {get;private set;}
 static int Priority(Decision d)=>d.Response==Response.Flee?1:d.Motivation==Motivation.Defensive?2:d.Motivation==Motivation.ConspecificTerritorial?4:d.Motivation==Motivation.Territorial?5:d.Motivation==Motivation.Predatory?6:7;
 readonly Dictionary<long,(ComfortStage Stage,Relationship Relation,bool Provoked,Decision Decision)> decisions=new();
 public WolfPerception(SpeciesProfile profile,Familiarity familiarity){this.profile=profile;this.familiarity=familiarity;}
 static Vector3 Position(Entity e)=>new((float)e.Pos.X,(float)e.Pos.Y+.65f,(float)e.Pos.Z);
 static float Opacity(Block b){
 string c=b.Code.Path;
 if(b.Id==0||c.Contains("glass"))return 0;
 if(c.Contains("leaves"))return .75f;
 if(c.Contains("bush"))return .6f;
 if(c.Contains("tallgrass"))return .25f;
 if(c.Contains("grass")&&b.CollisionBoxes==null)return .05f;
 return b.CollisionBoxes?.Length>0?1:0;
 }
 static IEnumerable<float> Trace(Entity observer,Vector3 a,Vector3 b){
 var d=b-a;int x=(int)MathF.Floor(a.X),y=(int)MathF.Floor(a.Y),z=(int)MathF.Floor(a.Z);
 int ex=(int)MathF.Floor(b.X),ey=(int)MathF.Floor(b.Y),ez=(int)MathF.Floor(b.Z);
 int sx=Math.Sign(d.X),sy=Math.Sign(d.Y),sz=Math.Sign(d.Z);
 float tx=sx==0?float.PositiveInfinity:((sx>0?x+1:x)-a.X)/d.X;
 float ty=sy==0?float.PositiveInfinity:((sy>0?y+1:y)-a.Y)/d.Y;
 float tz=sz==0?float.PositiveInfinity:((sz>0?z+1:z)-a.Z)/d.Z;
 float dx=sx==0?float.PositiveInfinity:MathF.Abs(1/d.X),dy=sy==0?float.PositiveInfinity:MathF.Abs(1/d.Y),dz=sz==0?float.PositiveInfinity:MathF.Abs(1/d.Z);
 for(int i=0;i<512&&(x!=ex||y!=ey||z!=ez);i++){
 if(tx<=ty&&tx<=tz){x+=sx;tx+=dx;}else if(ty<=tz){y+=sy;ty+=dy;}else{z+=sz;tz+=dz;}
 if(x==ex&&y==ey&&z==ez)break;
 yield return Opacity(observer.World.BlockAccessor.GetBlock(new BlockPos(x,y,z,observer.Pos.Dimension)));
 }
 }
 public void Update(Entity wolf,ITreeAttribute state,AnimalState animal){
 double now=wolf.World.Calendar.TotalHours;lastNow=now;
 var seen=new HashSet<long>();
 encounters.Clear();
 int band=animal.Hunger>=.8f?2:animal.Hunger>=.2f?1:0;
 bool needChanged=band!=hungerBand||previousHealth-animal.Health>=.1f;
 hungerBand=band;if(needChanged||animal.Health>previousHealth)previousHealth=animal.Health;
 foreach(var id in blocked.Keys.ToArray())if(now-blocked[id]>.05)blocked.Remove(id);
 var origin=Position(wolf);float yaw=wolf.Pos.Yaw;
 var forward=new Vector3(MathF.Sin(yaw),0,MathF.Cos(yaw));
 var w=wolf.World.BlockAccessor.GetWindSpeedAt(wolf.Pos.XYZ);
 var wind=new Vector3((float)w.X,(float)w.Y,(float)w.Z);
 float radius=Math.Max(profile.SmellRange*4f,Math.Max(profile.VisionRange,profile.HearingRange));
 foreach(var id in contacts.Keys.ToArray()){
 var old=contacts[id];float memory=Math.Max(0,1-(float)Math.Max(0,now-old.LastSeen)/.25f);
 if(memory<=0)contacts.Remove(id);else contacts[id]=old with{Sight=0,Smell=0,Hearing=0,Memory=memory};
 }
 foreach(var e in wolf.World.GetEntitiesAround(wolf.Pos.XYZ,radius,radius,e=>(e is EntityAgent||NoiseBehavior.Active(e))&&e.Alive&&e.IsInteractable&&e.EntityId!=wolf.EntityId&&e.Pos.Dimension==wolf.Pos.Dimension)){
 var pos=Position(e);float distance=Vector3.Distance(origin,pos);if(distance>radius)continue;
 var opacity=Trace(wolf,origin,pos).ToArray();
 float scent=1,sound=1;foreach(float obstruction in opacity){scent*=1-.8f*obstruction;sound*=1-.45f*obstruction;}
 float light=Math.Clamp(wolf.World.BlockAccessor.GetLightLevel(e.Pos.AsBlockPos,EnumLightLevelType.MaxLight)/22f,0,1);
 float sight=Perception.Vision(profile,origin,forward,pos,light,opacity);
 float smell=e is EntityAgent?Perception.Smell(profile,origin,pos,wind,1,scent):0;
 float speed=(float)Math.Sqrt(e.Pos.Motion.X*e.Pos.Motion.X+e.Pos.Motion.Z*e.Pos.Motion.Z);
 float hearing=Perception.Hearing(profile,distance,NoiseBehavior.Active(e)?1:Math.Clamp(.15f+speed*8,0,1),sound);
 if(Math.Max(sight,Math.Max(smell,hearing))<.05f)continue;
 contacts[e.EntityId]=new(e.EntityId,e.Code.Path,pos,sight,smell,hearing,now,1);
 if(e is not EntityAgent agent)continue;
 seen.Add(e.EntityId);
 string code=e.Code.Path;
 bool conspecific=code.StartsWith(profile.Code);
 bool sameGroup=conspecific&&animal.GroupId!=0&&agent.HerdId==animal.GroupId;
 bool prey=WolfHunt.Eligible(wolf,e,profile);
 var relation=sameGroup?Relationship.GroupMember:conspecific?Relationship.Conspecific:prey?Relationship.PotentialPrey:Relationship.Other;
 bool provoked=state.GetLong("lastAggressor")==e.EntityId&&now-state.GetDouble("lastAggressionHours")<.25;
 var encounter=new Encounter{TargetId=e.EntityId,Relationship=relation,Distance=distance,InsideTerritory=animal.Contains(e.Pos.X,e.Pos.Z,profile.TerritoryRadius),Provoked=provoked,Threat=code.StartsWith("bear")?1:prey||sameGroup?0:conspecific?.5f:.35f,DetectionConfidence=Math.Max(sight,Math.Max(smell,hearing)),Familiarity=sameGroup?1:0};
 encounters[e.EntityId]=encounter;
 var stage=ComfortRange.Stage(profile,encounter,decisions.TryGetValue(e.EntityId,out var prior)?prior.Stage:null);
 double aggression=provoked?state.GetDouble("lastAggressionHours"):0;
 bool newAggression=provoked&&(!aggressionEvents.TryGetValue(e.EntityId,out var oldAggression)||oldAggression!=aggression);
 aggressionEvents[e.EntityId]=aggression;
 if(newAggression){blocked.Remove(e.EntityId);finished.Remove(e.EntityId);}
 if(e is EntityPlayer player){
 string uid=player.PlayerUID;
 int score=familiarity.Effective(wolf.EntityId,animal.GroupId,uid);
 if(!visits.ContainsKey(e.EntityId)&&stage!=ComfortStage.Indifference)visits[e.EntityId]=new(uid,animal.GroupId,now,false);
 if(newAggression){familiarity.Record(wolf.EntityId,animal.GroupId,uid,false);if(visits.TryGetValue(e.EntityId,out var visit))visits[e.EntityId]=visit with{Hostile=true};}
 if(!decisions.ContainsKey(e.EntityId)||newAggression){
 var d=BehaviorController.Evaluate(profile,animal,encounter,stage);
 if(!provoked&&stage!=ComfortStage.Indifference){
 float trust=Math.Clamp(score/(float)Math.Max(1,profile.HabituationThreshold),0,1);
 double roll=wolf.World.Rand.NextDouble();
 if(score>=profile.HabituationThreshold||d.Motivation==Motivation.None||roll<trust){
 var response=roll<.15*trust?Response.Play:roll<.05+.35*trust?Response.Investigate:roll<.15+.8*trust?Response.Ignore:Response.Wary;
 d=new Decision(response,response==Response.Play?Motivation.Play:Motivation.None,0,0);
 }else if(d.Response==Response.Observe)d=d with{Response=Response.Wary};
 }
 if(stage!=ComfortStage.Indifference||provoked)decisions[e.EntityId]=(stage,relation,provoked,d);
 }
 continue;
 }
 if(prey&&!provoked){decisions[e.EntityId]=(stage,relation,false,new Decision(Response.Ignore,Motivation.None,0,0));continue;}
 if(!decisions.TryGetValue(e.EntityId,out var previous)||newAggression||(!provoked&&encounter.Threat<.5f&&previous.Decision.Response is (Response.Flee or Response.Withdraw)))
 decisions[e.EntityId]=(stage,relation,provoked,BehaviorController.Evaluate(profile,animal,encounter,stage));
 }
 foreach(var id in decisions.Keys.Where(id=>!contacts.ContainsKey(id)).ToArray()){decisions.Remove(id);finished.Remove(id);aggressionEvents.Remove(id);}
 foreach(var id in visits.Keys.Where(id=>!contacts.ContainsKey(id)).ToArray()){var v=visits[id];if(!v.Hostile&&now-v.Start>=.25)familiarity.Record(wolf.EntityId,v.Pack,v.Player,true);visits.Remove(id);}
 if(Objective is {} playful&&(playful.Response is Response.Investigate or Response.Play)&&(needChanged||now-playful.Started>.1)){finished.Add(playful.Id);Release("Investigation complete");}

 var candidates=decisions.Where(x=>x.Value.Decision.Response!=Response.Ignore&&x.Value.Decision.Response!=Response.Wary&&seen.Contains(x.Key)&&!finished.Contains(x.Key)&&!blocked.ContainsKey(x.Key)).OrderBy(x=>Priority(x.Value.Decision)).ThenBy(x=>x.Value.Stage).ThenBy(x=>x.Key==Selected.Id?0:1).ToArray();
 if(Objective is {} o){
 var entity=wolf.World.GetEntityById(o.Id);
 bool sensed=encounters.TryGetValue(o.Id,out var e);
 if(entity!=null&&!entity.Alive)Release("Target dead");
 else if(!contacts.ContainsKey(o.Id))Release("Sensory memory expired");
 else if(sensed&&e!=null){
 if(o.Response is Response.Flee or Response.Withdraw){
 if(!e.Provoked&&e.Threat<.5f){finished.Add(o.Id);Release("No credible threat");}
 else if(e.Distance>=o.SafeDistance){finished.Add(o.Id);Release("Safe distance reached");}
 }else if((o.Motivation is Motivation.Territorial or Motivation.ConspecificTerritorial)&&!e.InsideTerritory)Release("Intruder left territory");
 else if(decisions.TryGetValue(o.Id,out var d)){
 if(d.Decision.Response==Response.Ignore&&o.Motivation!=Motivation.Predatory)Release("Stimulus no longer relevant");
 else if(d.Decision.Response!=Response.Ignore&&d.Decision.Response!=o.Response){
 Objective=o with{Response=d.Decision.Response,Motivation=d.Decision.Motivation,Priority=Priority(d.Decision),SafeDistance=(d.Decision.Response==Response.Flee?24:12)*ComfortRange.Multiplier(profile,e)*(1+profile.ComfortExitMargin)};
 Transition="Response changed";
 }
 }
 }
 }
 if(candidates.Length>0){
 var c=candidates[0];var d=c.Value.Decision;int priority=Priority(d);
 if(Objective==null||(c.Key!=Objective.Id&&priority<Objective.Priority)){
 bool interrupted=Objective!=null;
 Objective=new(c.Key,d.Motivation,priority,d.Response,now,(d.Response==Response.Flee?24:12)*ComfortRange.Multiplier(profile,encounters[c.Key])*(1+profile.ComfortExitMargin));
 failures=0;Transition=interrupted?"Higher priority interruption":"Objective selected";
 }
 }
 Selected=Objective is {} active?(active.Id,active.Response):(0,Response.Ignore);
 SelectedMotivation=Objective?.Motivation??Motivation.None;
 state.SetString("activeDecision",$"{Selected.Response} #{Selected.Id}");
 state.SetString("objective",Objective is {} a?$"{a.Motivation} / priority {a.Priority} / {a.Response}":"Routine");
 state.SetString("transition",Transition);
 state.SetInt("pathFailures",failures);
 state.SetString("decisionSummary",string.Join("\n",decisions.OrderBy(x=>x.Value.Stage).Take(4).Select(x=>$"{contacts[x.Key].Code}: {x.Value.Stage} / {x.Value.Decision.Response}")));
 var tree=new TreeAttribute();
 foreach(var c in contacts.Values.OrderByDescending(c=>Math.Max(c.Sight,Math.Max(c.Smell,c.Hearing))).Take(16)){
 var t=new TreeAttribute();t.SetString("code",c.Code);t.SetFloat("sight",c.Sight);t.SetFloat("smell",c.Smell);t.SetFloat("hearing",c.Hearing);t.SetFloat("memory",c.Memory);t.SetDouble("lastSeen",c.LastSeen);t.SetFloat("x",c.Position.X);t.SetFloat("y",c.Position.Y);t.SetFloat("z",c.Position.Z);tree[c.Id.ToString()]=t;
 }
 state["contacts"]=tree;
 state.SetString("contactSummary",string.Join("\n",contacts.Values.OrderByDescending(c=>Math.Max(c.Sight,Math.Max(c.Smell,c.Hearing))).Take(6).Select(c=>$"{c.Code} #{c.Id}: {c.Sight:P0}/{c.Smell:P0}/{c.Hearing:P0}"+(c.Sight+c.Smell+c.Hearing==0?$" (memory {c.Memory:P0})":""))));
 }
}
