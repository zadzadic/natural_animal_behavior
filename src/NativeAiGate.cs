using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.GameContent;
namespace NaturalAnimalBehavior;
public sealed class NativeAiGate {
 readonly AiTaskManager manager;
 readonly WolfPerception perception;
 public NativeAiGate(EntityBehaviorTaskAI ai,WolfPerception perception){
 manager=ai.TaskManager;this.perception=perception;
 manager.OnShouldExecuteTask+=Allow;
 manager.OnExecuteTask+=AllowExecute;
 manager.OnTaskStarted+=CheckStarted;
 }
 bool AllowExecute(IAiTask task,IAiTask? previous)=>Allow(task);
 bool Allow(IAiTask task){
 string name=task.GetType().Name;
 bool flee=name.Contains("FleeEntity");
 bool melee=name.Contains("MeleeAttack")||name.Contains("ShootAtEntity");
 bool seek=name.Contains("SeekEntity");
 if(!flee&&!melee&&!seek)return true;
 Entity? target=task switch {AiTaskBaseTargetable a=>a.TargetEntity,AiTaskBaseTargetableR b=>b.TargetEntity,_=>null};
 if(target==null)return false;
 var choice=perception.Selected;
 if(choice.Id!=target.EntityId)return false;
 return flee?choice.Response is Response.Flee or Response.Withdraw:melee?choice.Response==Response.Attack:choice.Response is Response.Attack or Response.Approach;
 }
 void CheckStarted(IAiTask task){ /* Notify paths may bypass gates; active tasks checked on next tick. */ }
 public void Tick(){
 for(int i=0;i<manager.ActiveTasksBySlot.Length;i++){
 var task=manager.ActiveTasksBySlot[i];if(task!=null&&!Allow(task))manager.StopTask(i);
 }
 }
 public void Dispose(){manager.OnShouldExecuteTask-=Allow;manager.OnExecuteTask-=AllowExecute;manager.OnTaskStarted-=CheckStarted;}
}
