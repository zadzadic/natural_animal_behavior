using Vintagestory.API.Common;
using Vintagestory.API.Server;
namespace NaturalAnimalBehavior;
public sealed class NabModSystem : ModSystem {
 public SpeciesProfile Wolf {get;private set;}=new();
 public override void StartServerSide(ICoreServerAPI api) {
 Wolf=api.LoadModConfig<SpeciesProfile>("naturalanimalbehavior-wolf.json") ?? new SpeciesProfile();
 api.StoreModConfig(Wolf,"naturalanimalbehavior-wolf.json");
 api.Logger.Notification("NAB 0.1.0 framework loaded; vanilla AI unchanged.");
 }
}