using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace ACulinaryArtillery.Util
{
    public static class HandbookInfoExtensions
    {

        public static RichTextComponentBase? GetSubHeading(List<RichTextComponentBase> components, string code)
        {
            return components.FirstOrDefault(comp => (comp as RichTextComponent)?.DisplayText == "• " + Lang.Get(code) + "\n");
        }

        public static List<RichTextComponentBase> ACAHandbookIngredientForComponents(ICoreClientAPI capi, ItemStack[] allStacks, ActionConsumable<string> openDetailPageFor, ItemStack stack)
        {
            ItemStack maxstack = stack.Clone();
            maxstack.StackSize = maxstack.Collectible.MaxStackSize * 10; // because SatisfiesAsIngredient() tests for stacksize. Times 10 because liquid portion oddities

            ItemStack[] resolvedStacks = [.. capi.GetKneadingRecipes().Where(rec => rec.Ingredients.Any(ing => ing.GetMatch(maxstack) != null)).Select(rec => rec.Output.ResolvedItemStack),
                                          .. capi.GetSimmerRecipes().Where(rec => rec.Ingredients.Any(ing => ing.SatisfiesAsIngredient(maxstack))).Select(rec => rec.Simmering.SmeltedStack.ResolvedItemStack)];

            List<ItemStack> recipestacks = [.. allStacks.Where(stack => resolvedStacks.Where(rstack => rstack != null).Any(rstack => stack.Equals(capi.World, rstack, GlobalConstants.IgnoredStackAttributes)))];

            // PERF: index mixing recipes by ingredient code once per session; avoid full scan for every handbook page.
            Dictionary<string, List<CookingRecipe>> mixingByCode = ObjectCacheUtil.GetOrCreate(capi, "aca:mixingByIngredientCode", () =>
            {
                Dictionary<string, List<CookingRecipe>> idx = [];
                foreach (CookingRecipe recipe in capi.GetMixingRecipes())
                {
                    foreach (CookingRecipeIngredient ingred in recipe.Ingredients ?? Array.Empty<CookingRecipeIngredient>())
                    {
                        if (string.IsNullOrWhiteSpace(ingred?.Code)) continue;
                        if (!idx.TryGetValue(ingred.Code, out List<CookingRecipe>? list)) idx[ingred.Code] = list = [];
                        if (!list.Contains(recipe)) list.Add(recipe);
                    }
                }
                return idx;
            });

            List<CookingRecipe> mixingrecipes = [];
            foreach (List<CookingRecipe> candidates in mixingByCode.Values)
            {
                foreach (CookingRecipe recipe in candidates)
                {
                    if (recipe.CooksInto?.ResolvedItemStack != null) continue;
                    if (mixingrecipes.Contains(recipe)) continue;
                    if (recipe.Ingredients!.Any(ingred => ingred.GetMatchingStack(stack) != null)) mixingrecipes.Add(recipe);
                }
            }

            if (recipestacks.Count == 0 && mixingrecipes.Count == 0) return [];
            List<RichTextComponentBase> components = [];

            while (recipestacks.Count > 0)
            {
                ItemStack dstack = recipestacks[0];
                recipestacks.RemoveAt(0);
                if (dstack == null) continue;

                components.Add(new SlideshowItemstackTextComponent(capi, dstack, recipestacks, 40, EnumFloat.Inline, (cs) => openDetailPageFor(GuiHandbookItemStackPage.PageCodeForStack(cs))));
            }

            while (mixingrecipes.Count > 0)
            {
                CookingRecipe recipe;
                recipe = mixingrecipes[0];
                mixingrecipes.RemoveAt(0);
                if (recipe == null) continue;

                ItemStack mealBlock = new ItemStack(BlockMeal.RandomMealBowl(capi));
#nullable disable // This bit of the code will need to be changed once the proper caching is in vanilla
                var comp = new MealstackTextComponent(capi, mealBlock, recipe, 40, EnumFloat.Inline, (cs) => openDetailPageFor("handbook-mealrecipe-" + recipe.Code), 6, false, maxstack);
                components.Add(comp);
#nullable restore
            }

            return components;
        }

        public static List<RichTextComponentBase> ACAHandbookProcessesIntoComponents(ICoreClientAPI capi, ActionConsumable<string> openDetailPageFor, ItemStack stack, float marginBottom, List<ItemStack> fuels, bool haveText)
        {
            List<RichTextComponentBase> components = [];
            var collObj = stack.Collectible;

            // Simmers into
            if (collObj.CombustibleProps?.SmeltedStack?.ResolvedItemStack != null && !collObj.CombustibleProps.SmeltedStack.ResolvedItemStack.Equals(capi.World, stack, GlobalConstants.IgnoredStackAttributes))
            {
                if (getCanSimmer(fuels, stack) && collObj.CombustibleProps.SmeltedStack?.ResolvedItemStack is ItemStack smeltedStack)
                {
                    string smelttype = collObj.CombustibleProps.SmeltingType.ToString().ToLowerInvariant();
                    CollectibleBehaviorHandbookTextAndExtraInfo.AddHeading(components, capi, "aculinaryartillery:smeltdesc-simmer-title", ref haveText);


                    var cmp = new ItemstackTextComponent(capi, smeltedStack, 40, 10, EnumFloat.Inline, (cs) => openDetailPageFor(GuiHandbookItemStackPage.PageCodeForStack(cs)));
                    cmp.ShowStacksize = true;
                    cmp.PaddingLeft = 2;
                    components.Add(cmp);
                    components.Add(new ClearFloatTextComponent(capi, marginBottom));  //nice margin below the item graphic
                }
            }

            return components;
        }

        public static List<RichTextComponentBase> ACAHandbookCreatedByComponents(ICoreClientAPI capi, ItemStack[] allStacks, ActionConsumable<string> openDetailPageFor, ItemStack stack, List<ItemStack> fuels)
        {
            DoughRecipe[] kneadingRecipes = [.. capi.GetKneadingRecipes().Where(rec => rec.Output.ResolvedItemStack.Satisfies(stack))];
            SimmerRecipe[] simmeringRecipes = [.. capi.GetSimmerRecipes().Where(rec => rec.Simmering.SmeltedStack.ResolvedItemStack.Satisfies(stack))];
            List<ItemStack> simmeringStacks = [];

            foreach (var val in ObjectCacheUtil.TryGet<List<ItemStack>>(capi, "ACAhandbooksimmerStacks"))
            {
                if (val.Collectible.CombustibleProps.SmeltedStack?.ResolvedItemStack?.Equals(capi.World, stack, GlobalConstants.IgnoredStackAttributes) == true && !simmeringStacks.Any(s => s.Equals(capi.World, val, GlobalConstants.IgnoredStackAttributes)))
                {
                    var simmerStack = val.Clone();
                    simmerStack.StackSize = val.Collectible.CombustibleProps.SmeltedRatio;
                    simmeringStacks.Add(val);
                }
            }

            if (kneadingRecipes.Length == 0 && simmeringRecipes.Length == 0 && simmeringStacks.Count == 0) return [];

            List<RichTextComponentBase> components = [];
            var verticalSpace = new ClearFloatTextComponent(capi, 7);

            if (kneadingRecipes.Length > 0)
            {
                CollectibleBehaviorHandbookTextAndExtraInfo.AddSubHeading(components, capi, openDetailPageFor, "aculinaryartillery:handbook-createdby-mixingbowl", "kneadingmixingguide");

                bool firstRecipe = true;
                foreach (var recipe in kneadingRecipes)
                {
                    if (recipe.Ingredients == null) continue;
                    if (!firstRecipe) components.Add(verticalSpace);
                    firstRecipe = false;

                    bool firstItem = true;
                    foreach (DoughIngredient ing in recipe.Ingredients)
                    {
                        ItemStack[] inputs = [.. ing.Inputs.Where(input => input.IsWildCard)
                                                           .SelectMany(input => capi.World.SearchItems(input.Code).Select(item => new ItemStack(item, input.Quantity))
                                                                                                                  .Where(stack => stack != null && ing.GetMatch(stack, false) != null)),
                                              .. ing.Inputs.Where(input => !input.IsWildCard && input.ResolvedItemStack != null)
                                                           .Select(input => new ItemStack(input.ResolvedItemStack.Id, input.ResolvedItemStack.Class, input.Quantity, (TreeAttribute)input.ResolvedItemStack.Attributes, capi.World))
                                                           .Where(stack => stack != null)
                                             ];

                        if (inputs.Length > 0)
                        {
                            if (!firstItem) components.Add(new RichTextComponent(capi, " + ", CairoFont.WhiteMediumText()) { VerticalAlign = EnumVerticalAlign.Middle });
                            components.Add(new SlideshowItemstackTextComponent(capi, inputs, 40, EnumFloat.Inline, (ItemStack cs) => openDetailPageFor(GuiHandbookItemStackPage.PageCodeForStack(cs))) { ShowStackSize = true, PaddingRight = 0 });
                            firstItem = false;
                        }
                    }

                    components.Add(new RichTextComponent(capi, " = ", CairoFont.WhiteMediumText()) { VerticalAlign = EnumVerticalAlign.Middle });
                    components.Add(new ItemstackTextComponent(capi, recipe.Output.ResolvedItemStack, 40, 10, EnumFloat.Inline) { ShowStacksize = true });
                }

                components.Add(verticalSpace);
            }

            if (simmeringRecipes.Length > 0 || simmeringStacks.Count > 0)
            {
                CollectibleBehaviorHandbookTextAndExtraInfo.AddSubHeading(components, capi, openDetailPageFor, "aculinaryartillery:handbook-createdby-simmering", "simmeringguide");

                int firstPadding = 2;
                while (simmeringStacks.Count > 0)
                {
                    ItemStack dstack = simmeringStacks[0];
                    simmeringStacks.RemoveAt(0);
                    if (dstack == null) continue;

                    SlideshowItemstackTextComponent comp = new SlideshowItemstackTextComponent(capi, dstack, simmeringStacks, 40, EnumFloat.Inline, (cs) => openDetailPageFor(GuiHandbookItemStackPage.PageCodeForStack(cs)));
                    comp.ShowStackSize = true;
                    comp.PaddingLeft = firstPadding;
                    firstPadding = 0;
                    components.Add(comp);
                }

                bool firstRecipe = true;
                foreach (var recipe in simmeringRecipes)
                {
                    if (recipe.Ingredients == null) continue;
                    if (!firstRecipe) components.Add(verticalSpace);
                    firstRecipe = false;

                    bool firstItem = true;
                    foreach (CraftingRecipeIngredient ing in recipe.Ingredients.Where(ing => ing.IsWildCard || ing.ResolvedItemStack != null))
                    {
                        ItemStack[] inputs = [.. ing.IsWildCard ? capi.World.SearchItems(ing.Code).Select(item => new ItemStack(item, ing.Quantity))
                                                                                                  .Where(stack => stack != null && ing.SatisfiesAsIngredient(stack, false)) :
                                              (ing.ResolvedItemStack != null ? [new ItemStack(ing.ResolvedItemStack.Id, ing.ResolvedItemStack.Class, ing.Quantity, (TreeAttribute)ing.ResolvedItemStack.Attributes, capi.World)] : [])
                                             ];

                        if (inputs.Length > 0)
                        {
                            if (!firstItem) components.Add(new RichTextComponent(capi, " + ", CairoFont.WhiteMediumText()) { VerticalAlign = EnumVerticalAlign.Middle });
                            components.Add(new SlideshowItemstackTextComponent(capi, inputs, 40, EnumFloat.Inline, (ItemStack cs) => openDetailPageFor(GuiHandbookItemStackPage.PageCodeForStack(cs))) { ShowStackSize = true, PaddingRight = 0 });
                            firstItem = false;
                        }
                    }

                    components.Add(new RichTextComponent(capi, " = ", CairoFont.WhiteMediumText()) { VerticalAlign = EnumVerticalAlign.Middle });
                    components.Add(new ItemstackTextComponent(capi, recipe.Simmering.SmeltedStack.ResolvedItemStack, 40, 10, EnumFloat.Inline) { ShowStacksize = true });
                }

                components.Add(verticalSpace);
            }

            return components;
        }

        public static List<RichTextComponentBase> ACAHandbookStorableComponents(ICoreClientAPI capi, ItemStack[] allStacks, ActionConsumable<string> openDetailPageFor, ItemStack stack)
        {
            if (stack.ItemAttributes?["bottlerackable"].AsBool() != true) return [];
            List<ItemStack> displayStorables = [.. allStacks.Where(val => val.Collectible is BlockBottleRack)];

            if (displayStorables.Count == 0) return [];

            List<RichTextComponentBase> components = [];
            while (displayStorables.Count > 0)
            {
                ItemStack dstack = displayStorables[0];
                displayStorables.RemoveAt(0);
                if (dstack == null) continue;

                components.Add(new SlideshowItemstackTextComponent(capi, dstack, displayStorables, 40, EnumFloat.Inline, (cs) => openDetailPageFor(GuiHandbookItemStackPage.PageCodeForStack(cs))) { PaddingLeft = 0 });
            }

            return components;
        }

        public static List<RichTextComponentBase> ACAHandbookStoredInComponents(ICoreClientAPI capi, ItemStack[] allStacks, ActionConsumable<string> openDetailPageFor, ItemStack stack)
        {
            if (stack.Collectible is not BlockBottleRack) return [];
            List<ItemStack> storables = [.. allStacks.Where(val => val.ItemAttributes?["bottlerackable"].AsBool() == true)];

            if (storables.Count == 0) return [];

            List<RichTextComponentBase> components = [];
            while (storables.Count > 0)
            {
                ItemStack dstack = storables[0];
                storables.RemoveAt(0);
                if (dstack == null) continue;

                SlideshowItemstackTextComponent comp = new SlideshowItemstackTextComponent(capi, dstack, storables, 40, EnumFloat.Inline, (cs) => openDetailPageFor(GuiHandbookItemStackPage.PageCodeForStack(cs)));
                if (BlockLiquidContainerBase.GetContainableProps(dstack) is not WaterTightContainableProps) comp.ShowStackSize = true;
                comp.PaddingLeft = 0;
                components.Add(comp);
            }


            return components;
        }

        internal static bool getCanSimmer(List<ItemStack> fuels, ItemStack stack)
        {
            if (stack.Collectible.CombustibleProps is not CombustibleProperties combustProps) return false;
            int maxFuelTemp = fuels?
                .Select(fuel => fuel.Collectible.CombustibleProps?.BurnTemperature ?? 0)
                .Order()
                .LastOrDefault()
                ?? 0;
            if (combustProps.MeltingPoint > maxFuelTemp) return false;
            if (combustProps.SmeltingType is not EnumSmeltType.Cook or EnumSmeltType.Convert) return false;
            if (combustProps.RequiresContainer == true) return true;

            return false;
        }

        private const int MaxMealPreviewAttempts = 8;
        private const long PrewarmBudgetMs = 3;

        private static long totalRecipeCachesBuilt;
        private static long totalCandidateChecks;
        private static long totalBuildMs;
        private static long previewFailureCount;
        private static HandbookCachePrewarmRenderer? prewarmRenderer;

        public static Dictionary<CookingRecipeIngredient, HashSet<ItemStack?>>? CreateCachedMealRecipeStacks(ICoreClientAPI capi, CookingRecipe recipe)
        {
            TryBuildVanillaCachedMealRecipeStacks(capi, recipe, out var result);
            return result;
        }

        internal static bool TryBuildVanillaCachedMealRecipeStacks(ICoreAPI api, CookingRecipe recipe, out Dictionary<CookingRecipeIngredient, HashSet<ItemStack?>>? result)
        {
            return TryBuildVanillaCachedMealRecipeStacks(api, recipe, null, out result);
        }

        internal static bool TryBuildVanillaCachedMealRecipeStacks(ICoreAPI api, CookingRecipe recipe, ItemStack[]? allstacks, out Dictionary<CookingRecipeIngredient, HashSet<ItemStack?>>? result)
        {
            string cacheKey = "valstacksbying-" + recipe.Code;
            result = ObjectCacheUtil.TryGet<Dictionary<CookingRecipeIngredient, HashSet<ItemStack?>>>(api, cacheKey);
            if (result != null) return true;

            allstacks ??= ObjectCacheUtil.TryGet<ItemStack[]>(api, "handbookallstacks");
            if (allstacks == null || allstacks.Length == 0) return false;

            long buildStart = Environment.TickCount64;
            result = ObjectCacheUtil.GetOrCreate(api, cacheKey, () => BuildMealRecipeStacks(api, recipe, allstacks));
            totalRecipeCachesBuilt++;
            totalBuildMs += Environment.TickCount64 - buildStart;
            if (totalRecipeCachesBuilt % 100 == 0)
            {
                api.Logger.Debug("[ACA] handbook caches built: {0}, candidate checks: {1}, ms: {2}", totalRecipeCachesBuilt, totalCandidateChecks, totalBuildMs);
            }
            return result != null;
        }

        internal static ItemStack?[] GenerateBoundedRandomMeal(ICoreAPI api, CookingRecipe recipe, Dictionary<CookingRecipeIngredient, HashSet<ItemStack?>> validStacksByIngredient, int slots, ItemStack? ingredientStack)
        {
            slots = Math.Max(0, slots);
            if (slots == 0 || recipe.Ingredients == null || recipe.Ingredients.Length == 0) return new ItemStack?[slots];

            AssetLocation? forcedCode = null;
            if (ingredientStack?.Collectible?.Code != null)
            {
                CookingRecipeIngredient? forcedIngredient = recipe.Ingredients.FirstOrDefault(ingredient => ingredient.Matches(ingredientStack));
                forcedCode = forcedIngredient?.Code;
            }

            for (int attempt = 0; attempt < MaxMealPreviewAttempts; attempt++)
            {
                List<MealPreviewEntry> entries = [.. validStacksByIngredient
                    .Where(entry => entry.Key.MinQuantity > 0 || entry.Value.Any(stack => stack != null))
                    .Select(entry => new MealPreviewEntry(entry.Key.Clone(), entry.Value.Where(stack => stack != null).ToList()))
                    .OrderBy(_ => api.World.Rand.Next())];
                if (entries.Count == 0) break;

                List<ItemStack?> meal = [];
                bool failed = false;
                foreach (MealPreviewEntry entry in entries)
                {
                    while (entry.Ingredient.MinQuantity > 0)
                    {
                        ItemStack? stack = PickPreviewStack(api, entry.Stacks, ref forcedCode, ingredientStack);
                        if (stack == null)
                        {
                            failed = true;
                            break;
                        }
                        meal.Add(stack);
                        entry.Ingredient.MinQuantity--;
                        entry.Ingredient.MaxQuantity--;
                    }
                    if (failed) break;
                }
                if (failed) continue;

                while (meal.Count < slots)
                {
                    bool added = false;
                    foreach (MealPreviewEntry entry in entries)
                    {
                        if (entry.Ingredient.MaxQuantity <= 0) continue;
                        if (api.World.Rand.NextDouble() > 0.5) continue;
                        ItemStack? stack = PickPreviewStack(api, entry.Stacks, ref forcedCode, ingredientStack);
                        if (stack == null) continue;
                        meal.Add(stack);
                        entry.Ingredient.MaxQuantity--;
                        added = true;
                        break;
                    }
                    if (!added) break;
                }

                for (int i = meal.Count - 1; i > 0; i--)
                {
                    int j = api.World.Rand.Next(i + 1);
                    (meal[i], meal[j]) = (meal[j], meal[i]);
                }
                while (meal.Count > slots) meal.RemoveAt(meal.Count - 1);
                while (meal.Count < slots) meal.Add(null);

                if (recipe.Matches([.. meal])) return [.. meal];
            }

            previewFailureCount++;
            if (previewFailureCount % 100 == 0)
            {
                api.Logger.Debug("[ACA] meal previews without a valid combination: {0}", previewFailureCount);
            }
            return new ItemStack?[slots];
        }

        internal static bool MatchesCollectibleKey(ItemStack inputStack, CookingRecipeStack validStack)
        {
            bool hasKey = false;
            bool keyMatches = false;
            if (validStack.ResolvedItemStack is ItemStack resolvedStack)
            {
                hasKey = true;
                keyMatches |= SameCollectible(inputStack, resolvedStack);
            }
            if (validStack.CookedStack?.ResolvedItemStack is ItemStack cookedStack)
            {
                hasKey = true;
                keyMatches |= SameCollectible(inputStack, cookedStack);
            }
            return !hasKey || keyMatches;
        }

        internal static void RegisterPrewarmRenderer(ICoreClientAPI capi)
        {
            if (prewarmRenderer != null) return;
            prewarmRenderer = new HandbookCachePrewarmRenderer(capi);
            capi.Event.RegisterRenderer(prewarmRenderer, EnumRenderStage.Opaque);
        }

        internal static void StartPrewarm(ICoreClientAPI capi)
        {
            RegisterPrewarmRenderer(capi);
            ItemStack[]? allstacks = ObjectCacheUtil.TryGet<ItemStack[]>(capi, "handbookallstacks");
            if (allstacks == null || allstacks.Length == 0 || prewarmRenderer == null) return;

            foreach (CookingRecipe recipe in capi.GetMixingRecipes())
            {
                string cacheKey = "valstacksbying-" + recipe.Code;
                if (ObjectCacheUtil.TryGet<Dictionary<CookingRecipeIngredient, HashSet<ItemStack?>>>(capi, cacheKey) == null)
                {
                    prewarmRenderer.Enqueue(recipe);
                }
            }
        }

        private static ItemStack? PickPreviewStack(ICoreAPI api, List<ItemStack?> stacks, ref AssetLocation? forcedCode, ItemStack? ingredientStack)
        {
            if (stacks.Count == 0) return null;
            if (forcedCode != null && ingredientStack?.Collectible?.Code != null)
            {
                AssetLocation? localForcedCode = forcedCode;
                ItemStack? forcedStack = stacks.FirstOrDefault(stack => stack?.Collectible.Code == localForcedCode);
                if (forcedStack != null)
                {
                    forcedCode = null;
                    return forcedStack.Clone();
                }
            }
            return stacks[api.World.Rand.Next(stacks.Count)]?.Clone();
        }

        private static bool SameCollectible(ItemStack a, ItemStack b)
        {
            return a.Class == b.Class && a.Id == b.Id;
        }

        private static Dictionary<CookingRecipeIngredient, HashSet<ItemStack?>> BuildMealRecipeStacks(ICoreAPI api, CookingRecipe recipe, ItemStack[] allstacks)
        {
            Dictionary<CookingRecipeIngredient, HashSet<ItemStack?>> valStacksByIng = [];
            HandbookIngredientReverseIndex? index = GetIngredientIndex(api, allstacks);

            foreach (var ingredient in recipe.Ingredients ?? Array.Empty<CookingRecipeIngredient>())
            {
                HashSet<ItemStack?> ingredientStacks = [];
                CookingRecipeIngredientPatcher.Resolve(ingredient, api.World, "handbook meal recipes");
                IEnumerable<ItemStack> candidates = index?.GetCandidates(ingredient) ?? allstacks;
                int candidateCount = 0;
                foreach (ItemStack astack in candidates)
                {
                    candidateCount++;
                    if (ingredient.GetMatchingStack(astack) is not CookingRecipeStack vstack) continue;
                    ItemStack stack = astack.Clone();
                    stack.StackSize = vstack.StackSize;
                    if (BlockLiquidContainerBase.GetContainableProps(stack) is WaterTightContainableProps props)
                    {
                        stack.StackSize *= (int)(props.ItemsPerLitre * ingredient.PortionSizeLitres);
                    }
                    ingredientStacks.Add(stack);
                }
                totalCandidateChecks += candidateCount;
                if (ingredient.MinQuantity <= 0) ingredientStacks.Add(null);
                valStacksByIng.Add(ingredient.Clone(), ingredientStacks);
            }
            return valStacksByIng;
        }

        private static HandbookIngredientReverseIndex? GetIngredientIndex(ICoreAPI api, ItemStack[] allstacks)
        {
            try
            {
                return ObjectCacheUtil.GetOrCreate(api, "aca:handbookIngredientReverseIndex", () =>
                {
                    HandbookIngredientReverseIndex index = new(api, allstacks);
                    api.Logger.Debug("[ACA] handbook ingredient index: allStacks={0}, recipes={1}, ingredients={2}, wildcardPatterns={3}", index.AllStackCount, index.RecipeCount, index.IngredientCount, index.WildcardPatternCount);
                    return index;
                });
            }
            catch (Exception exception)
            {
                api.Logger.Debug("[ACA] handbook ingredient index failed; falling back to full scans. {0}", exception);
                return null;
            }
        }

        private sealed class MealPreviewEntry
        {
            public MealPreviewEntry(CookingRecipeIngredient ingredient, List<ItemStack?> stacks)
            {
                Ingredient = ingredient;
                Stacks = stacks;
            }

            public CookingRecipeIngredient Ingredient { get; }
            public List<ItemStack?> Stacks { get; }
        }

        private sealed class HandbookCachePrewarmRenderer : IRenderer
        {
            private readonly ICoreClientAPI capi;
            private readonly Queue<CookingRecipe> recipes = new();
            private bool disposed;

            public HandbookCachePrewarmRenderer(ICoreClientAPI capi)
            {
                this.capi = capi;
            }

            public double RenderOrder => -1;
            public int RenderRange => 0;

            public void Enqueue(CookingRecipe recipe)
            {
                if (recipe != null && !recipes.Contains(recipe)) recipes.Enqueue(recipe);
            }

            public void OnRenderFrame(float deltaTime, EnumRenderStage stage)
            {
                if (disposed || stage != EnumRenderStage.Opaque) return;
                if (capi.IsShuttingDown)
                {
                    Dispose();
                    return;
                }

                long start = Environment.TickCount64;
                while (recipes.Count > 0)
                {
                    CookingRecipe recipe = recipes.Dequeue();
                    TryBuildVanillaCachedMealRecipeStacks(capi, recipe, out _);
                    if (Environment.TickCount64 - start >= PrewarmBudgetMs) break;
                }
            }

            public void Dispose()
            {
                if (disposed) return;
                disposed = true;
                capi.Event.UnregisterRenderer(this, EnumRenderStage.Opaque);
                if (ReferenceEquals(prewarmRenderer, this)) prewarmRenderer = null;
            }
        }

        private readonly record struct HandbookCollectibleKey(EnumItemClass Class, int Id);

        private sealed class HandbookIngredientIndexEntry
        {
            public HashSet<HandbookCollectibleKey> ExactKeys { get; } = [];
            public HashSet<AssetLocation> Wildcards { get; } = [];
            public bool NeedsAllStacks { get; set; }
        }

        private sealed class HandbookIngredientReverseIndex
        {
            private readonly Dictionary<CookingRecipeIngredient, HandbookIngredientIndexEntry> byIngredient = [];
            private readonly Dictionary<HandbookCollectibleKey, List<ItemStack>> stacksByKey = [];
            private readonly Dictionary<AssetLocation, HashSet<HandbookCollectibleKey>> wildcardTargets = [];
            private readonly ItemStack[] allstacks;

            public HandbookIngredientReverseIndex(ICoreAPI api, ItemStack[] allstacks)
            {
                this.allstacks = allstacks;
                foreach (ItemStack stack in allstacks)
                {
                    if (stack?.Collectible == null) continue;
                    HandbookCollectibleKey key = new(stack.Class, stack.Id);
                    if (!stacksByKey.TryGetValue(key, out List<ItemStack>? list)) stacksByKey[key] = list = [];
                    list.Add(stack);
                }

                int ingredientCount = 0;
                foreach (CookingRecipe recipe in api.GetMixingRecipes())
                {
                    RecipeCount++;
                    foreach (CookingRecipeIngredient ingredient in recipe?.Ingredients ?? Array.Empty<CookingRecipeIngredient>())
                    {
                        if (ingredient == null || byIngredient.ContainsKey(ingredient)) continue;
                        ingredientCount++;
                        HandbookIngredientIndexEntry entry = BuildEntry(api, ingredient);
                        byIngredient[ingredient] = entry;
                    }
                }
                IngredientCount = ingredientCount;
                AllStackCount = allstacks.Length;
            }

            public int AllStackCount { get; }
            public int RecipeCount { get; private set; }
            public int IngredientCount { get; }
            public int WildcardPatternCount => wildcardTargets.Count;

            public IEnumerable<ItemStack> GetCandidates(CookingRecipeIngredient ingredient)
            {
                if (!byIngredient.TryGetValue(ingredient, out HandbookIngredientIndexEntry? entry) || entry.NeedsAllStacks || (entry.ExactKeys.Count == 0 && entry.Wildcards.Count == 0))
                {
                    return allstacks;
                }

                HashSet<HandbookCollectibleKey> keys = [];
                keys.UnionWith(entry.ExactKeys);
                foreach (AssetLocation wildcard in entry.Wildcards)
                {
                    if (wildcardTargets.TryGetValue(wildcard, out HashSet<HandbookCollectibleKey>? targets)) keys.UnionWith(targets);
                }
                if (keys.Count == 0) return Array.Empty<ItemStack>();

                List<ItemStack> candidates = [];
                foreach (HandbookCollectibleKey key in keys)
                {
                    if (stacksByKey.TryGetValue(key, out List<ItemStack>? list)) candidates.AddRange(list);
                }
                return candidates;
            }

            private HandbookIngredientIndexEntry BuildEntry(ICoreAPI api, CookingRecipeIngredient ingredient)
            {
                HandbookIngredientIndexEntry entry = new();
                CookingRecipeIngredientPatcher.Resolve(ingredient, api.World, "handbook meal recipes");
                foreach (CookingRecipeStack validStack in ingredient.ValidStacks ?? Array.Empty<CookingRecipeStack>())
                {
                    AssetLocation code = validStack?.Code;
                    if (code?.Path.Contains('*') == true)
                    {
                        entry.Wildcards.Add(code);
                        AddWildcardTargets(api, code);
                        continue;
                    }

                    bool hasResolvedStack = false;
                    if (validStack?.ResolvedItemStack is ItemStack resolvedStack)
                    {
                        hasResolvedStack = true;
                        entry.ExactKeys.Add(new HandbookCollectibleKey(resolvedStack.Class, resolvedStack.Id));
                    }
                    if (validStack?.CookedStack?.ResolvedItemStack is ItemStack cookedStack)
                    {
                        hasResolvedStack = true;
                        entry.ExactKeys.Add(new HandbookCollectibleKey(cookedStack.Class, cookedStack.Id));
                    }
                    if (!hasResolvedStack) entry.NeedsAllStacks = true;
                }
                return entry;
            }

            private void AddWildcardTargets(ICoreAPI api, AssetLocation wildcard)
            {
                if (wildcardTargets.ContainsKey(wildcard)) return;
                HashSet<HandbookCollectibleKey> targets = [];
                foreach (CollectibleObject collectible in api.World.Collectibles)
                {
                    if (collectible?.Code != null && collectible.WildCardMatch(wildcard))
                    {
                        targets.Add(new HandbookCollectibleKey(collectible.ItemClass, collectible.Id));
                    }
                }
                wildcardTargets[wildcard] = targets;
            }
        }
    }
}
