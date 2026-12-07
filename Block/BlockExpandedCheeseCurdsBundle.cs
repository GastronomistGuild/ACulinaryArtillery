using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace ACulinaryArtillery;

public class BlockExpandedCheeseCurdsBundle : Block
{
    public Dictionary<string, MeshData> meshes = new Dictionary<string, MeshData>();

    WorldInteraction[] interactions = null!;
    JsonItemStack? saltStack = null;

    public override void OnLoaded(ICoreAPI api)
    {
        base.OnLoaded(api);

        ItemStack[] stickStack = [new ItemStack(api.World.GetItem(new AssetLocation("stick")))];
        saltStack = Attributes?["saltStack"]?.AsObject<JsonItemStack>();
        saltStack?.Resolve(api.World, "curdbundlesaltstack");

        interactions = new WorldInteraction[] {
                new WorldInteraction() {
                    ActionLangCode = "blockhelp-curdbundle-addstick",
                    MouseButton = EnumMouseButton.Right,
                    Itemstacks = stickStack,
                    GetMatchingStacks = (WorldInteraction wi, BlockSelection blockSelection, EntitySelection entitySelection) =>
                    {
                        BlockEntityExpandedCheeseCurdsBundle? beccb = api.World.BlockAccessor.GetBlockEntity(blockSelection.Position) as BlockEntityExpandedCheeseCurdsBundle;
                        return beccb?.State == EnumCurdsBundleState.Bundled ? stickStack : null;
                    }
                },
                new WorldInteraction() {
                    ActionLangCode = "blockhelp-curdbundle-squeeze",
                    MouseButton = EnumMouseButton.Right,
                    Itemstacks = null,
                    ShouldApply = (WorldInteraction wi, BlockSelection blockSelection, EntitySelection entitySelection) =>
                    {
                        BlockEntityExpandedCheeseCurdsBundle? beccb = api.World.BlockAccessor.GetBlockEntity(blockSelection.Position) as BlockEntityExpandedCheeseCurdsBundle;
                        return beccb?.State == EnumCurdsBundleState.BundledStick && !beccb.Squuezed;
                    }
                },
                new WorldInteraction() {
                    ActionLangCode = "blockhelp-curdbundle-open",
                    MouseButton = EnumMouseButton.Right,
                    Itemstacks = null,
                    ShouldApply = (WorldInteraction wi, BlockSelection blockSelection, EntitySelection entitySelection) =>
                    {
                        BlockEntityExpandedCheeseCurdsBundle? beccb = api.World.BlockAccessor.GetBlockEntity(blockSelection.Position) as BlockEntityExpandedCheeseCurdsBundle;
                        return beccb?.State == EnumCurdsBundleState.BundledStick && beccb.Squuezed;
                    }
                },
                new WorldInteraction() {
                    ActionLangCode = Attributes?["addSaltBlockHelp"]?.AsString("blockhelp-curdbundle-addsalt") ?? "blockhelp-curdbundle-addsalt",
                    MouseButton = EnumMouseButton.Right,

                    Itemstacks = [saltStack?.ResolvedItemstack],
                    GetMatchingStacks = (WorldInteraction wi, BlockSelection blockSelection, EntitySelection entitySelection) =>
                    {
                        BlockEntityExpandedCheeseCurdsBundle? beccb = api.World.BlockAccessor.GetBlockEntity(blockSelection.Position) as BlockEntityExpandedCheeseCurdsBundle;
                        return beccb?.State == EnumCurdsBundleState.Opened ? [saltStack?.ResolvedItemstack] : null;
                    },
                },
                new WorldInteraction() {
                    ActionLangCode = Attributes?["pickupBlockHelp"]?.AsString("blockhelp-curdbundle-pickupcheese") ?? "blockhelp-curdbundle-pickupcheese",
                    MouseButton = EnumMouseButton.Right,
                    Itemstacks = null,
                    ShouldApply = (WorldInteraction wi, BlockSelection blockSelection, EntitySelection entitySelection) =>
                    {
                        BlockEntityExpandedCheeseCurdsBundle? beccb = api.World.BlockAccessor.GetBlockEntity(blockSelection.Position) as BlockEntityExpandedCheeseCurdsBundle;
                        return beccb?.State == EnumCurdsBundleState.OpenedSalted;
                    }
                }
            };
    }


