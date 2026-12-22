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
 readonly HashSet<(int,int)> explored=new();
 readonly HashSet<(int,int)> inaccessible=new();
 (int X,int Z)? column;
 double progress,lastTick=-1;
 bool permanent,wasSearching;
 int failures,dirX,dirZ;
 public bool Searching=>!permanent;
 static int Chunk(double v)=>(int)Math.Floor(v/32);
 (int,int) Current=>(Chunk(wolf.Pos.X),Chunk(wolf.Pos.Z));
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
 permanent=t.GetBool("permanentHome",a.HasShelter);progress=t.GetDouble("exploreProgress");
 if(t.GetBool("exploreTarget"))column=(t.GetInt("exploreX"),t.GetInt("exploreZ"));
 ReadExplored(t.GetString("exploredColumns",""));
 }
 public void Save(ITreeAttribute t){
 t.SetBool("homeCandidate",candidate!=null);t.SetDouble("homeReady",ready);
 if(candidate!=null){t.SetDouble("candidateX",candidate.X);t.SetDouble("candidateY",candidate.Y);t.SetDouble("candidateZ",candidate.Z);}
 t.SetBool("foodKnown",food!=null);if(food!=null){t.SetDouble("foodX",food.X);t.SetDouble("foodY",food.Y);t.SetDouble("foodZ",food.Z);}
 t.SetFloat("homeQuality",Quality);t.SetFloat("habitatQuality",Habitat);t.SetInt("homeGroupSize",GroupSize);
 t.SetBool("permanentHome",permanent);t.SetDouble("exploreProgress",progress);t.SetBool("exploreTarget",column!=null);
 if(column is {} c){t.SetInt("exploreX",c.X);t.SetInt("exploreZ",c.Z);}
 t.SetString("exploredColumns",string.Join(";",explored.Select(c=>$"{c.Item1},{c.Item2}")));t.SetInt("exploredCount",explored.Count);
 t.SetString("homeSearch",permanent?"Permanent":(a.HasShelter?"Temporary / ":"")+(column==null?"Selecting":Current==column.Value?$"Exploring {progress:0.00}h":"Travelling"));
 }
 void ReadExplored(string value){foreach(var entry in value.Split(';')){var v=entry.Split(',');if(v.Length==2&&int.TryParse(v[0],out int x)&&int.TryParse(v[1],out int z))explored.Add((x,z));}}
 public void Failed(){Destination=null;if(++failures>=3&&column is {} c){inaccessible.Add(c);column=null;progress=0;failures=0;}nextScan=0;}
 public void Arrived(){Destination=null;failures=0;nextScan=0;}
 Vec3d? Point((int X,int Z) c){
 for(int i=0;i<24;i++){
 int x=c.X*32+wolf.World.Rand.Next(2,30),z=c.Z*32+wolf.World.Rand.Next(2,30);
 int oy=(int)Math.Floor(wolf.Pos.Y);
 for(int y=oy+8;y>=oy-8;y--)if(Floor(x,y,z))return new Vec3d(x+.5,y,z+.5);
 }return null;
 }
 public void Update(bool searching){
 double now=wolf.World.Calendar.TotalHours;
 double delta=lastTick<0?0:Math.Clamp(now-lastTick,0,.1);lastTick=now;
 if(searching&&wasSearching&&column is {} active&&Current==active)progress+=delta;
 wasSearching=searching;
 if(permanent||!searching||now<nextScan)return;nextScan=now+.02;
 var nearby=wolf.World.GetEntitiesAround(wolf.Pos.XYZ,p.HomeRangeRadius,p.HomeRangeRadius,e=>e.Alive&&e.Pos.Dimension==wolf.Pos.Dimension&&e is EntityAgent);
 var pack=nearby.Where(e=>e.EntityId!=wolf.EntityId&&a.GroupId!=0&&e is EntityAgent ag&&ag.HerdId==a.GroupId&&e.Code.Path.StartsWith(p.Code)).ToArray();
 GroupSize=1+pack.Length;
 foreach(var member in pack){
 var t=member.WatchedAttributes.GetTreeAttribute(WolfStateBehavior.Key);if(t==null)continue;
 ReadExplored(t.GetString("exploredColumns",""));
 if(t.GetBool("hasShelter")&&(!a.HasShelter||t.GetBool("permanentHome")||t.GetFloat("homeQuality")>Quality)){
 a.ShelterX=a.HomeX=t.GetDouble("shelterX");a.ShelterY=a.HomeY=t.GetDouble("shelterY");a.ShelterZ=a.HomeZ=t.GetDouble("shelterZ");a.HasShelter=a.HasTerritory=true;
 Quality=t.GetFloat("homeQuality");Habitat=t.GetFloat("habitatQuality");permanent=t.GetBool("permanentHome");
 if(t.GetBool("foodKnown"))food=new Vec3d(t.GetDouble("foodX"),t.GetDouble("foodY"),t.GetDouble("foodZ"));CopyFood();if(permanent){Destination=null;return;}
 }}
 if(column is {} done&&progress>=Math.Max(.01,p.ChunkExplorationHours)&&Current==done){
 Assess(done,nearby);explored.Add(done);column=null;progress=0;Destination=null;if(permanent)return;
 }
 if(column is {} shared&&explored.Contains(shared)){column=null;progress=0;Destination=null;}
 if(column==null){
 var cur=Current;
 var options=new List<(int X,int Z)>();
 for(int r=0;r<=4&&options.Count==0;r++)for(int dx=-r;dx<=r;dx++)for(int dz=-r;dz<=r;dz++){
 if(Math.Max(Math.Abs(dx),Math.Abs(dz))!=r)continue;
 var c=(cur.Item1+dx,cur.Item2+dz);
 if(!explored.Contains(c)&&!inaccessible.Contains(c))options.Add(c);
 }
 foreach(var c in options.OrderByDescending(c=>(c.X-cur.Item1)*dirX+(c.Z-cur.Item2)*dirZ+wolf.World.Rand.NextDouble())){
 var point=Point(c);if(point==null){inaccessible.Add(c);continue;}
 dirX=Math.Sign(c.X-cur.Item1);dirZ=Math.Sign(c.Z-cur.Item2);column=c;Destination=point;progress=0;break;
 }
 if(column==null){inaccessible.Clear();nextScan=now+.25;return;}
 }
 if(Destination==null&&column is {} dest){Destination=Point(dest);if(Destination==null)Failed();}
 }
 void Assess((int X,int Z) c,IEnumerable<Entity> nearby){
 var prey=nearby.Where(e=>p.PreyCodes.Any(code=>code.EndsWith("*")?e.Code.Path.StartsWith(code.TrimEnd('*')):e.Code.Path==code)).ToArray();
 int oy=(int)Math.Floor(wolf.Pos.Y);
 float best=-1,bestQuality=0,bestHabitat=0;Vec3d? bestFood=null;candidate=null;
 for(int x=c.X*32+2;x<c.X*32+32;x+=4)for(int z=c.Z*32+2;z<c.Z*32+32;z+=4){
 for(int y=oy+8;y>=oy-8;y--){
 if(!Floor(x,y,z))continue;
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
 if(score>best){best=score;candidate=pos;bestQuality=shelter;bestHabitat=habitat;bestFood=local.OrderBy(e=>e.Pos.XYZ.DistanceTo(pos)).FirstOrDefault()?.Pos.XYZ;}

 break;
 }}
 if(candidate!=null&&(!a.HasShelter||best>.65f*Habitat+.35f*Quality)){
 Quality=bestQuality;Habitat=bestHabitat;food=bestFood;
 a.HomeX=a.ShelterX=candidate.X;a.HomeY=a.ShelterY=candidate.Y;a.HomeZ=a.ShelterZ=candidate.Z;a.HasShelter=a.HasTerritory=true;CopyFood();
 permanent=Quality>=p.PermanentShelterQuality&&Habitat>=p.MinimumHabitat;
 }candidate=null;
 }
 void CopyFood(){if(food!=null){a.HasFeedingGround=true;a.FoodX=food.X;a.FoodZ=food.Z;}}
}
