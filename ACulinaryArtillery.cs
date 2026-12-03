using ACulinaryArtillery.Util;
using HarmonyLib;
using System.Reflection;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using Vintagestory.Client.NoObf;

namespace ACulinaryArtillery
{
    public class ACulinaryArtillery : ModSystem
    {
        private ICoreServerAPI? sapi;
        private static Harmony? harmony;
        public static ILogger? Logger;

        public override void Start(ICoreAPI api)
        {
            api.RegisterBlockClass("BlockMeatHooks", typeof(BlockMeatHooks));
            api.RegisterBlockClass("BlockBottleRack", typeof(BlockBottleRack));
            api.RegisterBlockClass("BlockMixingBowl", typeof(BlockMixingBowl));
            api.RegisterBlockClass("BlockBottle", typeof(BlockBottle));
            api.RegisterBlockClass("BlockSpile", typeof(BlockSpile));
            api.RegisterBlockClass("BlockSaucepan", typeof(BlockSaucepan));
            api.RegisterBlockClass("BlockStoppableContainer", typeof(BlockStoppableContainer));
            api.RegisterBlockClass("BlockSliceable", typeof(BlockSliceable));
            api.RegisterBlockClass("BlockExpandedLinen", typeof(BlockExpandedLinen));
            api.RegisterBlockClass("BlockExpandedCheeseCurdsBundle", typeof(BlockExpandedCheeseCurdsBundle));

            api.RegisterBlockEntityClass("MeatHooks", typeof(BlockEntityMeatHooks));
            api.RegisterBlockEntityClass("BottleRack", typeof(BlockEntityBottleRack));
            api.RegisterBlockEntityClass("MixingBowl", typeof(BlockEntityMixingBowl));
            api.RegisterBlockEntityClass("Spile", typeof(BlockEntitySpile));
            api.RegisterBlockEntityClass("Saucepan", typeof(BlockEntitySaucepan));
            api.RegisterBlockEntityClass("ExpandedOven", typeof(BlockEntityExpandedOven));
            api.RegisterBlockEntityClass("Sliceable", typeof(BlockEntitySliceable));
            api.RegisterBlockEntityClass("ExpandedCheeseCurdsBundle", typeof(BlockEntityExpandedCheeseCurdsBundle));

            api.RegisterItemClass("ExpandedRawFood", typeof(ItemExpandedRawFood));
            api.RegisterItemClass("ExpandedFood", typeof(ItemExpandedFood));
            api.RegisterItemClass("ExpandedLiquid", typeof(ItemExpandedLiquid));
            api.RegisterItemClass("ExpandedDough", typeof(ItemExpandedDough));
            api.RegisterItemClass("Sliceable", typeof(ItemSliceable));

            api.RegisterCollectibleBehaviorClass("EggCrack", typeof(CollectibleBehaviorEggCrack));

            // Load the existing config file, or create a default config
            try
            {
                var Config = api.LoadModConfig<ACulinaryArtilleryConfig>("aculinaryartillery.json");
                if (Config != null)
                {
                    api.Logger.Notification("Mod config successfully loaded.");
                    ACulinaryArtilleryConfig.Current = Config;
                }
                else
                {
                    api.Logger.Notification("No mod config file found. Falling back to default settings.");
                }
            }
            catch
            {
                api.Logger.Error("Failed to load mod config file. Falling back to default settings.");
            }
            finally
            {
                api.StoreModConfig(ACulinaryArtilleryConfig.Current, "aculinaryartillery.json");
            }

            Logger = api.Logger;

            api.Network
                .RegisterChannel("acaconfig")
                .RegisterMessageType<ACulinaryArtilleryConfig>();

            if (harmony is null)
            {
                harmony = new Harmony("com.jakecool19.efrecipes.cookingoverhaul");
                harmony.PatchAll(Assembly.GetExecutingAssembly());
            }
        }

        public override void StartClientSide(ICoreClientAPI api)
        {
            api.Network
                .GetChannel("acaconfig")
                .SetMessageHandler<ACulinaryArtilleryConfig>((config) => { ACulinaryArtilleryConfig.Current = config; });

            var meatHookTransformConfig = new TransformConfig
            {
                AttributeName = "meatHookTransform",
                Title = "On Meathook"
            };
            GuiDialogTransformEditor.extraTransforms.Add(meatHookTransformConfig);
        }

        private void updateClientConfig(ACulinaryArtilleryConfig config)
        {
            ACulinaryArtilleryConfig.Current = config;
        }

        public override void StartServerSide(ICoreServerAPI api)
        {
            sapi = api;
            api.Event.PlayerJoin += PlayerJoin;
        }

        public void PlayerJoin(IServerPlayer player)
        {
            sapi?.Network
                .GetChannel("acaconfig")
                .SendPacket(ACulinaryArtilleryConfig.Current, player);
        }

        public override void Dispose()
        {
            Logger?.Debug("Unpatching harmony methods");
            harmony?.UnpatchAll(harmony.Id);
            harmony = null;
        }

        internal static void LogError(string message)
        {
            Logger?.Error("(ACulinaryArtillery): {0}", message);
        }
    }
}
