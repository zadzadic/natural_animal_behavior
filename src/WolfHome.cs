using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
namespace NaturalAnimalBehavior;
public sealed class WolfHome {
 readonly Entity wolf; readonly SpeciesProfile p; readonly AnimalState a;
 readonly HashSet<(int,int,int)> rejected=new();
 public Vec3d? Destination {get;private set;}
 public float Quality {get;private set;}
 public float Habitat {get;private set;}
 public int GroupSize {get;private set;}=1;
 double nextScan, ready;
 Vec3d? candidate, food;
 public WolfHome(Entity wolf,SpeciesProfile p,AnimalState a){this.wolf=wolf;this.p=p;this.a=a;}
 Block? BlockAt(int x,int y,int z){
 var pos=new BlockPos(x,y,z,wolf.Pos.Dimension);
 var ba=wolf.World.BlockAccessor;
 return ba.GetChunkAtBlockPos(pos)==null?null:ba.GetBlock(pos);
 }
 static bool Solid(Block? b)=>b?.CollisionBoxes?.Length>0;
 static bool Dry(Block? b)=>b!=null&&!b.Code.Path.Contains("water")&&!b.Code.Path.Contains("lava");
 bool Open(int x,int y,int z){var b=BlockAt(x,y,z);return Dry(b)&&!Solid(b);}
 bool Floor(int x,int y,int z)=>Solid(BlockAt(x,y-1,z))&&Open(x,y,z)&&Open(x,y+1,z);
 public void Restore(ITreeAttribute t){
 if(t.GetBool("homeCandidate")){candidate=new Vec3d(t.GetDouble("candidateX"),t.GetDouble("candidateY"),t.GetDouble("candidateZ"));ready=t.GetDouble("homeReady");Quality=t.GetFloat("homeQuality");Habitat=t.GetFloat("habitatQuality");}
 if(t.GetBool("foodKnown"))food=new Vec3d(t.GetDouble("foodX"),t.GetDouble("foodY"),t.GetDouble("foodZ"));
 if(a.HasShelter)CopyFood();
 }
 public void Save(ITreeAttribute t){
 t.SetBool("homeCandidate",candidate!=null);t.SetDouble("homeReady",ready);
 if(candidate!=null){t.SetDouble("candidateX",candidate.X);t.SetDouble("candidateY",candidate.Y);t.SetDouble("candidateZ",candidate.Z);}
 t.SetBool("foodKnown",food!=null);if(food!=null){t.SetDouble("foodX",food.X);t.SetDouble("foodY",food.Y);t.SetDouble("foodZ",food.Z);}
 t.SetFloat("homeQuality",Quality);t.SetFloat("habitatQuality",Habitat);t.SetInt("homeGroupSize",GroupSize);
 t.SetString("homeSearch",a.HasShelter?"Established":candidate!=null?"Investigating":"Exploring");
 }
 public void Failed(){if(Destination!=null)rejected.Add(((int)Math.Floor(Destination.X),(int)Math.Floor(Destination.Y),(int)Math.Floor(Destination.Z)));candidate=null;Destination=null;nextScan=0;}
 public void Arrived(){Destination=null;nextScan=0;}
 public void Update(){
 if(a.HasShelter)return;
 double now=wolf.World.Calendar.TotalHours;
 if(now<nextScan)return;nextScan=now+.02;
 var nearby=wolf.World.GetEntitiesAround(wolf.Pos.XYZ,p.HomeRangeRadius,p.HomeRangeRadius,e=>e.Alive&&e.Pos.Dimension==wolf.Pos.Dimension&&e is EntityAgent);
 var pack=nearby.Where(e=>e.EntityId!=wolf.EntityId&&a.GroupId!=0&&e is EntityAgent ag&&ag.HerdId==a.GroupId&&e.Code.Path.StartsWith(p.Code)).ToArray();
 GroupSize=1+pack.Length;
 foreach(var member in pack){
 var t=member.WatchedAttributes.GetTreeAttribute(WolfStateBehavior.Key);
 if(t?.GetBool("hasShelter")==true){
 a.ShelterX=a.HomeX=t.GetDouble("shelterX");a.ShelterY=a.HomeY=t.GetDouble("shelterY");a.ShelterZ=a.HomeZ=t.GetDouble("shelterZ");a.HasShelter=a.HasTerritory=true;
 if(t.GetBool("foodKnown"))food=new Vec3d(t.GetDouble("foodX"),t.GetDouble("foodY"),t.GetDouble("foodZ"));CopyFood();Destination=null;return;
 }}
 if(candidate!=null){
 Destination=candidate;
 if(wolf.Pos.XYZ.DistanceTo(candidate)<2&&!Floor((int)Math.Floor(candidate.X),(int)Math.Floor(candidate.Y),(int)Math.Floor(candidate.Z))){Failed();return;}
 if(now>=ready&&wolf.Pos.XYZ.DistanceTo(candidate)<2&&Floor((int)Math.Floor(candidate.X),(int)Math.Floor(candidate.Y),(int)Math.Floor(candidate.Z))){
 a.HomeX=a.ShelterX=candidate.X;a.HomeY=a.ShelterY=candidate.Y;a.HomeZ=a.ShelterZ=candidate.Z;a.HasShelter=a.HasTerritory=true;CopyFood();candidate=null;Destination=null;
 }return;
 }
 var prey=nearby.Where(e=>p.PreyCodes.Any(c=>c.EndsWith("*")?e.Code.Path.StartsWith(c.TrimEnd('*')):e.Code.Path==c)).ToArray();
 int ox=(int)Math.Floor(wolf.Pos.X),oy=(int)Math.Floor(wolf.Pos.Y),oz=(int)Math.Floor(wolf.Pos.Z);
 float best=-1;Vec3d? bestFood=null;
 for(int i=0;i<32;i++){
 int x=ox+wolf.World.Rand.Next(-16,17),z=oz+wolf.World.Rand.Next(-16,17);
 for(int y=oy+4;y>=oy-4;y--){
 if(rejected.Contains((x,y,z))||!Floor(x,y,z))continue;
 int space=0,cover=0,conceal=0;
 for(int dx=-2;dx<=2;dx++)for(int dz=-2;dz<=2;dz++){
 if(Floor(x+dx,y,z+dz))space++;
 for(int h=2;h<=5;h++){var b=BlockAt(x+dx,y+h,z+dz);if(b==null)break;if(Solid(b)||b.Code.Path.Contains("leaves")){cover++;break;}}
 }
 if(space<GroupSize*p.HomeSpacePerWolf)continue;
 foreach(var d in new[]{(-1,0),(1,0),(0,-1),(0,1)})for(int n=1;n<=3;n++){var b=BlockAt(x+d.Item1*n,y+1,z+d.Item2*n);if(Solid(b)||b?.Code.Path.Contains("leaves")==true||b?.Code.Path.Contains("bush")==true){conceal++;break;}}
 var pos=new Vec3d(x+.5,y,z+.5);
 var local=prey.Where(e=>e.Pos.XYZ.DistanceTo(pos)<=p.ForagingRadius).ToArray();
 float habitat=Math.Clamp(local.Length/(Math.Max(.1f,p.PreyPerWolf)*GroupSize),0,1);
 if(habitat<p.MinimumHabitat)continue;
 float shelter=.6f*cover/25f+.4f*conceal/4f;
 if(shelter<p.MinimumShelter)continue;
 float score=.65f*habitat+.35f*shelter;
 if(score>best){best=score;candidate=pos;Quality=shelter;Habitat=habitat;bestFood=local.OrderBy(e=>e.Pos.XYZ.DistanceTo(pos)).FirstOrDefault()?.Pos.XYZ;}
 break;
 }}
 if(candidate!=null){food=bestFood;ready=now+wolf.Pos.XYZ.DistanceTo(candidate)*1.5/Math.Max(1,p.ExplorationMetersPerHour)+.25*Math.Sqrt(GroupSize)/Math.Max(.05,Quality);Destination=candidate;return;}
 if(Destination!=null)return;
 for(int i=0;i<16;i++){
 int x=ox+wolf.World.Rand.Next(-32,33),z=oz+wolf.World.Rand.Next(-32,33);
 for(int y=oy+5;y>=oy-5;y--)if(!rejected.Contains((x,y,z))&&Floor(x,y,z)){Destination=new Vec3d(x+.5,y,z+.5);return;}
 }
 }
 void CopyFood(){if(food!=null){a.HasFeedingGround=true;a.FoodX=food.X;a.FoodZ=food.Z;}}
}
