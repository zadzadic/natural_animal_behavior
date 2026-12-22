using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
namespace NaturalAnimalBehavior;
public sealed class NativeAiGate {
 readonly Entity wolf;
 readonly EntityBehaviorTaskAI ai;
 readonly WolfPerception perception;
 readonly SpeciesProfile profile;
 readonly AnimalState state;
 readonly WolfHome home;
 readonly WolfHunt hunt;
 readonly DecisionController controller;
 Goal lastGoal;
 long huntId;
 bool huntRun;
 readonly IAiTask[] nativeTasks;
 float elapsed, wanderDelay;
 long lastId;
 Response lastResponse;
 bool moving;
 Vec3d? pursuitDestination, progressPosition;
 float stalled, attackTime, pathUpdateTime;
 bool pursuitPending;
 public string Status {get;private set;}="Idle";
 readonly Queue<string> events=new();
 long eventId;
 int attempts,hits;
 string meleeCheck="Not evaluated";
 void Trace(string message){events.Enqueue($"{++eventId} @{wolf.World.ElapsedMilliseconds}ms {message}");while(events.Count>40)events.Dequeue();}
 public string DebugSummary=>$"Melee attempts: {attempts} | damage events: {hits}\nCheck: {meleeCheck}\nPath ready: {ai.PathTraverser.Ready} active: {ai.PathTraverser.Active} pending: {pursuitPending}\nGrip: {grip!=null} | Native tasks: {string.Join(", ",nativeTasks.Select(t=>t.GetType().Name))}";
 public string DebugEvents=>string.Join("\n",events);
 string? locomotion;
 void SetLocomotion(string? code){
 if(locomotion==code)return;
 if(locomotion!=null)wolf.AnimManager.StopAnimation(locomotion);
 locomotion=code;
 if(code!=null)wolf.AnimManager.StartAnimation(code);
 }
 void SetMoving(bool active,bool run=false){moving=active;SetLocomotion(active?(run?"run":"walk"):null);}

