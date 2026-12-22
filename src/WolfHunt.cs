using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
namespace NaturalAnimalBehavior;
public sealed class WolfHunt {
 readonly Entity wolf; readonly AnimalState state; readonly SpeciesProfile p;
 public Entity? Target {get;private set;}
 public Vec3d? Destination {get;private set;}
 public bool Pursuing {get;private set;}
 public bool Searching {get;private set;}
 public string Status {get;private set;}="Idle";
 long started,chase,cooldown,lastTarget,lastDetected; Vec3d? origin;
 public WolfHunt(Entity wolf,AnimalState state,SpeciesProfile p){this.wolf=wolf;this.state=state;this.p=p;}
 static BlockDropItemStack[] Drops(Entity e){
 var harvest=e.GetBehavior<EntityBehaviorHarvestable>();
 return harvest==null?Array.Empty<BlockDropItemStack>():typeof(EntityBehaviorHarvestable).GetField("jsonDrops",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)?.GetValue(harvest) as BlockDropItemStack[]??Array.Empty<BlockDropItemStack>();
 }
 static object? Member(object? o,string name){
 if(o==null)return null;
 var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic;
 return o.GetType().GetField(name,flags)?.GetValue(o)??o.GetType().GetProperty(name,flags)?.GetValue(o);
 }
 static string DropCode(BlockDropItemStack drop)=>Member(drop,"Code")?.ToString()??"";
 public static double Size(Entity e){
 double size=1;
 foreach(var drop in Drops(e)){
 var code=DropCode(drop);
 if(!code.Contains("hide"))continue;
 size=Math.Max(size,code.Contains("huge")?8:code.Contains("large")?4:code.Contains("medium")?2:1);
 }
 return size;
 }
 static bool IsMeat(string code)=>code.Contains("meat")||code.Contains("poultry");
 public static float MeatYield(Entity e){
 double total=0;
 foreach(var drop in Drops(e)){
 if(!IsMeat(DropCode(drop)))continue;
 var quantity=Member(drop,"Quantity");
 var avg=Member(quantity,"avg")??Member(quantity,"Avg");
 if(avg is IConvertible value)total+=Math.Max(0,value.ToDouble(System.Globalization.CultureInfo.InvariantCulture));
 else total+=1;
 }
 return (float)total;
 }
 public static float AttackDamage(Entity e){
 var ai=e.GetBehavior<EntityBehaviorTaskAI>();
 var manager=ai==null?null:Member(ai,"TaskManager");
 var tasks=Member(manager,"AllTasks")??Member(manager,"tasks");
 float max=0;
 if(tasks is System.Collections.IEnumerable list)foreach(var task in list){
 if(task==null||!task.GetType().Name.Contains("MeleeAttack"))continue;
 var damage=Member(task,"damage")??Member(Member(task,"Config"),"Damage");
 if(damage is IConvertible value)max=Math.Max(max,value.ToSingle(System.Globalization.CultureInfo.InvariantCulture));
 }
 return max;
 }
 public static bool Eligible(Entity wolf,Entity e,SpeciesProfile p){
 if(e is not EntityAgent||e is EntityPlayer||e.EntityId==wolf.EntityId||e.Code.Path.StartsWith(p.Code)||e.GetBehavior<EntityBehaviorHarvestable>()==null||(wolf.GetBehavior<WolfStateBehavior>()?.Hunger<1f&&MeatYield(e)<=0))return false;
 return Size(e)<=Capacity(wolf,e.EntityId,p);
 }
 static double Capacity(Entity wolf,long target,SpeciesProfile p){
 double capacity=Size(wolf);
 if(wolf is EntityAgent w&&w.HerdId!=0){
 foreach(var member in wolf.World.GetEntitiesAround(wolf.Pos.XYZ,64,64,m=>m.Alive&&m.EntityId!=wolf.EntityId&&m.Pos.Dimension==wolf.Pos.Dimension&&m is EntityAgent ag&&ag.HerdId==w.HerdId&&m.Code.Path.StartsWith(p.Code))){
 var behavior=member.GetBehavior<WolfStateBehavior>();
 if(behavior!=null&&behavior.Hunt.CanJoin(target))capacity+=Size(member);
 }
 }
 return capacity;
 }
 public float Reward(Entity prey)=>Math.Clamp(MeatYield(prey)/(float)Math.Max(1,Math.Ceiling(Size(prey)/Math.Max(1,Size(wolf))))/6f,0,2);
 public float Risk(Entity prey){
 var health=wolf.WatchedAttributes.GetTreeAttribute("health")?.GetFloat("currenthealth")??15;
 return AttackDamage(prey)/Math.Max(1,health)*(1-state.Hunger*state.Hunger);
 }
 public bool CanJoin(long targetId)=>wolf.World.ElapsedMilliseconds>=cooldown&&available&&(targetId==0||Target==null||Target.EntityId==targetId);
 bool available=true;
 public void End(){if(Target!=null)lastTarget=Target.EntityId;Target=null;Destination=null;Pursuing=false;cooldown=wolf.World.ElapsedMilliseconds+(long)(60000-45000*state.Hunger);}
 public IEnumerable<long> SharedTargets()=>wolf.World.GetEntitiesAround(wolf.Pos.XYZ,64,64,e=>e.Alive&&e.EntityId!=wolf.EntityId&&e.Pos.Dimension==wolf.Pos.Dimension&&e is EntityAgent ag&&state.GroupId!=0&&ag.HerdId==state.GroupId&&e.Code.Path.StartsWith(p.Code)).Select(e=>e.GetBehavior<WolfStateBehavior>()?.Hunt.Target).Where(e=>e!=null&&e.Alive).Select(e=>e!.EntityId).Distinct();
 public float CooperationBenefit(long id)=>SharedTargets().Contains(id)?.65f:0;
 public void Update(WolfPerception senses,Goal goal,long selectedTarget){
 long now=wolf.World.ElapsedMilliseconds;
 Searching=false;available=goal is Goal.AcquireFood or Goal.SearchFood or Goal.Routine or Goal.Explore;
 if(goal is not (Goal.AcquireFood or Goal.SearchFood)&&Target==null){Status="Other objective";return;}
 var pack=wolf.World.GetEntitiesAround(wolf.Pos.XYZ,64,64,e=>e.Alive&&e.Pos.Dimension==wolf.Pos.Dimension&&e is EntityAgent ag&&state.GroupId!=0&&ag.HerdId==state.GroupId&&e.Code.Path.StartsWith(p.Code)).Append(wolf).DistinctBy(e=>e.EntityId).OrderBy(e=>e.EntityId).ToArray();
 if(Target!=null&&!Target.Alive){Feed(Target,pack);End();return;}
 if(goal is not (Goal.AcquireFood or Goal.SearchFood)){if(Target!=null){Target=null;Destination=null;Pursuing=false;}Status="Other objective";return;}
 if(Target!=null&&Target.EntityId!=selectedTarget){Target=null;Destination=null;Pursuing=false;}
 if(Target==null){
 var shared=pack.Select(e=>e.GetBehavior<WolfStateBehavior>()?.Hunt.Target).FirstOrDefault(e=>e!=null&&e.Alive);
 if(now<cooldown){Status="Recovery";return;}

 Target=selectedTarget==0?null:wolf.World.GetEntityById(selectedTarget);
 if(Target==null){lastTarget=0;Searching=true;Status="Searching: no detected eligible prey";if(Destination==null||wolf.Pos.XYZ.DistanceTo(Destination)<2||now-started>10000){double a=wolf.World.Rand.NextDouble()*Math.PI*2;Destination=new Vec3d(wolf.Pos.X+16*Math.Cos(a),wolf.Pos.Y,wolf.Pos.Z+16*Math.Sin(a));started=now;}return;}
 started=lastDetected=now;origin=wolf.Pos.XYZ;Pursuing=false;
 }
 if(!Eligible(wolf,Target,p)){End();Status="Prey exceeds available pack size";return;}
 if(now-started>60000+120000*state.Hunger||origin!.DistanceTo(wolf.Pos.XYZ)>100+150*state.Hunger||Pursuing&&now-chase>30000+90000*state.Hunger){End();Status="Pursuit effort limit";return;}
 if(!senses.TryPosition(Target.EntityId,out var target,out bool detected)){End();Status="Prey memory lost";return;}
 if(detected)lastDetected=now;
 if(now-lastDetected>15000+15000*state.Hunger){End();Status="Prey contact lost";return;}
 if(!Pursuing){
 var participants=pack.Where(e=>e.EntityId==wolf.EntityId||e.GetBehavior<WolfStateBehavior>()?.Hunt.Target?.EntityId==Target.EntityId).ToArray();
 int index=Array.FindIndex(participants,e=>e.EntityId==wolf.EntityId);
 double angle=2*Math.PI*index/participants.Length;
 Destination=participants.Length==1?target:new Vec3d(target.X+12*Math.Cos(angle),target.Y,target.Z+12*Math.Sin(angle));
 bool ready=participants.Length==1?wolf.Pos.XYZ.DistanceTo(target)<8&&(pack.Length==1||now-started>3000):participants.Select((e,i)=>e.Pos.XYZ.DistanceTo(new Vec3d(target.X+12*Math.Cos(2*Math.PI*i/participants.Length),target.Y,target.Z+12*Math.Sin(2*Math.PI*i/participants.Length)))<=4).Count(v=>v)>=Math.Max(2,(participants.Length+1)/2);
 if(ready||now-started>15000||Math.Abs(Target.Pos.Motion.X)+Math.Abs(Target.Pos.Motion.Z)>.08||participants.Any(e=>e.GetBehavior<WolfStateBehavior>()?.Hunt.Pursuing==true)){Pursuing=true;chase=now;}
 }
 if(Pursuing)Destination=target;
 Status=$"{(Pursuing?"Pursuing":"Encircling / approaching")} {Target.Code.Path} #{Target.EntityId}";
 }
 void Feed(Entity prey,Entity[] pack){
 var harvest=prey.GetBehavior<EntityBehaviorHarvestable>();if(harvest==null)return;
 // Generate the native configured drops once, without a player-specific loot bonus.
 if(!harvest.DropsGenerated){
 var field=typeof(EntityBehaviorHarvestable).GetField("jsonDrops",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
 if(field?.GetValue(harvest) is not BlockDropItemStack[] drops)return;
 var stacks=new List<ItemStack>();
 foreach(var drop in drops){
 if(drop.Tool!=null)continue;
 drop.Resolve(prey.World,"NAB hunt",prey.Code);
 var stack=drop.GetNextItemStack(harvest.AnimalWeight);
 if(stack!=null&&stack.StackSize>0)stacks.Add(stack);
 if(drop.LastDrop&&stack!=null)break;
 }
 if(harvest.Inventory is InventoryGeneric inv)inv.AddSlots(Math.Max(0,stacks.Count-inv.Count));
 for(int i=0;i<stacks.Count&&i<harvest.Inventory.Count;i++){harvest.Inventory[i].Itemstack=stacks[i];harvest.Inventory[i].MarkDirty();}
 harvest.DropsGenerated=true;
 }
 var eaters=pack.Where(e=>e.Pos.XYZ.DistanceTo(prey.Pos.XYZ)<=16&&e.GetBehavior<WolfStateBehavior>()?.Hunt.Target?.EntityId==prey.EntityId).Select(e=>e.GetBehavior<WolfStateBehavior>()!).ToArray();
 if(eaters.Length==0)return;
 for(int i=0;i<harvest.Inventory.Count;i++){
 var slot=harvest.Inventory[i];if(slot.Itemstack is not {} stack||!IsMeat(stack.Collectible.Code.Path))continue;
 while(stack.StackSize>0){
 var eater=eaters.OrderByDescending(e=>e.Hunger).FirstOrDefault(e=>e.Hunger>.001f);if(eater==null)break;
 eater.Feed(p.MeatHungerRestored);stack.StackSize--;
 }
 if(stack.StackSize<=0)slot.Itemstack=null;slot.MarkDirty();
 }
 }
}