    public Shape GetShapeExpanded(EnumCurdsBundleState state)
    {
        string path = Attributes["plainShape"].AsString("shapes/block/food/curdbundle-plain.json");
        if (state == EnumCurdsBundleState.BundledStick) path = Attributes["bundledStickShape"].AsString("shapes/block/food/curdbundle-stick.json");
        else if (state == EnumCurdsBundleState.Opened) path = Attributes["openedShape"].AsString("shapes/item/food/dairy/cheese/linen-raw.json");
        else if (state == EnumCurdsBundleState.OpenedSalted) path = Attributes["openedSaltedShape"].AsString("shapes/item/food/dairy/cheese/linen-salted.json");

        return Vintagestory.API.Common.Shape.TryGet(api, path);
    }

    public MeshData GetMeshExpanded(EnumCurdsBundleState state, float angle)
    {
        string key = (int)state + "-" + angle;
        if (!meshes.ContainsKey(key))
        {
            Shape shape = GetShapeExpanded(state);
            ICoreClientAPI capi = (ICoreClientAPI)api;
            capi.Tesselator.TesselateShape(this, shape, out MeshData mesh, new Vec3f(0, angle * GameMath.RAD2DEG, 0));

            meshes[key] = mesh;
        }

        return meshes[key];
    }


    public override bool DoPlaceBlock(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel, ItemStack byItemStack)
    {
        bool val = base.DoPlaceBlock(world, byPlayer, blockSel, byItemStack);

        if (val)
        {
            BlockEntityExpandedCheeseCurdsBundle bect = world.BlockAccessor.GetBlockEntity<BlockEntityExpandedCheeseCurdsBundle>(blockSel.Position);
            if (bect != null)
            {
                BlockPos targetPos = blockSel.DidOffset ? blockSel.Position.AddCopy(blockSel.Face.Opposite) : blockSel.Position;
                double dx = byPlayer.Entity.Pos.X - (targetPos.X + blockSel.HitPosition.X);
                double dz = (float)byPlayer.Entity.Pos.Z - (targetPos.Z + blockSel.HitPosition.Z);
                float angleHor = (float)Math.Atan2(dx, dz);
                float deg22dot5rad = GameMath.PIHALF / 4;
                float roundRad = ((int)Math.Round(angleHor / deg22dot5rad)) * deg22dot5rad;
                bect.MeshAngle = roundRad;
            }
        }

        return val;
    }


