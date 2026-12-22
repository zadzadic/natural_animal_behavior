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
 readonly IAiTask[] nativeTasks;
 float elapsed, wanderDelay;
 long lastId;
 Response lastResponse;
 bool moving;
 string? locomotion;
 void SetLocomotion(string? code){
 if(locomotion==code)return;
 if(locomotion!=null)wolf.AnimManager.StopAnimation(locomotion);
 locomotion=code;
 if(code!=null)wolf.AnimManager.StartAnimation(code);
 }
 void SetMoving(bool active,bool run=false){moving=active;SetLocomotion(active?(run?"run":"walk"):null);}

 IAiTask? attack;
 public NativeAiGate(Entity wolf,EntityBehaviorTaskAI ai,WolfPerception perception,SpeciesProfile profile,AnimalState state,WolfHome home){
 this.wolf=wolf;this.ai=ai;this.perception=perception;this.profile=profile;this.state=state;this.home=home;
 nativeTasks=ai.TaskManager.AllTasks.ToArray();
 ai.TaskManager.StopTasks();
 foreach(var task in nativeTasks)ai.TaskManager.RemoveTask(task);
 }
 void Stop(){
 ai.PathTraverser.Stop();SetMoving(false);
 if(attack!=null){attack.FinishExecute(true);attack=null;}
 }
 void Done(){SetMoving(false);perception.PathSucceeded();}
 void Failed(){SetMoving(false);perception.PathFailed();}
 void Face(Vec3d pos){wolf.Pos.Yaw=(float)Math.Atan2(pos.X-wolf.Pos.X,pos.Z-wolf.Pos.Z);}
 public void Tick(float dt){
 if(!wolf.Alive||wolf.State!=EnumEntityState.Active){Stop();return;}
 var choice=perception.Selected;
 if(choice.Id!=lastId||choice.Response!=lastResponse){Stop();elapsed=1;lastId=choice.Id;lastResponse=choice.Response;}
 if(attack!=null){
 if(!attack.ContinueExecute(dt)){attack.FinishExecute(false);attack=null;}
 return;
 }
 elapsed+=dt;wanderDelay-=dt;if(elapsed<1)return;elapsed=0;
 var target=choice.Id==0?null:wolf.World.GetEntityById(choice.Id);
 if(choice.Id==0||choice.Response==Response.Ignore||!perception.TryPosition(choice.Id,out var pos,out bool sensed)){
 if(moving||wanderDelay>0)return;
 if(home.Searching){if(home.Destination is {} destination){wanderDelay=2;bool started=ai.PathTraverser.NavigateTo(destination,profile.WalkSpeed,.8f,()=>{SetMoving(false);home.Arrived();},()=>{SetMoving(false);home.Failed();},()=>{SetMoving(false);home.Failed();},true);SetMoving(started);if(!started)home.Failed();}return;}
 wanderDelay=5+(float)wolf.World.Rand.NextDouble()*10;
 double angle=wolf.World.Rand.NextDouble()*Math.PI*2;
 var dest=new Vec3d(wolf.Pos.X+Math.Sin(angle)*8,wolf.Pos.Y,wolf.Pos.Z+Math.Cos(angle)*8);
 if(!state.Contains(dest.X,dest.Z,profile.HomeRangeRadius))dest=new Vec3d(state.HomeX,state.HomeY,state.HomeZ);
 SetMoving(ai.PathTraverser.NavigateTo(dest,profile.WalkSpeed,.8f,Done,Failed,Failed,true));
 return;
 }
 
 double dx=pos.X-wolf.Pos.X,dy=pos.Y-wolf.Pos.Y,dz=pos.Z-wolf.Pos.Z;
 double distance=Math.Sqrt(dx*dx+dy*dy+dz*dz);
 switch(choice.Response){
 case Response.Observe:case Response.Threaten:
 Stop();Face(pos);break;
 case Response.Flee:case Response.Withdraw:
 if(!moving)SetMoving(ai.PathTraverser.FleeFrom(pos,choice.Response==Response.Flee?profile.RunSpeed:profile.WalkSpeed,perception.Objective?.SafeDistance??24*profile.ComfortMultiplier,Done,Failed,Failed,true),choice.Response==Response.Flee);
 break;
 case Response.Approach:case Response.Attack:
 if(sensed&&target!=null&&target.Alive&&distance<=2&&(choice.Response==Response.Attack||perception.SelectedMotivation==Motivation.Predatory)){
 Stop();Face(pos);
 // Reuse native melee execution, including hit checks, damage and animation.
 foreach(var task in nativeTasks.Where(t=>t.GetType().Name.Contains("MeleeAttack"))){
 if(task is AiTaskBaseTargetable legacy)legacy.targetEntity=target;
 else {
 var field=typeof(AiTaskBaseTargetableR).GetField("targetEntity",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic);
 if(field==null||task is not AiTaskBaseTargetableR)continue;
 field.SetValue(task,target);
 }
 attack=task;attack.StartExecute();break;
 }
 }else if(!moving&&distance> (choice.Response==Response.Approach&&perception.SelectedMotivation!=Motivation.Predatory?3:1.5)){
 SetMoving(ai.PathTraverser.NavigateTo(pos,choice.Response==Response.Attack?profile.RunSpeed:profile.WalkSpeed,choice.Response==Response.Approach&&perception.SelectedMotivation!=Motivation.Predatory?3:1.5f,Done,Failed,Failed,true),choice.Response==Response.Attack);
 }else if(!moving){Stop();Face(pos);}
 break;
 }
 }
 public void Dispose(){Stop();}
}
