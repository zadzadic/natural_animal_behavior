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
 public Motivation SelectedMotivation {get;private set;}
 public (long Id,Response Response) Selected {get;private set;}
 static int Priority(Decision d)=>d.Response==Response.Flee?1:d.Motivation==Motivation.Defensive?2:d.Motivation==Motivation.ConspecificTerritorial?4:d.Motivation==Motivation.Territorial?5:d.Motivation==Motivation.Predatory?6:7;
 readonly Dictionary<long,(ComfortStage Stage,Relationship Relation,bool Provoked,Decision Decision)> decisions=new();
 public WolfPerception(SpeciesProfile profile){this.profile=profile;}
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
 double now=wolf.World.Calendar.TotalHours;
 var seen=new HashSet<long>();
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
 float scent=1,sound=1;foreach(float o in opacity){scent*=1-.8f*o;sound*=1-.45f*o;}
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
 bool prey=profile.PreyCodes.Any(p=>p.EndsWith("*")?code.StartsWith(p.TrimEnd('*')):code==p);
 var relation=sameGroup?Relationship.GroupMember:conspecific?Relationship.Conspecific:prey?Relationship.PotentialPrey:Relationship.Other;
 bool provoked=state.GetLong("lastAggressor")==e.EntityId&&now-state.GetDouble("lastAggressionHours")<.25;
 var encounter=new Encounter{TargetId=e.EntityId,Relationship=relation,Distance=distance,InsideTerritory=animal.Contains(e.Pos.X,e.Pos.Z,profile.TerritoryRadius),Provoked=provoked,Threat=code.StartsWith("bear")?1:prey||sameGroup?0:conspecific?.5f:.35f,DetectionConfidence=Math.Max(sight,Math.Max(smell,hearing)),Familiarity=sameGroup?1:0};
 var stage=ComfortRange.Stage(profile,encounter);
 if(!decisions.TryGetValue(e.EntityId,out var previous)||previous.Stage!=stage||previous.Relation!=relation||previous.Provoked!=provoked)
 decisions[e.EntityId]=(stage,relation,provoked,BehaviorController.Evaluate(profile,animal,encounter));
 }
 foreach(var id in decisions.Keys.Where(id=>!seen.Contains(id)).ToArray())decisions.Remove(id);
 var candidates=decisions.Where(x=>x.Value.Decision.Response!=Response.Ignore).OrderBy(x=>Priority(x.Value.Decision)).ThenBy(x=>x.Value.Stage).ThenBy(x=>x.Key==Selected.Id?0:1).ToArray();
 Selected=candidates.Length==0?(0,Response.Ignore):(candidates[0].Key,candidates[0].Value.Decision.Response);
 SelectedMotivation=candidates.Length==0?Motivation.None:candidates[0].Value.Decision.Motivation;
 state.SetString("activeDecision",$"{Selected.Response} #{Selected.Id}");
 state.SetString("decisionSummary",string.Join("\n",decisions.OrderBy(x=>x.Value.Stage).Take(4).Select(x=>$"{contacts[x.Key].Code}: {x.Value.Stage} / {x.Value.Decision.Response}")));
 var tree=new TreeAttribute();
 foreach(var c in contacts.Values.OrderByDescending(c=>Math.Max(c.Sight,Math.Max(c.Smell,c.Hearing))).Take(16)){
 var t=new TreeAttribute();t.SetString("code",c.Code);t.SetFloat("sight",c.Sight);t.SetFloat("smell",c.Smell);t.SetFloat("hearing",c.Hearing);t.SetFloat("memory",c.Memory);t.SetDouble("lastSeen",c.LastSeen);t.SetFloat("x",c.Position.X);t.SetFloat("y",c.Position.Y);t.SetFloat("z",c.Position.Z);tree[c.Id.ToString()]=t;
 }
 state["contacts"]=tree;
 state.SetString("contactSummary",string.Join("\n",contacts.Values.OrderByDescending(c=>Math.Max(c.Sight,Math.Max(c.Smell,c.Hearing))).Take(6).Select(c=>$"{c.Code} #{c.Id}: {c.Sight:P0}/{c.Smell:P0}/{c.Hearing:P0}"+(c.Sight+c.Smell+c.Hearing==0?$" (memory {c.Memory:P0})":""))));
 }
}
