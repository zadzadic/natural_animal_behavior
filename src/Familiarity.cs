using Vintagestory.API.Server;
using System.Text.Json;
namespace NaturalAnimalBehavior;
public sealed class Familiarity {
 readonly Dictionary<string,int> scores;
 public Familiarity(ICoreServerAPI api){
 var bytes=api.WorldManager.SaveGame.GetData("nab-familiarity");
 scores=bytes==null?new():JsonSerializer.Deserialize<Dictionary<string,int>>(bytes)??new();
 api.Event.GameWorldSave+=()=>api.WorldManager.SaveGame.StoreData("nab-familiarity",JsonSerializer.SerializeToUtf8Bytes(scores));
 }
 static string Key(long wolf,string player)=>$"w:{wolf}:{player}";
 static string Pack(long pack,string player)=>$"p:{pack}:{player}";
 static string Contribution(long wolf,long pack,string player)=>$"c:{wolf}:{pack}:{player}";
 int Get(string k)=>scores.GetValueOrDefault(k);
 public int Individual(long wolf,string player)=>Get(Key(wolf,player));
 public int Effective(long wolf,long pack,string player)=>Individual(wolf,player)+(pack==0?0:Math.Max(0,Get(Pack(pack,player))-Get(Contribution(wolf,pack,player)))/5);
 public void Record(long wolf,long pack,string player,bool peaceful){
 int delta=peaceful?1:-5;
 string k=Key(wolf,player);scores[k]=Math.Clamp(Get(k)+delta,-100,100);
 if(pack!=0){string c=Contribution(wolf,pack,player),p=Pack(pack,player);int change=Math.Clamp(Get(c)+delta,-100,100)-Get(c);scores[c]=Get(c)+change;scores[p]=Get(p)+change;}
 }
}
