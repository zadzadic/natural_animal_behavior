using Vintagestory.API.Datastructures;
namespace NaturalAnimalBehavior;
public enum Goal { Routine, Explore, SearchFood, AcquireFood, Safety, Territory, Information, Social }
public readonly record struct Opportunity(Goal Goal,long Target,Response Action,float Benefit,float Probability,float Cost,float Risk){
 public float Utility=>Benefit*Probability-Cost-Risk;
}
public sealed class DecisionController {
 public Opportunity Current {get;private set;}
 public float Score {get;private set;}
 readonly Dictionary<(Goal,long),float> penalties=new();
 public int Failures {get;private set;}
 public void Failed(){var k=(Current.Goal,Current.Target);penalties[k]=Math.Min(1,penalties.GetValueOrDefault(k)+.18f);Failures++;}
 public void Succeeded(){Failures=0;}
 public void Select(IEnumerable<Opportunity> options,ITreeAttribute t){
 foreach(var k in penalties.Keys.ToArray()){penalties[k]*=.98f;if(penalties[k]<.01f)penalties.Remove(k);}
 var ranked=options.Select(o=>(o,score:o.Utility-penalties.GetValueOrDefault((o.Goal,o.Target))+(o.Goal==Current.Goal&&o.Target==Current.Target?.08f:0))).OrderByDescending(x=>x.score).ToArray();
 if(ranked.Length==0)return;
 var best=ranked[0];bool changed=Current.Goal!=best.o.Goal||Current.Target!=best.o.Target||Current.Action!=best.o.Action;
 Current=best.o;Score=best.score;if(changed)Failures=0;
 t.SetString("objective",$"{Current.Goal} #{Current.Target} / {Score:0.00}");
 t.SetString("activeDecision",Current.Action.ToString());
 t.SetString("transition",changed?"Utility selection":"Committed");
 t.SetInt("pathFailures",Failures);
 t.SetString("decisionSummary",string.Join("\n",ranked.Take(5).Select(x=>$"{x.o.Goal} #{x.o.Target}: {x.score:0.00}")));
 }
}
