using System;
using System.Text;
using ACulinaryArtillery.Util;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace ACulinaryArtillery
{
    public class ItemExpandedFood : ItemExpandedRawFood
    {
        public static string GetLocalizedFoodCategory(EnumFoodCategory category)
        {
            return Lang.Get($"game:foodcategory-{category.ToString().ToLowerInvariant()}");
        }

        public override void OnHeldInteractStop(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel)
        {
            if (byEntity.World is IServerWorldAccessor && GetNutritionProperties(byEntity.World, slot.Itemstack, byEntity) != null &&
                GetPropsFromArray((slot.Itemstack?.Attributes["expandedSats"] as FloatArrayAttribute)?.value) is FoodNutritionProperties[] addProps && addProps?.Length > 0 && secondsUsed >= 0.95f)
            {
                float spoilState = UpdateAndGetTransitionState(api.World, slot, EnumTransitionType.Perish)?.TransitionLevel ?? 0;
                float satLossMul = GlobalConstants.FoodSpoilageSatLossMul(spoilState, slot.Itemstack, byEntity);
                float healthLossMul = GlobalConstants.FoodSpoilageHealthLossMul(spoilState, slot.Itemstack, byEntity);

                float totalIntox = 0;
                float totalPsyche = 0;

                if (byEntity.GetBehavior<EntityBehaviorHunger>() is not EntityBehaviorHunger ebh) return;

                foreach (FoodNutritionProperties prop in addProps)
                {
                    float sat = prop.Satiety * satLossMul;
                    // Don't add more delay than there would be for the available satiety
                    // Need this check because you can eat normal food beyond max hunger
                    float satForLossDelay = Math.Min(sat, ebh.MaxSaturation - ebh.Saturation);
                    float satLossDelay = slot.Itemstack?.ItemAttributes["mealSatLossDelay"].AsBool() == true ? Math.Min(1.3f, satForLossDelay * 3) * 10 + satForLossDelay / 70f * 60f : 10;
                    byEntity.ReceiveSaturation(sat, prop.FoodCategory, saturationLossDelay: satLossDelay);

                    float healthChange = prop.Health * healthLossMul;
                    totalIntox += prop.Intoxication;
                    totalPsyche += prop.Psychedelic;

                    float durationSec = slot.Itemstack?.Collectible?.Attributes?["eatHealthEffectDurationSec"].AsFloat(ACulinaryArtilleryConfig.Current.ExpandedFoodHealDurationSec) ?? ACulinaryArtilleryConfig.Current.ExpandedFoodHealDurationSec;
                    int ticks = slot.Itemstack?.Collectible?.Attributes?["eatHealthEffectTicks"].AsInt(ACulinaryArtilleryConfig.Current.ExpandedFoodHealTicks) ?? ACulinaryArtilleryConfig.Current.ExpandedFoodHealTicks;

                    if (healthChange != 0) byEntity.ReceiveDamage(new()
                    {
                        Source = EnumDamageSource.Internal,
                        Type = healthChange > 0 ? EnumDamageType.Heal : EnumDamageType.Poison,
                        Duration = TimeSpan.FromSeconds(durationSec),
                        TicksPerDuration = ticks,
                    },
                    Math.Abs(healthChange));
                }

                float intox = byEntity.WatchedAttributes.GetFloat("intoxication");
                byEntity.WatchedAttributes.SetFloat("intoxication", Math.Min(1.1f, intox + totalIntox));

                float psyche = byEntity.WatchedAttributes.GetFloat("psychedelic");
                byEntity.WatchedAttributes.SetFloat("psychedelic", Math.Min(2.0f, psyche + totalPsyche));
            }

            base.OnHeldInteractStop(secondsUsed, slot, byEntity, blockSel, entitySel);
        }

        public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
        {
            base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);

            ItemStack? stack = inSlot.Itemstack;
            EntityPlayer? entity = (world as IClientWorldAccessor)?.Player.Entity;
            float spoilState = AppendPerishableInfoText(inSlot, new StringBuilder(), world);

            if (GetNutritionProperties(world, stack, entity) != null && GetPropsFromArray((stack?.Attributes["expandedSats"] as FloatArrayAttribute)?.value) is FoodNutritionProperties[] addProps && addProps?.Length > 0)
            {
                dsc.AppendLine(Lang.Get("efrecipes:Extra Nutrients"));

                foreach (FoodNutritionProperties props in addProps)
                {
                    float satLossMul = GlobalConstants.FoodSpoilageSatLossMul(spoilState, stack, entity);
                    float healthLossMul = GlobalConstants.FoodSpoilageHealthLossMul(spoilState, stack, entity);
                    float isLiquidMult = stack?.Collectible.MatterState == EnumMatterState.Liquid ? stack.StackSize / 10 : 1;
                    string foodCategoryName = GetLocalizedFoodCategory(props.FoodCategory);

                    if (Math.Abs(props.Health * healthLossMul) <= 0.001f) dsc.AppendLine(Lang.Get("efrecipes:- {0} {1} sat", Math.Round(props.Satiety * satLossMul * isLiquidMult, 1), foodCategoryName));
                    else dsc.AppendLine(Lang.Get("efrecipes:- {0} {2} sat, {1} hp", Math.Round(props.Satiety * satLossMul * isLiquidMult, 1), Math.Round(props.Health * healthLossMul * isLiquidMult, 1), foodCategoryName));
                }
            }

            if (stack?.ItemAttributes?.IsTrue("mealSatLossDelay") == true)
            {
                dsc.AppendLine();
                dsc.AppendLine(Lang.Get("efrecipes:expanded-food-has-mealsatlossdelay"));
            }
        }
    }
}