    public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
    {
        BlockEntityExpandedCheeseCurdsBundle beccb = api.World.BlockAccessor.GetBlockEntity<BlockEntityExpandedCheeseCurdsBundle>(blockSel.Position);
        ItemSlot hotbarSlot = byPlayer.InventoryManager.ActiveHotbarSlot;

        if (beccb == null) return false;

        if (beccb.State == EnumCurdsBundleState.Bundled)
        {
            if (hotbarSlot.Itemstack?.Collectible.Code.Path == "stick")
            {
                beccb.State = EnumCurdsBundleState.BundledStick;
                hotbarSlot.TakeOut(1);
                hotbarSlot.MarkDirty();
            }
            return true;
        }

        if (beccb.State == EnumCurdsBundleState.BundledStick && !beccb.Squuezed)
        {
            beccb.StartSqueeze(byPlayer);
            return true;
        }

        if (beccb.Rotten || beccb.Inventory.Empty)
        {
            beccb.Inventory.DropAll(beccb.Pos.ToVec3d().Add(0.5, 0.2, 0.5));
            api.World.BlockAccessor.SetBlock(api.World.GetBlock(new AssetLocation("linen-normal-down"))!.Id, blockSel.Position);
            return true;
        }

        if (beccb.State == EnumCurdsBundleState.BundledStick && beccb.Squuezed)
        {
            beccb.State = saltStack != null ? EnumCurdsBundleState.Opened : EnumCurdsBundleState.OpenedSalted;
            api.World.PlaySoundAt(Sounds.Place, blockSel.Position, -0.5, byPlayer);

            ItemStack stick = new ItemStack(api.World.GetItem(new AssetLocation("stick")));
            if (!byPlayer.InventoryManager.TryGiveItemstack(stick, true))
            {
                api.World.SpawnItemEntity(stick, byPlayer.Entity.Pos.XYZ.Add(0, 0.5, 0));
            }
            api.World.Logger.Audit("{0} Took 1x{1} at {2}.",
                byPlayer.PlayerName,
                stick.Collectible.Code,
                blockSel.Position
            );
            return true;
        }

        if (beccb.State == EnumCurdsBundleState.Opened)
        {
            if (hotbarSlot.Itemstack?.Collectible.Code == saltStack?.Code && hotbarSlot.StackSize >= saltStack?.Quantity)
            {
                beccb.State = EnumCurdsBundleState.OpenedSalted;
                hotbarSlot.TakeOut(saltStack.Quantity);
                hotbarSlot.MarkDirty();
            }

            return true;
        }

        if (beccb.State == EnumCurdsBundleState.OpenedSalted)
        {
            string cheeseCode = Attributes?["cheeseItem"]?.AsString("rawcheese-salted") ?? "rawcheese-salted";
            if (api.World.GetItem(new AssetLocation(cheeseCode)) is not Item cheeseItem)
            {
                (api as ICoreClientAPI)?.TriggerIngameError(this, "nosuchcheeseitem", $"Cheese item {cheeseCode} does not exist");
                return false;
            }

            ItemStack cheese = new(cheeseItem);

            if (!byPlayer.InventoryManager.TryGiveItemstack(cheese, true))
            {
                api.World.SpawnItemEntity(cheese, byPlayer.Entity.Pos.XYZ.Add(0, 0.5, 0));
            }

            api.World.Logger.Audit("{0} Took 1x{1} at {2}.",
                byPlayer.PlayerName,
                cheese.Collectible.Code,
                blockSel.Position
            );

            string linenCode = Attributes?["linenBlock"]?.AsString("linen-normal-down") ?? "linen-normal-down";
            if (api.World.GetBlock(linenCode) is not Block linenBlock)
            {
                (api as ICoreClientAPI)?.TriggerIngameError(this, "nosuchlinenblock", $"Linen block {linenCode} is not a Block!");
                return false;
            }

            api.World.BlockAccessor.SetBlock(linenBlock.Id, blockSel.Position);
            return true;
        }

        return true;
    }



    public override bool OnBlockInteractStep(float secondsUsed, IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
    {
        return base.OnBlockInteractStep(secondsUsed, world, byPlayer, blockSel);
    }

    public override void OnBlockInteractStop(float secondsUsed, IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
    {
        base.OnBlockInteractStop(secondsUsed, world, byPlayer, blockSel);
    }

    public override bool OnBlockInteractCancel(float secondsUsed, IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel, EnumItemUseCancelReason cancelReason)
    {
        return base.OnBlockInteractCancel(secondsUsed, world, byPlayer, blockSel, cancelReason);
    }

    public void SetContents(ItemStack blockstack, ItemStack contents)
    {
        blockstack.Attributes.SetItemstack("contents", contents);
    }

    public ItemStack GetContents(ItemStack blockstack)
    {
        ItemStack stack = blockstack.Attributes.GetItemstack("contents");
        stack?.ResolveBlockOrItem(api.World);
        return stack ?? new();
    }


    public override WorldInteraction[] GetPlacedBlockInteractionHelp(IWorldAccessor world, BlockSelection selection, IPlayer forPlayer)
    {
        return interactions;
    }

    public override void OnBlockBroken(IWorldAccessor world, BlockPos pos, IPlayer byPlayer, float dropQuantityMultiplier = 1)
    {
        base.OnBlockBroken(world, pos, byPlayer, dropQuantityMultiplier);
    }
}
