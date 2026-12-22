using Vintagestory.API.Common;
using Vintagestory.API.Client;
using Vintagestory.API.Server;
namespace NaturalAnimalBehavior;
public sealed class NabModSystem : ModSystem {
 public SpeciesProfile Wolf {get;private set;}=new();
 Inspector? inspector;
 public override void StartClientSide(ICoreClientAPI api) {
 Wolf=api.LoadModConfig<SpeciesProfile>("naturalanimalbehavior-wolf.json") ?? new SpeciesProfile();
 api.RegisterCommand("nab","Natural Animal Behavior inspector","inspect",(group,args)=>{
 if(args.PopWord()!="inspect")return;
 inspector ??= new Inspector(api,Wolf);
 if(inspector.IsOpened())inspector.TryClose();else inspector.TryOpen(false);
 });
 }
 public override void Dispose(){inspector?.Dispose();base.Dispose();}
 public override void StartServerSide(ICoreServerAPI api) {
 Wolf=api.LoadModConfig<SpeciesProfile>("naturalanimalbehavior-wolf.json") ?? new SpeciesProfile();
 api.StoreModConfig(Wolf,"naturalanimalbehavior-wolf.json");
 api.Logger.Notification("NAB 0.2.0 framework loaded; vanilla AI unchanged.");
 }
}