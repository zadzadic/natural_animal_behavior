using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
namespace NaturalAnimalBehavior;
public sealed class Inspector : GuiDialog, IRenderer {
 readonly ICoreClientAPI api;
 readonly SpeciesProfile profile;
 Entity? target;
 bool locked, visuals;
 System.IO.StreamWriter? log;
 string logStatus="Off";
 long loggedId;
 void StopLog(){try{log?.Dispose();}catch(Exception ex){logStatus=ex.Message;}log=null;}
 bool ToggleLog(){
 if(log!=null){StopLog();logStatus="Saved";Refresh();return true;}
 if(target==null){logStatus="Select a wolf first";Refresh();return true;}
 try{
 var dir=System.IO.Path.Combine(api.GetOrCreateDataPath("Logs"),"NAB");System.IO.Directory.CreateDirectory(dir);
 var name=$"wolf-{target.EntityId}-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.log";
 log=new System.IO.StreamWriter(System.IO.Path.Combine(dir,name)){AutoFlush=true};loggedId=target.EntityId;locked=true;logStatus="Recording "+name;
 }catch(Exception ex){StopLog();logStatus=ex.Message;}
 Refresh();return true;
 }
 float elapsed;
 bool altWasHeld, interactive;
 bool AltHeld => api.Input.KeyboardKeyStateRaw[(int)GlKeys.AltLeft] || api.Input.KeyboardKeyStateRaw[(int)GlKeys.AltRight];
 public override EnumDialogType DialogType => interactive ? EnumDialogType.Dialog : EnumDialogType.HUD;
 public override bool Focusable => interactive;
 public override bool PrefersUngrabbedMouse => false;
 public override bool DisableMouseGrab => interactive;
 public override bool ShouldReceiveMouseEvents()=>IsOpened() && interactive;
 public override bool ShouldReceiveKeyboardEvents()=>IsOpened() && interactive;
 public override string ToggleKeyCombinationCode => null!;
 public double RenderOrder => 0.5;
 public int RenderRange => 256;
 public Inspector(ICoreClientAPI api, SpeciesProfile profile,Action<long> increaseHunger,Action<long,long> setPack):base(api) {
 this.api=api; this.profile=profile;
 var bounds=ElementBounds.Fixed(0,0,420,850).WithAlignment(EnumDialogArea.RightMiddle);
 SingleComposer=api.Gui.CreateCompo("nab-inspector",bounds)
 .AddShadedDialogBG(ElementBounds.Fixed(0,0,420,850))
 .AddDialogTitleBar("NAB Animal Inspector",()=>TryClose())
 .AddDynamicText("Look at a wolf",CairoFont.WhiteSmallText(),ElementBounds.Fixed(12,40,396,625),"info")
 .AddSmallButton("Lock",()=>{locked=!locked; Refresh();return true;},ElementBounds.Fixed(12,675,110,30))
 .AddSmallButton("Visuals",()=>{visuals=!visuals;Refresh();return true;},ElementBounds.Fixed(132,675,110,30))
 .AddSmallButton("Hunger +10",()=>{if(target!=null&&target.Alive)increaseHunger(target.EntityId);return true;},ElementBounds.Fixed(252,675,150,30))
 .AddSmallButton("Start / Stop Log",()=>ToggleLog(),ElementBounds.Fixed(12,715,390,30))
 .AddSmallButton("Pack -1",()=>{if(target!=null)setPack(target.EntityId,Math.Max(0,(target.WatchedAttributes.GetTreeAttribute(WolfStateBehavior.Key)?.GetLong("groupId")??0)-1));return true;},ElementBounds.Fixed(12,755,120,30))
 .AddSmallButton("Pack +1",()=>{if(target!=null)setPack(target.EntityId,(target.WatchedAttributes.GetTreeAttribute(WolfStateBehavior.Key)?.GetLong("groupId")??0)+1);return true;},ElementBounds.Fixed(142,755,120,30))
 .AddSmallButton("Solo",()=>{if(target!=null)setPack(target.EntityId,0);return true;},ElementBounds.Fixed(272,755,130,30))
 .AddTextInput(ElementBounds.Fixed(12,795,250,30),null,CairoFont.WhiteSmallText(),"packId")
 .AddSmallButton("Set Pack",()=>{if(target!=null&&long.TryParse(SingleComposer.GetTextInput("packId").GetText(),out long id)&&id>=0)setPack(target.EntityId,id);return true;},ElementBounds.Fixed(272,795,130,30))
 .Compose();
 api.Event.RegisterRenderer(this,EnumRenderStage.Opaque,"nab-inspector");
 }
 void Refresh(){
 if(!locked && !interactive) {
 var candidate=api.World.Player?.CurrentEntitySelection?.Entity;
 target=candidate?.Code?.Path.StartsWith("wolf")==true?candidate:null;
 }
 if(target!=null && (!target.Alive || api.World.GetEntityById(target.EntityId)==null)){target=null;locked=false;}
 var health=target?.WatchedAttributes.GetTreeAttribute("health");
 string info=target==null?"Look at a wolf":$"{target.Code.Path} | ID {target.EntityId}\nHealth: {health?.GetFloat("currenthealth") ?? 0:0.0}/{health?.GetFloat("maxhealth") ?? 0:0.0}\nVision: {profile.VisionRange} m | Hearing: {profile.HearingRange} m\nSmell: {profile.SmellRange} m";
 var state=target?.WatchedAttributes.GetTreeAttribute(WolfStateBehavior.Key);
 if(state!=null)info+=$"\nHunger: {state.GetFloat("hunger"):P0}\nGroup: {state.GetLong("groupId")}\nHome: {state.GetDouble("homeX"):0}, {state.GetDouble("homeY"):0}, {state.GetDouble("homeZ"):0}\nShelter: {(state.GetBool("hasShelter")?"Assigned":"Unassigned")}\nLast aggressor: {state.GetLong("lastAggressor")}";
 if(state!=null)info+=$"\nHome search: {state.GetString("homeSearch")} | Pack: {state.GetInt("homeGroupSize")}\nExplored columns: {state.GetInt("exploredCount")}\nHunt: {state.GetString("huntStatus")}\nShelter: {state.GetFloat("homeQuality"):P0} | Habitat: {state.GetFloat("habitatQuality"):P0}";
 else if(target!=null)info+="\nNAB state unavailable";
 
 if(state!=null)info+="\nSelected: "+state.GetString("activeDecision","None")+"\nObjective: "+state.GetString("objective","Routine")+"\nExecution: "+state.GetString("execution","Unknown")+"\nTransition: "+state.GetString("transition","None")+"\nPath failures: "+state.GetInt("pathFailures")+"\nUtility alternatives:\n"+state.GetString("decisionSummary","None");
 if(state!=null)info+="\nContacts (sight/smell/hearing):\n"+state.GetString("contactSummary","None");
 if(log!=null){
 try{
 if(target==null||target.EntityId!=loggedId){log.WriteLine("Target unavailable or changed; recording stopped");StopLog();logStatus="Saved (target lost)";}
 else{
 log.WriteLine($"--- {DateTime.UtcNow:O} | game hours {api.World.Calendar.TotalHours:0.000} | position {target.Pos.X:0.00},{target.Pos.Y:0.00},{target.Pos.Z:0.00} ---");
 log.WriteLine(info);
 if(state!=null){
 log.WriteLine($"Objective seconds: {state.GetFloat("objectiveSeconds"):0.0}");
 log.WriteLine(state.GetString("meleeDebug","No melee diagnostics"));
 log.WriteLine("Recent server events (sequence numbers; repeated snapshots):");
 log.WriteLine(state.GetString("meleeEvents",""));
 }
 }
 }catch(Exception ex){StopLog();logStatus="Log error: "+ex.Message;}
 }
 SingleComposer.GetDynamicText("info").SetNewText(info+$"\nLock: {(locked?"ON":"OFF")} | Visuals: {(visuals?"ON":"OFF")}\nAlt: {(interactive?"Interaction":"Gameplay")}\nLog: {logStatus}");
 }
 public override void OnGuiOpened(){base.OnGuiOpened();Refresh();}
 public override void OnGuiClosed(){StopLog();logStatus="Off";base.OnGuiClosed();target=null;locked=false;altWasHeld=false;interactive=false;}
 public void OnRenderFrame(float dt,EnumRenderStage stage){
 if(!IsOpened())return;
 bool alt=AltHeld;
 if(alt!=altWasHeld){
 altWasHeld=alt;
 if(alt){
 interactive=!interactive;
 if(interactive)api.Gui.RequestFocus(this);
 else UnFocus();
 }
 }
 elapsed+=dt;if(elapsed>=1){elapsed=0;Refresh();}
 if(!visuals||target==null)return;
 var p=target.Pos; var origin=p.AsBlockPos;
 float x=(float)(p.X-origin.X),y=(float)(p.Y-origin.Y)+0.7f,z=(float)(p.Z-origin.Z);
 var wind=api.World.BlockAccessor.GetWindSpeedAt(p.XYZ);
 void Line(double ax,double ay,double az,double bx,double by,double bz,int color){
 api.Render.RenderLine(origin,x+(float)ax,y+(float)ay,z+(float)az,x+(float)bx,y+(float)by,z+(float)bz,color);
 }
 void Sphere(double radius,int color,double wx=0,double wz=0){
 for(int plane=0;plane<3;plane++)for(int i=0;i<24;i++){
 double a=i*Math.PI/12,b=(i+1)*Math.PI/12;
 (double,double,double) Point(double t){double c=radius*Math.Cos(t),s=radius*Math.Sin(t);return plane==0?(c+wx,0,s+wz):plane==1?(c+wx,s,wz):(wx,c,s+wz);}
 var u=Point(a);var v=Point(b);Line(u.Item1,u.Item2,u.Item3,v.Item1,v.Item2,v.Item3,color);
 }}
 Sphere(profile.HearingRange,unchecked((int)0xff4080ff));
 double wx=wind.X,wz=wind.Z,wm=Math.Sqrt(wx*wx+wz*wz),ws=Math.Clamp(wm,0,1);
 double Radius(double a){double alignment=wm>0.001?(-wx*Math.Sin(a)-wz*Math.Cos(a))/wm:0;return profile.SmellRange*(1+ws*(alignment>=0?3*alignment*alignment:-.75*alignment*alignment));}
 for(int i=0;i<48;i++){double a=i*Math.PI/24,b=(i+1)*Math.PI/24,ra=Radius(a),rb=Radius(b);Line(Math.Sin(a)*ra,0,Math.Cos(a)*ra,Math.Sin(b)*rb,0,Math.Cos(b)*rb,unchecked((int)0xffffb040));}
 double yaw=p.Yaw, half=profile.FieldOfView*Math.PI/360, range=profile.VisionRange;
 int green=unchecked((int)0xff40ff60);
 for(int i=0;i<24;i++){double a=yaw-half+2*half*i/24,b=yaw-half+2*half*(i+1)/24;Line(Math.Sin(a)*range,0,Math.Cos(a)*range,Math.Sin(b)*range,0,Math.Cos(b)*range,green);}
 foreach(double a in new[]{yaw-half,yaw+half})Line(0,0,0,Math.Sin(a)*range,0,Math.Cos(a)*range,green);
 }
 public override void Dispose(){StopLog();api.Event.UnregisterRenderer(this,EnumRenderStage.Opaque);base.Dispose();}
}
