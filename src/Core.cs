using System.Numerics;
namespace NaturalAnimalBehavior;
public enum SocialStructure { Solitary, Pair, Pack, Herd }
public enum Relationship { GroupMember, Conspecific, PotentialPrey, Other }
public enum Motivation { None, ConspecificTerritorial, Territorial, Predatory, Defensive, Play }
public enum Response { Ignore, Observe, Withdraw, Flee, Threaten, Attack, Approach, Wary, Investigate, Play }
public enum ComfortStage { Critical=1, Discomfort=2, Awareness=3, Indifference=4 }
public static class ComfortRange {
 public const float Critical=4, Discomfort=12, Awareness=24;
 public static float Multiplier(SpeciesProfile p,Encounter e)=>Math.Clamp(p.ComfortMultiplier*(1+e.Threat*p.ThreatComfortWeight)*(e.InsideTerritory?p.TerritoryComfortMultiplier:1)*(1-e.Familiarity*.75f)*(1-e.Domestication*.75f)*(1+e.OffspringProtection),.1f,10);
 public static ComfortStage Stage(SpeciesProfile p,Encounter e,ComfortStage? previous=null){
 if(previous is ComfortStage old && old!=ComfortStage.Indifference){
 float boundary=old==ComfortStage.Critical?Critical:old==ComfortStage.Discomfort?Discomfort:Awareness;
 var entry=Stage(p,e);
 if(entry>old && e.Distance<=boundary*Multiplier(p,e)*(1+Math.Max(0,p.ComfortExitMargin)))return old;
 }
 float m=Multiplier(p,e);return e.Distance<=Critical*m?ComfortStage.Critical:e.Distance<=Discomfort*m?ComfortStage.Discomfort:e.Distance<=Awareness*m?ComfortStage.Awareness:ComfortStage.Indifference;}
}
public sealed class SpeciesProfile {
 public string Code {get;set;} = "wolf";
 public SocialStructure SocialStructure {get;set;} = SocialStructure.Pack;
 public float MeatHungerRestored {get;set;}=.25f;
 public int HabituationThreshold {get;set;}=20;
 public float ChunkExplorationHours {get;set;}=1;
 public float PermanentShelterQuality {get;set;}=.7f;
 public float MinimumShelter {get;set;}=.35f;
 public float MinimumHabitat {get;set;}=.5f;
 public float PreyPerWolf {get;set;}=2;
 public int HomeSpacePerWolf {get;set;}=3;
 public float ForagingRadius {get;set;}=96;
 public float ExplorationMetersPerHour {get;set;}=120;
 public float WalkSpeed {get;set;}=.02f;
 public float RunSpeed {get;set;}=.045f;
 public float ComfortExitMargin {get;set;}=.25f;
 public int PathRetries {get;set;}=3;
 public float ComfortMultiplier {get;set;}=1;
 public float ThreatComfortWeight {get;set;}=.5f;
 public float TerritoryComfortMultiplier {get;set;}=1.25f;
 public float TerritoryRadius {get;set;}=96; public float HomeRangeRadius {get;set;}=256;
 public float FoodConsumptionPerHour {get;set;}=.025f;
 public float ConspecificAggression {get;set;}=.8f;
 public float TerritorialAggression {get;set;}=.35f;
 public float PredatoryAggression {get;set;}=.9f;
 public float DefensiveAggression {get;set;}=1;
 public float BaseCourage {get;set;}=.15f;
 public float HungerWeight {get;set;}=.4f;
 public float TerritoryWeight {get;set;}=.2f;
 public float HealthWeight {get;set;}=.8f;
 public float SocialSupportWeight {get;set;}=.4f;
 public float ThreatWeight {get;set;}=.9f;
 public float TimeOfDayWeight {get;set;}=.15f;
 public float VisionRange {get;set;}=32;
 public float FieldOfView {get;set;}=200;
 public float SmellRange {get;set;}=16;
 public float HearingRange {get;set;}=48;
 public float NightVision {get;set;}=.65f;
 public string[] PreyCodes {get;set;}=["hare-*","deer-*","sheep-*","goat-*","chicken-*","pig-*","boar-*","rabbit-*"];
}
public sealed class AnimalState {
 public long EntityId {get;set;} public long GroupId {get;set;}
 public float Hunger {get;set;} public float Health {get;set;}=1;
 public double HomeX {get;set;} public double HomeY {get;set;} public double HomeZ {get;set;}
 public bool HasTerritory {get;set;}
 public bool HasFeedingGround {get;set;} public double FoodX {get;set;} public double FoodZ {get;set;}
 public double ShelterX {get;set;} public double ShelterY {get;set;} public double ShelterZ {get;set;}
 public bool HasShelter {get;set;}
 public double? LastUpdateHours {get;set;}
 public void UpdateHunger(SpeciesProfile p,double now) { if(LastUpdateHours is double last) Hunger=Math.Clamp(Hunger+(float)Math.Max(0,now-last)*p.FoodConsumptionPerHour,0,1); LastUpdateHours=now; }
 public void Feed(float nutrition)=>Hunger=Math.Clamp(Hunger-nutrition,0,1);
 double DistanceToRange(double x,double z){double dx=FoodX-HomeX,dz=FoodZ-HomeZ;double t=HasFeedingGround?Math.Clamp(((x-HomeX)*dx+(z-HomeZ)*dz)/Math.Max(.001,dx*dx+dz*dz),0,1):0;return Math.Pow(x-HomeX-t*dx,2)+Math.Pow(z-HomeZ-t*dz,2);}
 public bool Contains(double x,double z,float radius)=>HasTerritory && DistanceToRange(x,z)<=radius*radius;
}
public sealed class Encounter {
 public float Familiarity {get;set;} public float Domestication {get;set;} public float OffspringProtection {get;set;}
 public long TargetId {get;set;} public Relationship Relationship {get;set;}
 public bool InsideTerritory {get;set;} public bool Provoked {get;set;} public bool EscapeAvailable {get;set;}=true;
 public float Threat {get;set;} public float SocialSupport {get;set;} public float TimeOfDaySuitability {get;set;} public float DetectionConfidence {get;set;} public float Distance {get;set;}
}
public readonly record struct Decision(Response Response,Motivation Motivation,float FightScore,float Intensity);
public static class BehaviorController {
 public static (Motivation,float) Aggression(SpeciesProfile p,AnimalState a,Encounter e) => e.Provoked ? (Motivation.Defensive,p.DefensiveAggression) : e.Relationship switch {
 Relationship.GroupMember => (Motivation.None,0), Relationship.PotentialPrey => (Motivation.Predatory,p.PredatoryAggression*a.Hunger), Relationship.Conspecific when e.InsideTerritory => (Motivation.ConspecificTerritorial,p.ConspecificAggression), Relationship.Other when e.InsideTerritory => (Motivation.Territorial,p.TerritorialAggression), _ => (Motivation.None,0) };
 public static Decision Evaluate(SpeciesProfile p,AnimalState a,Encounter e,ComfortStage? stableStage=null) {
 var (m,i)=Aggression(p,a,e);
 float s=Math.Clamp(p.BaseCourage+(a.Health-1)*p.HealthWeight+e.SocialSupport*p.SocialSupportWeight-e.Threat*p.ThreatWeight+e.TimeOfDaySuitability*p.TimeOfDayWeight+(e.InsideTerritory?p.TerritoryWeight:0)+(m==Motivation.Predatory?a.Hunger*p.HungerWeight:0),-1,1);
 var stage=stableStage??ComfortRange.Stage(p,e);
 Response r;
 if(e.Provoked)r=!e.EscapeAvailable||s>=0?Response.Attack:Response.Flee;
 else if(e.DetectionConfidence<.05f||e.Relationship==Relationship.GroupMember)r=Response.Ignore;
 else if(e.Relationship==Relationship.PotentialPrey)r=i>=.2f&&s>=0?Response.Approach:Response.Ignore;
 else if(m==Motivation.None&&e.Threat<.5f)r=Response.Wary;
 else r=stage switch {ComfortStage.Critical=>s>=0&&i>=.2f?Response.Attack:s<0&&e.Threat>=.5f?Response.Flee:Response.Wary,ComfortStage.Discomfort=>s<0?Response.Withdraw:i>=.2f?Response.Approach:Response.Threaten,ComfortStage.Awareness=>Response.Observe,_=>Response.Ignore};
 return new(r,m,s,i);
 }
}
public static class Perception {
 public static float Vision(SpeciesProfile p,Vector3 eye,Vector3 forward,Vector3 target,float light,IEnumerable<float> opacity) {
 var delta=target-eye; float d=delta.Length(); if(p.VisionRange<=0||d>p.VisionRange)return 0; if(d<.001f)return 1; if(forward.LengthSquared()<.001f)return 0;
 if(MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(forward),delta/d),-1,1))*180/MathF.PI>p.FieldOfView/2)return 0;
 float v=1; foreach(float o in opacity) v*=1-Math.Clamp(o,0,1);
 return v*Math.Clamp(light+(1-light)*p.NightVision,0,1)*(1-d/p.VisionRange);
 }
 public static float Smell(SpeciesProfile p,Vector3 animal,Vector3 target,Vector3 wind,float strength,float permeability) {
 var delta=animal-target; float d=delta.Length(),w=wind.Length(); if(d<.001f)return Math.Clamp(strength*permeability,0,1);
 float alignment=w>.001f?Vector3.Dot(wind/w,delta/d):0;
 float strengthWind=Math.Clamp(w,0,1);
 float range=p.SmellRange*(1+strengthWind*(alignment>=0?3*alignment*alignment:-.75f*alignment*alignment));
 return range<=0||d>range?0:Math.Clamp((1-d/range)*strength*permeability,0,1);
 }
 public static float Hearing(SpeciesProfile p,float distance,float noise,float transmission) {float r=p.HearingRange*noise;return r<=0||distance>=r?0:Math.Clamp((1-distance/r)*noise*transmission,0,1);}
 public static readonly IReadOnlyDictionary<string,float> Opacity=new Dictionary<string,float>{{"air",0},{"glass",0},{"shortgrass",.05f},{"tallgrass",.25f},{"bush",.6f},{"leaves",.75f},{"densefoliage",.9f},{"opaque",1}};
}
public interface INutritionProvider { bool TryGetHunger(long entityId,out float hunger); }