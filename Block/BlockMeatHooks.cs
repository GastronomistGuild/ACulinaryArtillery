using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace ACulinaryArtillery
{
    public class BlockMeatHooks : Block, IContainedMeshSource
    {
        static WorldInteraction[]? interactions = null;
        static ItemStack[]? meathookable = null;

        public string Wood = "game:plank-oak";
        public string Metal = "aculinaryartillery:bighook-copper";

        public override void OnLoaded(ICoreAPI api)
        {
            base.OnLoaded(api);

            if (api.Side.IsClient() && interactions == null)
            {
                List<ItemStack> rackstacks = [];
                foreach (CollectibleObject? obj in api.World.Collectibles)
                {
                    if (obj?.Attributes?.IsTrue("meathookable") == true)
                    {
                        rackstacks.Add(new(obj));
                    }
                }

                meathookable = [.. rackstacks];

                interactions = [
                    new()
                    {
                        ActionLangCode = "aculinaryartillery:blockhelp-meathooks-add-one",
                        MouseButton = EnumMouseButton.Right,
                        Itemstacks = meathookable,
                        GetMatchingStacks = (wi, bs, es) =>
                        {
                            if (api.World.BlockAccessor.GetBlockEntity<BlockEntityMeatHooks>(bs.Position) is not BlockEntityMeatHooks be) return null;

                            ItemSlot slot = be.Inventory[bs.SelectionBoxIndex];
                            if (slot.Empty) return meathookable;

                            int maxStackSize = slot.Itemstack?.ItemAttributes["meatHookStackSize"].AsInt(1) ?? 1;

                            return slot.Itemstack?.StackSize < maxStackSize ? [new(slot.Itemstack.Collectible)] : null;
                        }
                    },
                    new()
                    {
                        ActionLangCode = "aculinaryartillery:blockhelp-meathooks-add-bulk",
                        MouseButton = EnumMouseButton.Right,
                        Itemstacks = meathookable,
                        HotKeyCode = "ctrl",
                        GetMatchingStacks = (wi, bs, es) =>
                        {
                            if (api.World.BlockAccessor.GetBlockEntity<BlockEntityMeatHooks>(bs.Position) is not BlockEntityMeatHooks be) return null;

                            ItemSlot slot = be.Inventory[bs.SelectionBoxIndex];
                            if (slot.Empty) return meathookable;

                            int maxStackSize = slot.Itemstack?.ItemAttributes["meatHookStackSize"].AsInt(1) ?? 1;

                            return slot.Itemstack?.StackSize < maxStackSize ? [new(slot.Itemstack.Collectible)] : null;
                        }
                    },
                    new()
                    {
                        ActionLangCode = "aculinaryartillery:blockhelp-meathooks-remove-one",
                        MouseButton = EnumMouseButton.Right,
                        RequireFreeHand = true,
                        ShouldApply = (wi, bs, es) => {
                            if (api.World.BlockAccessor.GetBlockEntity<BlockEntityMeatHooks>(bs.Position) is not BlockEntityMeatHooks be) return false;
                            return !be.Inventory[bs.SelectionBoxIndex].Empty;
                        }
                    },
                    new()
                    {
                        ActionLangCode = "aculinaryartillery:blockhelp-meathooks-remove-bulk",
                        MouseButton = EnumMouseButton.Right,
                        RequireFreeHand = true,
                        HotKeyCode = "ctrl",
                        ShouldApply = (wi, bs, es) => {
                            if (api.World.BlockAccessor.GetBlockEntity<BlockEntityMeatHooks>(bs.Position) is not BlockEntityMeatHooks be) return false;
                            return !be.Inventory[bs.SelectionBoxIndex].Empty;
                        }
                    }
                ];
            }
        }

        public override void OnBeforeRender(ICoreClientAPI capi, ItemStack itemstack, EnumItemRenderTarget target, ref ItemRenderInfo renderinfo)
        {
            var meshRefs = ObjectCacheUtil.GetOrCreate(capi, "aculinaryartillery:meathook-meshes", () => new Dictionary<string, MultiTextureMeshRef>());
            Wood = itemstack.Attributes.GetString("wood", "game:plank-oak") ?? "game:plank-oak";
            Metal = itemstack.Attributes.GetString("metal", "aculinaryartillery:bighook-copper") ?? "aculinaryartillery:bighook-copper";

            string key = Code + "-" + Wood + "-" + Metal;
            if (!meshRefs.TryGetValue(key, out var meshref))
            {
                var mesh = GenMesh(capi, itemstack);
                meshref = capi.Render.UploadMultiTextureMesh(mesh);
                meshRefs[key] = meshref;
            }

            renderinfo.ModelRef = meshref;
        }

        public MeshData? GenMesh(ItemSlot slot, ITextureAtlasAPI targetAtlas, BlockPos? forBlockPos = null)
        {
            if (slot.Empty) return null;
            return GenMesh(api as ICoreClientAPI, slot.Itemstack);
        }

        public MeshData GenMesh(ICoreClientAPI? capi, ItemStack stack)
        {
            if (capi == null) return new();

            CompositeTexture? woodTexture = capi.World.GetItem(stack.Attributes.GetString("wood", "game:plank-oak") ?? "game:plank-oak")?.FirstTexture;
            CompositeTexture? metalTexture = capi.World.GetItem(stack.Attributes.GetString("metal", "aculinaryartillery:bighook-copper") ?? "aculinaryartillery:bighook-copper")?.FirstTexture;

            DynamicTextureSource textureSource = new(capi, this);
            if (woodTexture != null) textureSource.GetOrInsertTexture("wood", woodTexture);
            if (metalTexture != null) textureSource.GetOrInsertTexture("metal", metalTexture);

            return GenMesh(capi, textureSource);
        }

        public MeshData GenMesh(ICoreClientAPI? capi, DynamicTextureSource textureSource)
        {
            AssetLocation shapeLoc = Shape.Base;
            if (capi?.Assets.TryGet(shapeLoc.CopyWithPathPrefixAndAppendixOnce("shapes/", ".json")) is not IAsset asset) return new();

            capi.Tesselator.TesselateShape(Code, asset.ToObject<Shape>(), out MeshData mesh, textureSource, new Vec3f(Shape.rotateX, Shape.rotateY, Shape.rotateZ));

            return mesh;
        }

        public string GetMeshCacheKey(ItemSlot slot)
        {
            if (slot.Itemstack is not ItemStack stack) return "unknown";
            return stack.Collectible.Code.ToShortString() + "-" + stack.Attributes.GetString("wood", "unknownwood") + "-" + stack.Attributes.GetString("metal", "unknownmetal");
        }

        public override bool DoPartialSelection(IWorldAccessor world, BlockPos pos)
        {
            return true;
        }

        public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
        {
            return GetBlockEntity<BlockEntityMeatHooks>(blockSel.Position)?.OnInteract(byPlayer, blockSel) ??
                   base.OnBlockInteractStart(world, byPlayer, blockSel);
        }

        public override ItemStack OnPickBlock(IWorldAccessor world, BlockPos pos)
        {
            Block rack = world.BlockAccessor.GetBlock(pos);
            ItemStack stack;
            string side = rack.LastCodePart();
            if (side is "north" or "south" or "east" or "west")
            {
                stack = new ItemStack(world.GetBlock(new AssetLocation($"{rack.Code.Domain}:{rack.FirstCodePart()}-east")));
            }
            else
            {
                stack = new ItemStack(rack);
            }

            if (world.BlockAccessor.GetBlockEntity<BlockEntityMeatHooks>(pos) is not BlockEntityMeatHooks beRack) return stack;

            // STABLERACK; Don't need the if block anymore
            // stack.Attributes.SetString("wood", hooks.Wood);
            // stack.Attributes.SetString("metal", hooks.Metal);

            if (beRack.Wood != "" && beRack.Metal != "")
            {
                stack.Attributes.SetString("wood", beRack.Wood);
                stack.Attributes.SetString("metal", beRack.Metal);
            }

            return stack;
        }

        // STABLERACK
        public override ItemStack[] GetDrops(IWorldAccessor world, BlockPos pos, IPlayer byPlayer, float dropQuantityMultiplier = 1)
        {
            ItemStack[] drops = base.GetDrops(world, pos, byPlayer, dropQuantityMultiplier);
            ItemStack? rack = null;
            int idx = 0;
            string[] codeParts = [];

            foreach ((int i, ItemStack drop) in drops.Index())
            {
                if (drop.Collectible is BlockMeatHooks)
                {
                    string side = drop.Collectible.LastCodePart();
                    if (side is "north" or "south" or "east" or "west")
                    {
                        rack = new ItemStack(world.GetBlock(new AssetLocation($"{drop.Collectible.Code.Domain}:{drop.Collectible.FirstCodePart()}-east")));
                    }
                    else
                    {
                        rack = new ItemStack(drop.Collectible);
                    }

                    rack.Attributes.SetString("wood", Wood);
                    rack.Attributes.SetString("metal", Metal);
                    codeParts = drop.Collectible.Code.Path.ToString().Split("-");
                    idx = i;
                }
            }

            if (rack == null) return drops;

            if (codeParts.Length > 2)
            {
                Dictionary<string, string[]> plankTypesByDomain = [];
                plankTypesByDomain["game"] = ["acacia", "baldcypress", "birch", "ebony", "kapok", "larch", "maple", "oak", "pine", "purpleheart", "redwood", "walnut", "aged", "veryaged"];
                plankTypesByDomain["wildcrafttree"] = ["douglasfir", "willow", "honeylocust", "bearnut", "poplar", "catalpa", "mahogany", "sal", "saxaul", "spruce", "sycamore", "elm", "beech", "eucalyptus", "cedar", "tuja", "redcedar", "yew", "kauri", "ginkgo", "dalbergia", "umnini", "banyan", "guajacum", "ghostgum", "ohia", "satinash", "bluemahoe", "jacaranda", "empresstree", "chlorociboria", "petrified", "fir", "tamanu", "spurgetree", "azobe", "leadwood", "linden", "horsechestnut", "tigerwood", "sapele", "ash", "mangrove", "charred"];

                foreach ((string domain, string[] plankTypes) in plankTypesByDomain)
                {
                    if (plankTypes.Contains(codeParts[1]))
                    {
                        rack.Attributes.SetString("wood", $"{domain}:plank-{codeParts[1]}");
                    }
                }

                rack.Attributes.SetString("metal", "aculinaryartillery:bighook-" + codeParts[2]);
            }

            drops[idx] = rack;

            return drops;
        }

        // STABLERACK
        public override string GetPlacedBlockInfo(IWorldAccessor world, BlockPos pos, IPlayer forPlayer)
        {
            string output = base.GetPlacedBlockInfo(world, pos, forPlayer);
            output += "\n\n";
            output += world.BlockAccessor.GetBlock(pos).Code.Path.Split("-").Length > 2
                ? Lang.Get("aculinaryartillery:blockdesc-meathooks-legacy")
                : Lang.Get("aculinaryartillery:blockdesc-meathooks");
            return output;
        }

        public override WorldInteraction[] GetPlacedBlockInteractionHelp(IWorldAccessor world, BlockSelection selection, IPlayer forPlayer)
        {
            return interactions!;
        }
    }
}
