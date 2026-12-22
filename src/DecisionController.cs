using Vintagestory.API.Datastructures;
namespace NaturalAnimalBehavior;
public enum Goal { Routine, Explore, SearchFood, AcquireFood, Safety, Territory, Information, Social }
public readonly record struct Opportunity(Goal Goal,long Target,Response Action,float Benefit,float Probability,float Cost,float Risk){
 public float Utility=>Benefit*Probability-Cost-Risk;
}
public sealed class DecisionController {
 public Opportunity Current {get;private set;}
 public float Score {get;private set;}
 public int Failures {get;private set;}
 public float ObjectiveSeconds {get;private set;}
 public void Advance(float dt){ObjectiveSeconds+=dt;}
 public void Failed(){Failures++;}
 public void Succeeded(){Failures=0;}
 static float MinimumPersistence(Goal goal)=>goal==Goal.AcquireFood?30f:0f;
 static float TimePenalty(Goal goal,float seconds,float motivation)=>goal==Goal.AcquireFood?Math.Max(0,seconds-MinimumPersistence(goal))*(.02f-.01f*Math.Clamp(motivation,0,1)):0;
 public void Select(IEnumerable<Opportunity> options,ITreeAttribute t,float motivation){
 bool Same(Opportunity o)=>o.Goal==Current.Goal&&o.Target==Current.Target;
 var ranked=options.Select(o=>(o,score:o.Utility+(Same(o)?.08f-TimePenalty(o.Goal,ObjectiveSeconds,motivation):0))).OrderByDescending(x=>x.score).ToArray();
 if(ranked.Length==0)return;
 var best=ranked[0];
 if(ObjectiveSeconds<MinimumPersistence(Current.Goal)&&best.o.Goal!=Goal.Safety){
 foreach(var candidate in ranked)if(Same(candidate.o)){best=candidate;break;}
 }
 bool objectiveChanged=!Same(best.o);
 bool changed=Current.Goal!=best.o.Goal||Current.Target!=best.o.Target||Current.Action!=best.o.Action;
 Current=best.o;Score=best.score;if(objectiveChanged){Failures=0;ObjectiveSeconds=0;}
 t.SetString("objective",$"{Current.Goal} #{Current.Target} / {Score:0.00}");
 t.SetString("activeDecision",Current.Action.ToString());
 t.SetString("transition",changed?"Utility selection":"Committed");
 t.SetInt("pathFailures",Failures);
 t.SetFloat("objectiveSeconds",ObjectiveSeconds);
 t.SetString("decisionSummary",string.Join("\n",ranked.Take(5).Select(x=>$"{x.o.Goal} #{x.o.Target}: {x.score:0.00}")));
 }
}