 IAiTask? attack;
 Entity? biteTarget;
 BiteHoldBehavior? grip;
 float gripTime, nextBite;
 long nextAttackMs;
 string biteMode="Standard";
 AiTaskMeleeAttack? pendingBite;
 long impactMs;
 static System.Reflection.FieldInfo? Field(string name)=>typeof(AiTaskMeleeAttack).GetField(name,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic);
 T Read<T>(AiTaskMeleeAttack task,string name,T fallback)=>Field(name)?.GetValue(task) is T v?v:fallback;
 bool Contact(AiTaskMeleeAttack task,Entity target){var method=typeof(AiTaskBaseTargetable).GetMethod("hasDirectContact",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public);return method?.Invoke(task,new object[]{target,Read(task,"minDist",2f),Read(task,"minVerDist",1f)}) is true;}
 AiTaskMeleeAttack? Melee()=>nativeTasks.OfType<AiTaskMeleeAttack>().FirstOrDefault();
 void ReleaseGrip(){if(grip!=null)Trace("Grip released");grip?.Release(wolf);grip=null;biteTarget=null;gripTime=0;}
 bool GripValid()=>grip!=null&&biteTarget!=null&&biteTarget.Alive&&grip.HeldBy(wolf);
 public NativeAiGate(Entity wolf,EntityBehaviorTaskAI ai,WolfPerception perception,SpeciesProfile profile,AnimalState state,WolfHome home,WolfHunt hunt,DecisionController controller){
 this.wolf=wolf;this.ai=ai;this.perception=perception;this.profile=profile;this.state=state;this.home=home;this.hunt=hunt;this.controller=controller;
 nativeTasks=ai.TaskManager.AllTasks.ToArray();
 ai.TaskManager.StopTasks();
 foreach(var task in nativeTasks)ai.TaskManager.RemoveTask(task);
 }
 void Stop(){
 ReleaseGrip();pendingBite=null;
 ai.PathTraverser.Stop();SetMoving(false);pursuitDestination=null;pursuitPending=false;pathUpdateTime=0;
 if(attack!=null){Trace($"Melee interrupted at {attackTime:0.00}s");attack.FinishExecute(true);attack=null;}
 }
 void Done(){SetMoving(false);controller.Succeeded();}
 void Failed(){Trace("Navigation failed");pursuitPending=false;SetMoving(false);controller.Failed();}
 void PursuitReached(){if(ai.PathTraverser.Ready&&pursuitDestination!=null)ai.PathTraverser.Retarget();}
 static readonly System.Reflection.BindingFlags RouteFlags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
 static readonly Dictionary<Type,(System.Reflection.FieldInfo? Points,System.Reflection.FieldInfo? Index)> routeFields=new();
 Vec3d Intercept(Entity prey){
 var origin=prey.Pos.XYZ;
 var traverser=prey.GetBehavior<EntityBehaviorTaskAI>()?.PathTraverser;
 if(traverser==null||!traverser.Active||!traverser.Ready)return origin;
 var type=traverser.GetType();
 if(!routeFields.TryGetValue(type,out var fields)){
 fields=(type.GetField("waypoints",RouteFlags),type.GetField("waypointToReachIndex",RouteFlags));routeFields[type]=fields;
 Trace($"Prey route reflection: points={fields.Points!=null} index={fields.Index!=null}");
 }
 if(fields.Points?.GetValue(traverser) is not List<Vec3d> points||fields.Index?.GetValue(traverser) is not int index||index<0||index>=points.Count)return origin;
 var speedField=typeof(PathTraverserBase).GetField("movingSpeed",RouteFlags|System.Reflection.BindingFlags.Public);
 if(speedField?.GetValue(traverser) is not float navigationSpeed)return origin;
 double preySpeed=Math.Max(0,navigationSpeed)*50;
 double wolfSpeed=Math.Max(.01,profile.RunSpeed*1.5f)*50;
 if(preySpeed<.1)return origin;
 double remaining=preySpeed*2,travel=0;
 var previous=origin;
 var best=origin;
 for(int i=index;i<points.Count&&remaining>0;i++){
 var point=points[i];double length=previous.DistanceTo(point);
 if(length<.01)continue;
 double step=Math.Min(length,remaining);
 var candidate=new Vec3d(previous.X+(point.X-previous.X)*step/length,previous.Y+(point.Y-previous.Y)*step/length,previous.Z+(point.Z-previous.Z)*step/length);
 travel+=step;remaining-=step;
 if(wolf.Pos.XYZ.DistanceTo(candidate)/wolfSpeed<=travel/preySpeed){return candidate;}
 best=candidate;previous=point;
 }
 return best;
 }
 void Face(Vec3d pos){wolf.Pos.Yaw=(float)Math.Atan2(pos.X-wolf.Pos.X,pos.Z-wolf.Pos.Z);}
 Vec3d Avoid(Vec3d dest){
 if(!perception.TryWary(out var target))return dest;
 double dx=dest.X-wolf.Pos.X,dz=dest.Z-wolf.Pos.Z,len=Math.Sqrt(dx*dx+dz*dz);
 if(len<.1)return dest;
 double tx=target.X-wolf.Pos.X,tz=target.Z-wolf.Pos.Z,along=(tx*dx+tz*dz)/len,side=(tx*dz-tz*dx)/len;
 if(along<0||along>len+2||Math.Abs(side)>5)return dest;
 double sign=side>=0?-1:1;
 return new Vec3d(wolf.Pos.X+dx/len*Math.Min(len,Math.Max(2,along))+dz/len*sign*6,wolf.Pos.Y,wolf.Pos.Z+dz/len*Math.Min(len,Math.Max(2,along))-dx/len*sign*6);
 }
 public void Tick(float dt){
 if(!wolf.Alive||wolf.State!=EnumEntityState.Active){Stop();return;}
 var goal=controller.Current.Goal;
 if(goal!=lastGoal){Trace($"Goal {lastGoal} -> {goal}");Stop();lastGoal=goal;elapsed=1;}
 var choice=(Id:controller.Current.Target,Response:controller.Current.Action);
 long currentHunt=hunt.Target?.EntityId??0;
 if(currentHunt!=huntId||huntRun!=hunt.Pursuing){Trace($"Hunt target {currentHunt}, pursuing={hunt.Pursuing}");Stop();huntId=currentHunt;huntRun=hunt.Pursuing;elapsed=1;}
 if(goal is Goal.AcquireFood or Goal.SearchFood)choice=currentHunt!=0&&hunt.Pursuing?(currentHunt,Response.Attack):(0,Response.Ignore);
 if(choice.Id!=lastId||choice.Response!=lastResponse){Stop();elapsed=1;lastId=choice.Id;lastResponse=choice.Response;}
 if(pendingBite!=null&&wolf.World.ElapsedMilliseconds>=impactMs){var task=pendingBite;pendingBite=null;ResolveBite(task);}
 if(grip!=null&&!GripValid()){Stop();elapsed=1;return;}
 if(grip!=null){
 gripTime+=dt;
 if(gripTime>=10f&&WolfHunt.Size(biteTarget!)>1){Stop();elapsed=1;return;}
 wolf.Pos.Motion.X=wolf.Pos.Motion.Z=0;
 Face(biteTarget!.Pos.XYZ);
 if(attack==null){
 Status="Holding prey";
 if(WolfHunt.Size(biteTarget)<=1&&gripTime>=nextBite){
 nextBite=gripTime+1f;
 StartBite(biteTarget,"Grapple");
 }
 return;
 }
 }
 if(attack!=null){
 Status=grip!=null?"Biting held prey":"Melee execution";attackTime+=dt;
 if(attackTime>5||!attack.ContinueExecute(dt)){Trace($"Melee ended at {attackTime:0.00}s timeout={attackTime>5}");attack.FinishExecute(attackTime>5);attack=null;elapsed=1;if(grip==null)biteTarget=null;}
 return;
 }
 bool chasing=choice.Response==Response.Attack&&choice.Id!=0;
 pathUpdateTime+=dt;
 if(chasing&&pursuitPending){
 if(!ai.PathTraverser.Ready){Status="Calculating pursuit path";meleeCheck="Waiting for path readiness";return;}
 pursuitPending=false;Trace($"Async path ready, active={ai.PathTraverser.Active}");SetMoving(ai.PathTraverser.Active,true);
 }
 if(chasing&&moving&&ai.PathTraverser.Ready&&perception.TryPosition(choice.Id,out var livePosition,out bool tracked)){
 var live=wolf.World.GetEntityById(choice.Id);
 if(tracked&&live!=null&&live.Alive&&wolf.Pos.XYZ.DistanceTo(live.Pos.XYZ)<3) {var p=live.Pos.XYZ;ai.PathTraverser.CurrentTarget?.Set(p.X,p.Y,p.Z);}
 }
 elapsed+=dt;wanderDelay-=dt;if(elapsed<(chasing?.75f:1f))return;elapsed=0;
 if(moving&&!chasing){if(progressPosition!=null&&progressPosition.DistanceTo(wolf.Pos.XYZ)<.2)stalled++;else stalled=0;if(stalled>=3){Stop();stalled=0;controller.Failed();Status="Stalled path: retrying";}}else stalled=0;
 progressPosition=wolf.Pos.XYZ;
 Status=moving?"Moving":"Selecting action";
 var target=choice.Id==0?null:wolf.World.GetEntityById(choice.Id);
 if(choice.Id==0||choice.Response==Response.Ignore||!perception.TryPosition(choice.Id,out var pos,out bool sensed)){
 meleeCheck=$"No actionable target: id={choice.Id} response={choice.Response} hunt={currentHunt} pursuing={hunt.Pursuing}";
 if((goal is Goal.AcquireFood or Goal.SearchFood)&&(hunt.Target!=null||hunt.Searching)&&hunt.Destination is {} hunting){if(!moving)SetMoving(ai.PathTraverser.NavigateTo(hunting,hunt.Pursuing?profile.RunSpeed*1.5f:profile.WalkSpeed*1.25f,1f,Done,Failed,Failed,true),hunt.Pursuing);return;}
 if(moving||wanderDelay>0)return;
 if(goal==Goal.Explore&&home.Searching){if(home.Destination is {} destination){wanderDelay=2;bool started=ai.PathTraverser.NavigateTo(Avoid(destination),(profile.WalkSpeed*1.25f),.8f,()=>{SetMoving(false);home.Arrived();},()=>{SetMoving(false);home.Failed();},()=>{SetMoving(false);home.Failed();},true);SetMoving(started);if(!started)home.Failed();}return;}
 wanderDelay=5+(float)wolf.World.Rand.NextDouble()*10;
 double angle=wolf.World.Rand.NextDouble()*Math.PI*2;
 var dest=new Vec3d(wolf.Pos.X+Math.Sin(angle)*8,wolf.Pos.Y,wolf.Pos.Z+Math.Cos(angle)*8);
 if(!state.Contains(dest.X,dest.Z,profile.HomeRangeRadius))dest=new Vec3d(state.HomeX,state.HomeY,state.HomeZ);
 SetMoving(ai.PathTraverser.NavigateTo(Avoid(dest),(profile.WalkSpeed*1.25f),.8f,Done,Failed,Failed,true));
 return;
 }
 
 double dx=pos.X-wolf.Pos.X,dy=pos.Y-wolf.Pos.Y,dz=pos.Z-wolf.Pos.Z;
 double distance=Math.Sqrt(dx*dx+dy*dy+dz*dz);
 meleeCheck=$"id={choice.Id} response={choice.Response} sensed={sensed} alive={target?.Alive} distance={distance:0.00} limit=2.00 actualDistance={target?.Pos.XYZ.DistanceTo(wolf.Pos.XYZ):0.00}";
 if(chasing&&moving&&!ai.PathTraverser.Active)SetMoving(false);
 switch(choice.Response){
 case Response.Investigate:case Response.Play:
 if(!sensed){Stop();break;}
 if(distance>2.5&&!moving)SetMoving(ai.PathTraverser.NavigateTo(pos,(profile.WalkSpeed*1.25f),2f,Done,Failed,Failed,true));
 else if(distance<=2.5){Stop();Face(pos);}
 break;
 case Response.Observe:case Response.Threaten:
 Stop();Face(pos);break;
 case Response.Flee:case Response.Withdraw:
 if(!moving)SetMoving(ai.PathTraverser.FleeFrom(pos,choice.Response==Response.Flee?(profile.RunSpeed*1.5f):(profile.WalkSpeed*1.25f),24*profile.ComfortMultiplier,Done,Failed,Failed,true),choice.Response==Response.Flee);
 break;
 case Response.Approach:case Response.Attack:
 if(sensed&&target!=null&&target.Alive&&Melee() is {} melee&&Contact(melee,target)&&(choice.Response==Response.Attack||goal==Goal.AcquireFood)){
 var mode=goal==Goal.AcquireFood&&WolfHunt.Size(target)<=4?"Grapple":moving?"Running":"Standard";
 if(wolf.World.ElapsedMilliseconds>=nextAttackMs&&pendingBite==null){if(mode=="Standard"){ai.PathTraverser.Stop();SetMoving(false);pursuitPending=false;Face(target.Pos.XYZ);}StartBite(target,mode);}
 if(mode=="Standard")break;
 }
 if(chasing&&distance>.35){
 if(sensed&&target!=null&&target.Alive)pos=wolf.Pos.XYZ.DistanceTo(target.Pos.XYZ)<3?target.Pos.XYZ:Intercept(target);
 if(!ai.PathTraverser.Ready&&pursuitPending)return;
 if(!moving){
 pursuitDestination=pos.Clone();pathUpdateTime=0;pursuitPending=true;
 ai.PathTraverser.NavigateTo_Async(pos.Clone(),profile.RunSpeed*1.5f,.35f,PursuitReached,Failed,Failed,2000,1,null);
 Status="Calculating pursuit path";
 }else if(pathUpdateTime>=.75f&&pursuitDestination!=null&&pursuitDestination.DistanceTo(pos)>2){
 pursuitDestination=pos.Clone();pathUpdateTime=0;
 ai.PathTraverser.NavigateTo(pos.Clone(),profile.RunSpeed*1.5f,.35f,PursuitReached,Failed,null,false,2000,1,null);
 }
 }else if(!moving&&distance> (choice.Response==Response.Approach&&goal!=Goal.AcquireFood?3:.35)){
 pursuitDestination=pos;
 SetMoving(ai.PathTraverser.NavigateTo(pos,choice.Response==Response.Attack?(profile.RunSpeed*1.5f):(profile.WalkSpeed*1.25f),choice.Response==Response.Approach&&goal!=Goal.AcquireFood?3:.35f,Done,Failed,Failed,true),choice.Response==Response.Attack);
 }else if(!moving){if(pendingBite==null)Stop();Face(pos);Status=sensed?"Facing target":"At last known position";}
 break;
 }
 }
 void StartBite(Entity target,string mode){
 var task=Melee();if(task==null||pendingBite!=null||wolf.World.ElapsedMilliseconds<nextAttackMs||!Contact(task,target))return;
 biteTarget=target;biteMode=mode;attempts++;
 long now=wolf.World.ElapsedMilliseconds;
 int duration=Read(task,"attackDurationMs",1500);
 nextAttackMs=now+Math.Max(1,duration);
 Trace($"{mode} bite #{attempts} target={target.EntityId}");
 if(mode=="Standard"){
 task.targetEntity=target;
 Field("lastCheckOrAttackMs")?.SetValue(task,now);
 Field("damageInflicted")?.SetValue(task,false);
 attack=task;attackTime=0;task.StartExecute();return;
 }
 pendingBite=task;impactMs=now+Read(task,"damagePlayerAtMs",500);
 wolf.AnimManager.StartAnimation("attack");
 }
 void ResolveBite(AiTaskMeleeAttack task){
 var target=biteTarget;
 if(target==null||!target.Alive||!Contact(task,target)){Trace($"{biteMode} bite missed");return;}
 float damage=Read(task,"damage",2f)*(biteMode=="Running"?.75f:.5f)*Vintagestory.API.Config.GlobalConstants.CreatureDamageModifier;
 bool hit=target.ReceiveDamage(new DamageSource{Source=EnumDamageSource.Entity,SourceEntity=wolf,Type=task.damageType,DamageTier=task.damageTier,KnockbackStrength=biteMode=="Grapple"?0:Read(task,"knockbackStrength",1f)},damage);
 Trace($"{biteMode} impact damage={damage:0.00} accepted={hit}");
 if(!hit)return;hits++;
 if(biteMode=="Grapple"&&target.Alive&&WolfHunt.Size(target)<=4&&grip==null){
 var observer=target.GetBehavior<BiteHoldBehavior>();if(observer==null){observer=new BiteHoldBehavior(target);target.AddBehavior(observer);}
 ai.PathTraverser.Stop();SetMoving(false);pursuitPending=false;pursuitDestination=null;grip=observer;grip.Hold(wolf);gripTime=0;nextBite=1f;Trace("Grip established");
 }
 }
 public void Dispose(){Stop();}
}
