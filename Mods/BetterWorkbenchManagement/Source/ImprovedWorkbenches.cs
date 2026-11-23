using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace ImprovedWorkbenches
{
	public class Mod_ImprovedWorkbenches : Mod
	{
		public Mod_ImprovedWorkbenches(ModContentPack content)
			: base(content)
		{
			Harmony harmony = new Harmony(Content.PackageIdPlayerFacing);
			new Main(harmony);
			harmony.PatchAll();
			GetSettings<ModSettings_ImprovedWorkbenches>();
		}

		public override void DoSettingsWindowContents(Rect inRect)
		{
			Listing_Standard listing_Standard = new Listing_Standard();
			listing_Standard.Begin(inRect);
			listing_Standard.CheckboxLabeled("IW.AutoOpenBillTabLabel".Translate(), ref ModSettings_ImprovedWorkbenches._expandBillsTab, "IW.AutoOpenBillTabDesc".Translate());
			listing_Standard.CheckboxLabeled("IW.EnableDragToReorder".Translate(), ref ModSettings_ImprovedWorkbenches._enableDragToReorder, "IW.EnableDragToReorderDesc".Translate());
			listing_Standard.CheckboxLabeled("IW.MirrorSuspendedStatus".Translate(), ref ModSettings_ImprovedWorkbenches._mirrorSuspendedStatus, "IW.MirrorSuspendedStatusDesc".Translate());
			listing_Standard.CheckboxLabeled("IW.DropOnFloorByDefault".Translate(), ref ModSettings_ImprovedWorkbenches._dropOnFloorByDefault, "IW.DropOnFloorByDefaultDesc".Translate());
			listing_Standard.CheckboxLabeled("IW.CountOutsideStockpiles".Translate(), ref ModSettings_ImprovedWorkbenches._countOutsideStockpiles, "IW.CountOutsideStockpilesDesc".Translate());
			listing_Standard.CheckboxLabeled("IW.CountInventory".Translate(), ref ModSettings_ImprovedWorkbenches._countInventory, "IW.CountInventoryDesc".Translate());
			listing_Standard.CheckboxLabeled("IW.CountCarriedByNonHumans".Translate(), ref ModSettings_ImprovedWorkbenches._countCarriedByNonHumans, "IW.CountCarriedByNonHumansDesc".Translate());
			listing_Standard.End();
			base.DoSettingsWindowContents(inRect);
		}

		public override string SettingsCategory()
		{
			return "Better Workbench Management";
		}

		public override void WriteSettings()
		{
			base.WriteSettings();
		}
	}
	public class ModSettings_ImprovedWorkbenches : ModSettings
	{
		public static bool _expandBillsTab = true;

		public static bool _enableDragToReorder = true;

		public static bool _mirrorSuspendedStatus = true;

		public static bool _dropOnFloorByDefault = false;

		public static bool _countOutsideStockpiles = true;

		public static bool _countInventory = false;

		public static bool _countCarriedByNonHumans = true;

		public override void ExposeData()
		{
			Scribe_Values.Look(ref _expandBillsTab, "expandBillsTab", defaultValue: true);
			Scribe_Values.Look(ref _enableDragToReorder, "enableDragToReorder", defaultValue: true);
			Scribe_Values.Look(ref _mirrorSuspendedStatus, "mirrorSuspendedStatus", defaultValue: true);
			Scribe_Values.Look(ref _dropOnFloorByDefault, "dropOnFloorByDefault", defaultValue: false);
			Scribe_Values.Look(ref _countOutsideStockpiles, "countOutsideStockpiles", defaultValue: true);
			Scribe_Values.Look(ref _countInventory, "countInventory", defaultValue: false);
			Scribe_Values.Look(ref _countCarriedByNonHumans, "countCarriedByNonHumans", defaultValue: true);
			base.ExposeData();
		}
	}
	public class BillCopyPaste
	{
		private readonly List<Bill_Production> _copiedBills = new List<Bill_Production>();

		public void Clear()
		{
			_copiedBills.Clear();
		}

		public void RemoveBill(Bill_Production bill)
		{
			_copiedBills.Remove(bill);
		}

		public void DoCopy(Bill_Production bill)
		{
			_copiedBills.Clear();
			_copiedBills.Add(bill);
		}

		public void DoCopy(Building_WorkTable workTable)
		{
			if (workTable.BillStack == null || workTable.BillStack.Count == 0)
			{
				return;
			}
			_copiedBills.Clear();
			foreach (Bill bill in workTable.BillStack.Bills)
			{
				if (bill is Bill_Production item)
				{
					_copiedBills.Add(item);
				}
			}
		}

		public bool CanPasteInto(Building_WorkTable workTable)
		{
			if (_copiedBills.Count == 0)
			{
				return false;
			}
			if (workTable.BillStack == null)
			{
				return false;
			}
			_copiedBills.RemoveAll((Bill_Production bill) => bill?.DeletedOrDereferenced ?? true);
			foreach (Bill_Production copiedBill in _copiedBills)
			{
				if (!CanWorkTableDoRecipeNow(workTable, copiedBill.recipe))
				{
					return false;
				}
			}
			return true;
		}

		public bool CanPasteInto(Bill_Production targetBill)
		{
			if (_copiedBills.Count == 1)
			{
				return _copiedBills.First() != targetBill;
			}
			return false;
		}

		public void DoPasteInto(Building_WorkTable workTable, bool link)
		{
			foreach (Bill_Production copiedBill in _copiedBills)
			{
				if (!copiedBill.DeletedOrDereferenced && CanWorkTableDoRecipeNow(workTable, copiedBill.recipe))
				{
					Bill_Production bill_Production = (Bill_Production)copiedBill.recipe.MakeNewBill();
					workTable.BillStack.AddBill(bill_Production);
					Main.Instance.GetExtendedBillDataStorage().MirrorBills(copiedBill, bill_Production, preserveTargetProduct: false);
					if (link)
					{
						Main.Instance.GetExtendedBillDataStorage().LinkBills(copiedBill, bill_Production);
					}
				}
			}
		}

		public void DoPasteInto(Bill_Production targetBill)
		{
			Bill_Production bill_Production = _copiedBills.FirstOrDefault();
			if (bill_Production != null && !bill_Production.DeletedOrDereferenced)
			{
				Main.Instance.GetExtendedBillDataStorage().MirrorBills(bill_Production, targetBill, preserveTargetProduct: true);
			}
		}

		private static bool CanWorkTableDoRecipeNow(Building_WorkTable workTable, RecipeDef recipe)
		{
			if (workTable.BillStack.Count < Main.Instance.GetMaxBills() && recipe.AvailableNow && workTable.def.AllRecipes != null)
			{
				return workTable.def.AllRecipes.Contains(recipe);
			}
			return false;
		}
	}
	public class LinkedBillsSet : IExposable
	{
		private List<Bill_Production> _bills = new List<Bill_Production>();

		public IList<Bill_Production> Bills => _bills;

		public void ExposeData()
		{
			Scribe_Collections.Look(ref _bills, "Bills", LookMode.Reference);
			if (Scribe.mode == LoadSaveMode.LoadingVars && _bills == null)
			{
				_bills = new List<Bill_Production>();
			}
		}
	}
	[StaticConstructorOnStartup]
	public class Dialog_ThingFilter : Window
	{
		public ThingFilter filter;

		public ExtendedBillData extendedBill;

		public ThingFilterUI.UIState state;

		public Window reOpenWindow;

		private static ThingFilter baseFilter;

		private static List<SpecialThingFilterDef> specialThingDefs;

		public Dialog_ThingFilter(ExtendedBillData e, Window w)
		{
			reOpenWindow = w;
			extendedBill = e;
			state = new ThingFilterUI.UIState();
			filter = new ThingFilter();
			if (extendedBill.ProductAdditionalFilter != null)
			{
				filter.CopyAllowancesFrom(extendedBill.ProductAdditionalFilter);
			}
		}

		static Dialog_ThingFilter()
		{
			specialThingDefs = DefDatabase<SpecialThingFilterDef>.AllDefs.ToList();
			baseFilter = new ThingFilter();
			baseFilter.SetAllowAll(null);
			baseFilter.DisplayRootCategory = ThingCategoryNodeDatabase.RootNode;
			baseFilter.allowedHitPointsConfigurable = false;
			baseFilter.allowedQualitiesConfigurable = false;
		}

		public override void DoWindowContents(Rect inRect)
		{
			Rect rect = inRect.TopPartPixels(40f);
			Rect rect2 = inRect.BottomPartPixels(40f).RightHalf();
			Rect val = inRect;
			val.height -= 80f;
			val.y += 35f;
			Widgets.Label(rect, "IW.OutputFilterTitle".Translate());
			ThingFilterUI.DoThingFilterConfigWindow(val, state, filter, forceHiddenFilters: specialThingDefs, parentFilter: baseFilter, openMask: 2);
			if (Widgets.ButtonText(rect2, "OK".Translate()))
			{
				if (filter.AllowedThingDefs.Count() == 0)
				{
					extendedBill.ProductAdditionalFilter = null;
				}
				else if (extendedBill.ProductAdditionalFilter == null)
				{
					extendedBill.ProductAdditionalFilter = filter;
				}
				else
				{
					extendedBill.ProductAdditionalFilter.CopyAllowancesFrom(filter);
				}
				Close();
			}
		}

		public override void PreClose()
		{
			base.PreClose();
			Find.WindowStack.Add(reOpenWindow);
		}
	}
	public class ExtendedBillData : IExposable
	{
		public bool CountAway;

		public string Name;

		public ThingFilter ProductAdditionalFilter;

		public void CloneFrom(ExtendedBillData other, bool cloneName)
		{
			if (other != null)
			{
				CountAway = other.CountAway;
				ProductAdditionalFilter = new ThingFilter();
				if (other.ProductAdditionalFilter != null)
				{
					ProductAdditionalFilter.CopyAllowancesFrom(other.ProductAdditionalFilter);
				}
				if (cloneName)
				{
					Name = other.Name;
				}
			}
		}

		public void ExposeData()
		{
			Scribe_Values.Look(ref CountAway, "countAway", defaultValue: false);
			Scribe_Values.Look(ref Name, "name");
			Scribe_Deep.Look(ref ProductAdditionalFilter, "productFilter");
		}
	}
	[HarmonyPatch(typeof(Bill_Production), "ExposeData")]
	public static class ExtendedBillData_ExposeData
	{
		public static void Postfix(Bill_Production __instance)
		{
			var storage = Find.World?.GetComponent<ExtendedBillDataStorage>();
			(storage != null ? storage.GetOrCreateExtendedDataFor(__instance) : DetachedBillData.GetOrCreate(__instance)).ExposeData();
		}
	}
	[HarmonyPatch(typeof(Bill_Production), "Clone")]
	public static class ExtendedBillData_Clone
	{
		public static void Postfix(Bill_Production __instance, Bill __result)
		{
			if (__result is Bill_Production bill)
			{
				var storage = Find.World?.GetComponent<ExtendedBillDataStorage>();
				var source = storage != null ? storage.GetExtendedDataFor(__instance) : DetachedBillData.GetOrCreate(__instance);
				var target = storage != null ? storage.GetOrCreateExtendedDataFor(bill) : DetachedBillData.GetOrCreate(bill);
				target.CloneFrom(source, cloneName: true);
			}
		}
	}
	internal static class DetachedBillData
    {
        private static readonly ConditionalWeakTable<Bill_Production, ExtendedBillData> Data = new();
        internal static ExtendedBillData GetOrCreate(Bill_Production bill) => Data.GetValue(bill, _ => new ExtendedBillData());
        internal static bool TryGet(Bill_Production bill, out ExtendedBillData data) => Data.TryGetValue(bill, out data);
    }
    public class ExtendedBillDataStorage(World world) : WorldComponent(world)
	{
		private readonly Dictionary<Bill_Production, ExtendedBillData> _store = new Dictionary<Bill_Production, ExtendedBillData>();

		private Dictionary<int, ExtendedBillData> _legacyStore = new Dictionary<int, ExtendedBillData>();

		private List<LinkedBillsSet> _linkedBillsSets = new List<LinkedBillsSet>();

		public override void ExposeData()
		{
			base.ExposeData();
			Scribe_Collections.Look(ref _linkedBillsSets, "linkedBillsSets", LookMode.Deep);
			List<int> keysWorkingList = new List<int>();
			List<ExtendedBillData> valuesWorkingList = new List<ExtendedBillData>();
			Scribe_Collections.Look(ref _legacyStore, "store", LookMode.Value, LookMode.Deep, ref keysWorkingList, ref valuesWorkingList);
			if (Scribe.mode == LoadSaveMode.LoadingVars && _linkedBillsSets == null)
			{
				_linkedBillsSets = new List<LinkedBillsSet>();
			}
		}

		public override void FinalizeInit(bool fromLoad)
		{
			MigrateLegacyBillStore();
		}

		private void MigrateLegacyBillStore()
		{
			if (_legacyStore.Count == 0)
			{
				return;
			}
			Log.Message("[Better Workbench Management] Migrating legacy bill store");
			FieldInfo loadIdGetter = typeof(Bill).GetField("loadID", BindingFlags.Instance | BindingFlags.NonPublic);
			if (loadIdGetter == null)
			{
				Log.Message("[Better Workbench Management] Cannot fetch ID field from Bills, cannot migrate legacy data.");
				return;
			}
			List<Bill_Production> list = _store.Keys.ToList();
			foreach (int billId in _legacyStore.Keys)
			{
				Bill_Production bill_Production = list.FirstOrDefault((Bill_Production b) => billId == (int)loadIdGetter.GetValue(b));
				if (bill_Production == null)
				{
					Log.Message($"[Better Workbench Management] Cannot find bill for id {billId}, cannot migrate");
					continue;
				}
				_store[bill_Production] = _legacyStore[billId];
				Log.Message($"[Better Workbench Management] Migradted bill id: {billId}");
			}
			_legacyStore.Clear();
		}

		public ExtendedBillData GetExtendedDataFor(Bill_Production bill)
		{
			if (!_store.TryGetValue(bill, out var value))
			{
				return DetachedBillData.TryGet(bill, out var detached) ? detached : null;
			}
			return value;
		}

		public ExtendedBillData GetOrCreateExtendedDataFor(Bill_Production bill)
		{
			ExtendedBillData extendedDataFor = GetExtendedDataFor(bill);
			if (extendedDataFor != null)
			{
				return extendedDataFor;
			}
			ExtendedBillData extendedBillData = new ExtendedBillData();
			_store[bill] = extendedBillData;
			return extendedBillData;
		}

		public void DeleteExtendedDataFor(Bill_Production bill)
		{
			RemoveBillFromLinkSets(bill);
			_store.Remove(bill);
		}

		public void LinkBills(Bill_Production parent, Bill_Production child)
		{
			LinkedBillsSet billSetContaining = GetBillSetContaining(parent);
			if (billSetContaining != null)
			{
				billSetContaining.Bills.Add(child);
				return;
			}
			LinkedBillsSet linkedBillsSet = new LinkedBillsSet();
			linkedBillsSet.Bills.Add(parent);
			linkedBillsSet.Bills.Add(child);
			_linkedBillsSets.Add(linkedBillsSet);
		}

		public LinkedBillsSet GetBillSetContaining(Bill_Production bill)
		{
			if (bill == null)
			{
				return null;
			}
			foreach (LinkedBillsSet linkedBillsSet in _linkedBillsSets)
			{
				if (linkedBillsSet.Bills.Contains(bill))
				{
					return linkedBillsSet;
				}
			}
			return null;
		}

		public bool IsLinkedBill(Bill_Production bill)
		{
			return GetBillSetContaining(bill) != null;
		}

		public void RemoveBillFromLinkSets(Bill_Production bill)
		{
			LinkedBillsSet billSetContaining = GetBillSetContaining(bill);
			if (billSetContaining != null)
			{
				if (billSetContaining.Bills.Count <= 2)
				{
					_linkedBillsSets.Remove(billSetContaining);
				}
				else
				{
					billSetContaining.Bills.Remove(bill);
				}
			}
		}

		public void UpdateAllLinkedBills()
		{
			foreach (LinkedBillsSet linkedBillsSet in _linkedBillsSets)
			{
				MirrorBillToLinkedBills(linkedBillsSet.Bills.First());
			}
		}

		public void MirrorBillToLinkedBills(Bill_Production sourceBill)
		{
			LinkedBillsSet billSetContaining = GetBillSetContaining(sourceBill);
			if (billSetContaining == null)
			{
				return;
			}
			foreach (Bill_Production bill in billSetContaining.Bills)
			{
				if (!bill.DeletedOrDereferenced && bill != sourceBill)
				{
					MirrorBills(sourceBill, bill, preserveTargetProduct: false, initialCopy: false);
				}
			}
		}

		public void MirrorBills(Bill_Production sourceBill, Bill_Production destinationBill, bool preserveTargetProduct, bool initialCopy = true)
		{
			if ((!preserveTargetProduct || DoFiltersMatch(sourceBill, destinationBill)) && sourceBill.ingredientFilter != null)
			{
				destinationBill.ingredientFilter?.CopyAllowancesFrom(sourceBill.ingredientFilter);
			}
			destinationBill.ingredientSearchRadius = sourceBill.ingredientSearchRadius;
			destinationBill.SetStoreMode(sourceBill.GetStoreMode(), sourceBill.GetSlotGroup());
			destinationBill.paused = sourceBill.paused;
			WorktableRestrictionData worktableRestrictionData = Find.World.GetComponent<WorktableRestrictionDataStorage>()?.GetWorktableRestrictionData(destinationBill);
			WorktableRestrictionData worktableRestrictionData2 = Find.World.GetComponent<WorktableRestrictionDataStorage>()?.GetWorktableRestrictionData(sourceBill);
			if (worktableRestrictionData != null && worktableRestrictionData.isRestricted)
			{
				worktableRestrictionData.SetWorktableRestrictionToBill(destinationBill);
			}
			else if (initialCopy || worktableRestrictionData2 == null || !worktableRestrictionData2.isRestricted)
			{
				if (sourceBill.PawnRestriction != null)
				{
					destinationBill.SetPawnRestriction(sourceBill.PawnRestriction);
				}
				else if (sourceBill.SlavesOnly)
				{
					destinationBill.SetAnySlaveRestriction();
				}
				else if (sourceBill.MechsOnly)
				{
					destinationBill.SetAnyMechRestriction();
				}
				else if (sourceBill.NonMechsOnly)
				{
					destinationBill.SetAnyNonMechRestriction();
				}
				else
				{
					destinationBill.SetAnyPawnRestriction();
				}
				destinationBill.allowedSkillRange = sourceBill.allowedSkillRange;
				if (Main.Instance.ColonyGroupsBillToPawnGroupDictGetter != null)
				{
					try
					{
						IDictionary dictionary = Main.Instance.ColonyGroupsBillToPawnGroupDictGetter();
						if (dictionary.Contains(sourceBill))
						{
							object value = dictionary[sourceBill];
							dictionary[destinationBill] = value;
						}
						else
						{
							dictionary.Remove(destinationBill);
						}
					}
					catch (Exception ex)
					{
						Log.Error("attempt to copy pawn group assignment of a bill to another bill (ColonyGroups integration)");
						Log.Error(ex.Message);
					}
				}
			}
			if (Main.Instance.ShouldMirrorSuspendedStatus())
			{
				destinationBill.suspended = sourceBill.suspended;
			}
			bool flag = CanOutputBeFiltered(destinationBill) || destinationBill.recipe?.WorkerCounter is RecipeWorkerCounter_MakeStoneBlocks || destinationBill.recipe?.WorkerCounter is RecipeWorkerCounter_ButcherAnimals;
			if ((sourceBill.repeatMode != BillRepeatModeDefOf.TargetCount) | flag)
			{
				destinationBill.repeatMode = sourceBill.repeatMode;
			}
			if (flag)
			{
				destinationBill.repeatCount = sourceBill.repeatCount;
				destinationBill.targetCount = sourceBill.targetCount;
				destinationBill.pauseWhenSatisfied = sourceBill.pauseWhenSatisfied;
				destinationBill.unpauseWhenYouHave = sourceBill.unpauseWhenYouHave;
				destinationBill.SetIncludeGroup(sourceBill.GetIncludeSlotGroup());
				destinationBill.hpRange = sourceBill.hpRange;
				ThingDef producedThingDef = sourceBill.recipe.ProducedThingDef;
				ThingDef producedThingDef2 = destinationBill.recipe.ProducedThingDef;
				if (producedThingDef != null && producedThingDef2 != null)
				{
					if ((producedThingDef.IsWeapon || producedThingDef.IsApparel) && (producedThingDef2.IsWeapon || producedThingDef2.IsApparel))
					{
						destinationBill.includeEquipped = sourceBill.includeEquipped;
					}
					if (producedThingDef.IsApparel && producedThingDef.apparel.careIfWornByCorpse && producedThingDef2.IsApparel && producedThingDef2.apparel.careIfWornByCorpse)
					{
						destinationBill.includeTainted = sourceBill.includeTainted;
					}
					if (producedThingDef.HasComp(typeof(CompQuality)) && producedThingDef2.HasComp(typeof(CompQuality)))
					{
						destinationBill.qualityRange = sourceBill.qualityRange;
					}
					if (producedThingDef.MadeFromStuff && producedThingDef2.MadeFromStuff)
					{
						destinationBill.limitToAllowedStuff = sourceBill.limitToAllowedStuff;
					}
				}
			}
			ExtendedBillData orCreateExtendedDataFor = GetOrCreateExtendedDataFor(sourceBill);
			if (orCreateExtendedDataFor != null)
			{
				GetOrCreateExtendedDataFor(destinationBill)?.CloneFrom(orCreateExtendedDataFor, !preserveTargetProduct);
			}
		}

		public static bool CanOutputBeFiltered(Bill_Production bill)
		{
			if (bill.recipe == null)
			{
				return false;
			}
			if (bill.recipe.specialProducts == null && bill.recipe.products != null)
			{
				return bill.recipe.products.Count == 1;
			}
			return false;
		}

		private bool DoFiltersMatch(Bill sourceBill, Bill destinationBill)
		{
			ThingFilter thingFilter = sourceBill.recipe?.fixedIngredientFilter;
			ThingFilter thingFilter2 = destinationBill.recipe?.fixedIngredientFilter;
			if (thingFilter == null || thingFilter2 == null)
			{
				return false;
			}
			if (thingFilter.AllowedDefCount != thingFilter2.AllowedDefCount)
			{
				return false;
			}
			foreach (ThingDef allowedThingDef in thingFilter.AllowedThingDefs)
			{
				if (thingFilter.Allows(allowedThingDef) != thingFilter2.Allows(allowedThingDef))
				{
					return false;
				}
			}
			return true;
		}
	}
	public class WorktableRestrictionDataStorage(World world) : WorldComponent(world)
	{
		private Dictionary<int, WorktableRestrictionData> _worktableRestrictionDictonary = new Dictionary<int, WorktableRestrictionData>();

		public override void ExposeData()
		{
			base.ExposeData();
			List<int> keysWorkingList = new List<int>();
			List<WorktableRestrictionData> valuesWorkingList = new List<WorktableRestrictionData>();
			if (Scribe.mode == LoadSaveMode.Saving)
			{
				keysWorkingList.AddRange(_worktableRestrictionDictonary.Keys);
				valuesWorkingList.AddRange(_worktableRestrictionDictonary.Values);
			}
			Scribe_Collections.Look(ref _worktableRestrictionDictonary, "worktableRestrictionDictonary", LookMode.Value, LookMode.Deep, ref keysWorkingList, ref valuesWorkingList);
		}

		public WorktableRestrictionData GetWorktableRestrictionData(int workTableId)
		{
			if (_worktableRestrictionDictonary.TryGetValue(workTableId, out var value))
			{
				return value;
			}
			SetWorktableRestrictionData(workTableId, new WorktableRestrictionData());
			return GetWorktableRestrictionData(workTableId);
		}

		public WorktableRestrictionData GetWorktableRestrictionData(Bill_Production bill)
		{
			if (bill?.billStack?.billGiver is Building_WorkTable building_WorkTable)
			{
				return GetWorktableRestrictionData(building_WorkTable.thingIDNumber);
			}
			return null;
		}

		public void SetWorktableRestrictionData(int workTableId, WorktableRestrictionData data)
		{
			if (_worktableRestrictionDictonary.ContainsKey(workTableId))
			{
				_worktableRestrictionDictonary[workTableId] = data;
			}
			else
			{
				_worktableRestrictionDictonary.Add(workTableId, data);
			}
		}

		public void RemoveWorktableRestrictionData(int workTableId)
		{
			if (_worktableRestrictionDictonary.ContainsKey(workTableId))
			{
				_worktableRestrictionDictonary.Remove(workTableId);
			}
		}
	}
	public class WorktableRestrictionData : IExposable
	{
		public bool isRestricted;

		public Pawn restrictionPawn;

		public bool restrictionSlavesOnly;

		public bool restrictionMechsOnly;

		public bool restrictionNonMechsOnly;

		public IntRange restrictionAllowedSkillRange = new IntRange(0, 20);

		public void ExposeData()
		{
			Scribe_Values.Look(ref isRestricted, "isRestricted", defaultValue: false);
			Scribe_References.Look(ref restrictionPawn, "restrictionPawn");
			Scribe_Values.Look(ref restrictionSlavesOnly, "restrictionSlavesOnly", defaultValue: false);
			Scribe_Values.Look(ref restrictionMechsOnly, "restrictionMechsOnly", defaultValue: false);
			Scribe_Values.Look(ref restrictionNonMechsOnly, "restrictionNonMechsOnly", defaultValue: false);
			Scribe_Values.Look(ref restrictionAllowedSkillRange, "restrictionAllowedSkillRange", new IntRange(0, 20));
		}

		public void SetWorktableRestrictionToBill(Bill_Production bill)
		{
			if (restrictionPawn != null)
			{
				bill.SetPawnRestriction(restrictionPawn);
			}
			else if (restrictionSlavesOnly)
			{
				bill.SetAnySlaveRestriction();
				bill.allowedSkillRange = restrictionAllowedSkillRange;
			}
			else if (restrictionMechsOnly)
			{
				bill.SetAnyMechRestriction();
			}
			else if (restrictionNonMechsOnly)
			{
				bill.SetAnyNonMechRestriction();
				bill.allowedSkillRange = restrictionAllowedSkillRange;
			}
			else
			{
				bill.SetAnyPawnRestriction();
				bill.allowedSkillRange = restrictionAllowedSkillRange;
			}
		}
	}
	[HarmonyPatch(typeof(Dialog_BillConfig), "DoWindowContents")]
	public static class BillConfig_DoWindowContents_Patch
	{
		private static readonly FieldInfo BillGetter = typeof(Dialog_BillConfig).GetField("bill", BindingFlags.Instance | BindingFlags.NonPublic);

		[HarmonyPostfix]
		public static void DrawFilters(Dialog_BillConfig __instance, Rect inRect)
		{
			if (!(BillGetter?.GetValue(__instance) is Bill_Production bill_Production))
			{
				return;
			}
			ExtendedBillDataStorage extendedBillDataStorage = Main.Instance.GetExtendedBillDataStorage();
			if (extendedBillDataStorage == null)
			{
				return;
			}
			extendedBillDataStorage.MirrorBillToLinkedBills(bill_Production);
			ExtendedBillData orCreateExtendedDataFor = extendedBillDataStorage.GetOrCreateExtendedDataFor(bill_Production);
			if (orCreateExtendedDataFor == null)
			{
				return;
			}
			DrawWorkTableNavigation(__instance, bill_Production, inRect);
			float num = inRect.xMin + 65f;
			Rect val = new Rect(num, inRect.yMin + 50f, 24f, 24f);
			if (Widgets.ButtonImage(val, Resources.CopyButton))
			{
				Main.Instance.BillCopyPasteHandler.DoCopy(bill_Production);
			}
			TooltipHandler.TipRegion(val, "IW.CopyJustBillsTip".Translate());
			num += 28f;
			Rect val2 = new Rect(num, inRect.yMin + 50f, 24f, 24f);
			BillCopyPaste billCopyPasteHandler = Main.Instance.BillCopyPasteHandler;
			if (billCopyPasteHandler.CanPasteInto(bill_Production))
			{
				if (Widgets.ButtonImage(val2, Resources.PasteButton))
				{
					billCopyPasteHandler.DoPasteInto(bill_Production);
				}
				TooltipHandler.TipRegion(val2, "IW.PasteBillSettings".Translate());
				num += 28f;
			}
			if (extendedBillDataStorage.IsLinkedBill(bill_Production))
			{
				Rect val3 = new Rect(num, inRect.yMin + 50f, 24f, 24f);
				if (Widgets.ButtonImage(val3, Resources.BreakLink))
				{
					extendedBillDataStorage.RemoveBillFromLinkSets(bill_Production);
				}
				TooltipHandler.TipRegion(val3, "IW.BreakLinkToOtherBillsTip".Translate());
			}
			float num2 = (inRect.width - 34f) / 3f;
			float num3 = Text.CalcHeight("IW.CountAwayLabel".Translate(), num2) + 8f;
			float num4 = num3 + 4f + Text.LineHeight + 6f + 1f + 8f + Text.LineHeight + 6f + 25f;
			float num5 = inRect.height - 50f - 100f;
			Listing_Standard listing_Standard = new Listing_Standard();
			listing_Standard.Begin(new Rect(0f, num5, num2, num4 + 25f));
			if (ExtendedBillDataStorage.CanOutputBeFiltered(bill_Production) && bill_Production.repeatMode == BillRepeatModeDefOf.TargetCount)
			{
				if (listing_Standard.ButtonText("IW.OutputFilterLabel".Translate()))
				{
					Window currentlyDrawnWindow = Find.WindowStack.currentlyDrawnWindow;
					currentlyDrawnWindow.Close();
					Find.WindowStack.Add(new Dialog_ThingFilter(orCreateExtendedDataFor, currentlyDrawnWindow));
				}
				listing_Standard.Gap(4f);
				listing_Standard.CheckboxLabeled("IW.CountAwayLabel".Translate(), ref orCreateExtendedDataFor.CountAway, "IW.CountAwayDesc".Translate());
				listing_Standard.Gap(6f);
				listing_Standard.GapLine(1f);
			}
			else
			{
				listing_Standard.Gap(num3 + listing_Standard.verticalSpacing);
				listing_Standard.Gap(4f);
				listing_Standard.Gap(Text.LineHeight + listing_Standard.verticalSpacing);
				listing_Standard.Gap(6f);
				listing_Standard.Gap(1f);
			}
			listing_Standard.Gap(8f);
			if (Find.Selector?.SingleSelectedThing is Building_WorkTable building_WorkTable)
			{
				WorktableRestrictionData worktableRestrictionData = Find.World.GetComponent<WorktableRestrictionDataStorage>()?.GetWorktableRestrictionData(building_WorkTable.thingIDNumber);
				if (worktableRestrictionData != null)
				{
					listing_Standard.CheckboxLabeled("IW.WorkbenchRestrictionLabel".Translate(), ref worktableRestrictionData.isRestricted, "IW.WorkbenchRestrictionDesc".Translate());
				}
			}
			listing_Standard.End();
		}

		private static void DrawWorkTableNavigation(Dialog_BillConfig dialog, Bill_Production bill, Rect inRect)
		{
			Building_WorkTable workTable = Find.Selector.SingleSelectedThing as Building_WorkTable;
			BillStack billStack = workTable?.BillStack;
			if (billStack == null || billStack.Count < 2)
			{
				return;
			}
			Rect val = new Rect(inRect.xMax - 38f, inRect.yMin + 4f, 14f, 24f);
			int thisBillIndexInWorkTable = billStack.Bills.FirstIndexOf((Bill b) => b == bill);
			if (thisBillIndexInWorkTable > 0)
			{
				if (Widgets.ButtonImage(val, Resources.LeftArrow))
				{
					Move(-1);
				}
				TooltipHandler.TipRegion(val, "IW.OpenPreviousBillTip".Translate());
			}
			if (thisBillIndexInWorkTable < billStack.Count - 1)
			{
				Rect val2 = new Rect(val);
				val2.xMin += 18f;
				val2.xMax += 18f;
				if (Widgets.ButtonImage(val2, Resources.RightArrow))
				{
					Move(1);
				}
				TooltipHandler.TipRegion(val2, "IW.OpenNextBillTip".Translate());
			}
			void Move(int direction)
			{
				Bill_Production bill2 = (Bill_Production)billStack.Bills[thisBillIndexInWorkTable + direction];
				dialog.Close();
				Find.WindowStack.Add(new Dialog_BillConfig(bill2, workTable.Position));
			}
		}
	}
	[HarmonyPatch(typeof(BillRepeatModeUtility), "MakeConfigFloatMenu")]
	public class BillRepeatModeUtility_MakeConfigFloatMenu_Detour
	{
		[HarmonyPrefix]
		private static bool Prefix(Bill_Production bill)
		{
			if (!Main.Instance.GetExtendedBillDataStorage().IsLinkedBill(bill))
			{
				return true;
			}
			if (Find.WindowStack.currentlyDrawnWindow is Dialog_BillConfig)
			{
				return true;
			}
			List<FloatMenuOption> options = new List<FloatMenuOption>
			{
				new FloatMenuOption("IW.ChangeLinkedBillModeText".Translate(), () =>
				{
				})
			};
			Find.WindowStack.Add(new FloatMenu(options));
			return false;
		}
	}
	[HarmonyPatch(typeof(BillStack), "Delete")]
	public static class BillStack_Delete_Detour
	{
		[HarmonyPrefix]
		public static bool Prefix(Bill bill)
		{
			if (bill is Bill_Production bill2)
			{
				Main.Instance.OnBillDeleted(bill2);
			}
			return true;
		}
	}
	[HarmonyPatch(typeof(BillStack), "DoListing")]
	public class BillStack_DoListing_Detour
	{
		public static bool BlockButtonDraw = false;

		private static readonly FieldInfo WinSizeGetter = typeof(ITab_Bills).GetField("WinSize", BindingFlags.Static | BindingFlags.NonPublic);

		private static readonly FieldInfo PasteXGetter = typeof(ITab_Bills).GetField("PasteX", BindingFlags.Static | BindingFlags.NonPublic);

		private static readonly FieldInfo PasteYGetter = typeof(ITab_Bills).GetField("PasteY", BindingFlags.Static | BindingFlags.NonPublic);

		private static readonly FieldInfo PasteSizeGetter = typeof(ITab_Bills).GetField("PasteSize", BindingFlags.Static | BindingFlags.NonPublic);

		private static Rect _vanillaPasteRect;

		public static int ReorderableGroup { get; private set; }

		public static bool Prefix()
		{
			Thing singleSelectedThing = Find.Selector.SingleSelectedThing;
			IBillGiver billGiver = singleSelectedThing as IBillGiver;
			if (billGiver == null)
			{
				return true;
			}
			if (!(singleSelectedThing is Building_WorkTable) && !Main.Instance.IsOfTypeRimFactoryBuilding(singleSelectedThing))
			{
				return true;
			}
			if (Main.Instance.ShouldAllowDragToReorder() && (int)Event.current.type == 7)
			{
				ReorderableGroup = ReorderableWidget.NewGroup((int from, int to) =>
				{
					ReorderBillInStack(billGiver.BillStack, from, to);
				}, ReorderableDirection.Vertical, new Rect(0f, 0f, (float)UI.screenWidth, (float)UI.screenHeight));
			}
			Vector2 val = (Vector2)WinSizeGetter.GetValue(null);
			float num = (float)PasteXGetter.GetValue(null);
			float num2 = (float)PasteYGetter.GetValue(null);
			float num3 = (float)PasteSizeGetter.GetValue(null);
			_vanillaPasteRect = new Rect(val.x - num, num2, num3, num3);
			if (!(singleSelectedThing is Building_WorkTable workTable))
			{
				return true;
			}
			BillCopyPaste billCopyPasteHandler = Main.Instance.BillCopyPasteHandler;
			if (!billCopyPasteHandler.CanPasteInto(workTable))
			{
				return true;
			}
			if (Widgets.ButtonImageFitted(_vanillaPasteRect, Resources.PasteButton, Color.white))
			{
				billCopyPasteHandler.DoPasteInto(workTable, link: false);
			}
			return true;
		}

		private static void ReorderBillInStack(BillStack stack, int from, int to)
		{
			if (from != to)
			{
				Bill bill = stack[from];
				int num = to - from;
				if (from < to)
				{
					num--;
				}
				stack.Reorder(bill, num);
			}
		}

		public static void Postfix()
		{
			if (!(Find.Selector.SingleSelectedThing is Building_WorkTable building_WorkTable))
			{
				return;
			}
			float num = 4f;
			float num2 = (float)PasteSizeGetter.GetValue(null);
			Rect val = new Rect(_vanillaPasteRect);
			val.xMin -= num2 + num;
			val.xMax -= num2 + num;
			BillCopyPaste billCopyPasteHandler = Main.Instance.BillCopyPasteHandler;
			if (building_WorkTable.BillStack != null && building_WorkTable.BillStack.Count > 0)
			{
				if (Widgets.ButtonImageFitted(val, Resources.CopyButton, Color.white))
				{
					billCopyPasteHandler.DoCopy(building_WorkTable);
					SoundDefOf.Tick_Low.PlayOneShotOnCamera();
				}
				TooltipHandler.TipRegion(val, "IW.CopyAllTip".Translate());
				val.xMin -= num2 + num;
				val.xMax -= num2 + num;
			}
			if (billCopyPasteHandler.CanPasteInto(building_WorkTable))
			{
				if (Widgets.ButtonImageFitted(new Rect(_vanillaPasteRect), Resources.PasteButton, Color.white))
				{
					billCopyPasteHandler.DoPasteInto(building_WorkTable, link: false);
				}
				if (Widgets.ButtonImageFitted(val, Resources.Link, Color.white))
				{
					billCopyPasteHandler.DoPasteInto(building_WorkTable, link: true);
				}
				TooltipHandler.TipRegion(val, "IW.PasteLinkTip".Translate());
			}
		}
	}
	[HarmonyPatch(typeof(Bill), "DoInterface")]
	public class Bill_DoInterface_Detour
	{
		private static readonly MethodInfo CanUnpauseGetter = typeof(Bill_Production).GetMethod("CanUnpause", BindingFlags.Instance | BindingFlags.NonPublic);

		private static bool Prefix(Bill __instance)
		{
			if (!Main.Instance.ShouldAllowDragToReorder())
			{
				return true;
			}
			BillStack_DoListing_Detour.BlockButtonDraw = __instance is Bill_Production;
			return true;
		}

		public static void Postfix(ref Bill __instance, float x, float y, float width, int index)
		{
			if (Main.Instance.ShouldAllowDragToReorder() && __instance is Bill_Production bill_Production)
			{
				Rect rect = new Rect(x, y, width, 53f);
				if (bill_Production.paused)
				{
					float num = ((!(bool)CanUnpauseGetter.Invoke(bill_Production, new object[0])) ? 0f : 24f);
					rect.height += Mathf.Max(17f, num);
				}
				ReorderableWidget.Reorderable(BillStack_DoListing_Detour.ReorderableGroup, rect);
				Rect val = new Rect(x, y + 12f, 24f, 24f);
				TooltipHandler.TipRegion(val, "DragToReorder".Translate());
				GUI.DrawTexture(val, (Texture)(object)Resources.DragHash);
			}
		}
	}
	[HarmonyPatch(typeof(Bill), "get_LabelCap")]
	public class Bill_LabelCap_Detour
	{
		[HarmonyPrefix]
		private static bool Prefix(Bill __instance, ref string __result)
		{
			if (!(__instance is Bill_Production bill))
			{
				return true;
			}
			ExtendedBillData orCreateExtendedDataFor = Main.Instance.GetExtendedBillDataStorage().GetOrCreateExtendedDataFor(bill);
			if (string.IsNullOrEmpty(orCreateExtendedDataFor?.Name))
			{
				return true;
			}
			__result = orCreateExtendedDataFor.Name;
			return false;
		}
	}
	[HarmonyPatch(typeof(Bill_Production), "DoConfigInterface")]
	public static class Bill_Production_DoConfigInterface_Detour
	{
		public static bool Prefix()
		{
			BillStack_DoListing_Detour.BlockButtonDraw = false;
			return true;
		}

		public static void Postfix(Bill_Production __instance, Rect baseRect, Color baseColor)
		{
			Texture2D tex = Resources.BestStockpile;
			BillStoreModeDef mode = BillStoreModeDefOf.DropOnFloor;
			TaggedString taggedString = "IW.ClickToDropTip".Translate();
			if (__instance.GetStoreMode() == BillStoreModeDefOf.DropOnFloor)
			{
				tex = Resources.DropOnFloor;
				mode = BillStoreModeDefOf.BestStockpile;
				taggedString = "IW.ClickToTakeToStockpileTip".Translate();
			}
			ExtendedBillDataStorage extendedBillDataStorage = Main.Instance.GetExtendedBillDataStorage();
			Rect val = new Rect(baseRect.xMax - 110f, baseRect.y, 24f, 24f);
			if (Widgets.ButtonImage(val, tex, baseColor))
			{
				__instance.SetStoreMode(mode);
			}
			TooltipHandler.TipRegion(val, taggedString);
			float num = val.xMin - 28f;
			BillCopyPaste billCopyPasteHandler = Main.Instance.BillCopyPasteHandler;
			Rect val2 = new Rect(num, baseRect.y, 24f, 24f);
			if (billCopyPasteHandler.CanPasteInto(__instance))
			{
				if (Widgets.ButtonImage(val2, Resources.PasteButton, baseColor))
				{
					billCopyPasteHandler.DoPasteInto(__instance);
				}
				TooltipHandler.TipRegion(val2, "IW.PasteBillSettings".Translate());
				num -= 28f;
			}
			Rect val3 = new Rect(num, baseRect.y, 24f, 24f);
			if (extendedBillDataStorage.IsLinkedBill(__instance))
			{
				if (Widgets.ButtonImage(val3, Resources.BreakLink, baseColor))
				{
					extendedBillDataStorage.RemoveBillFromLinkSets(__instance);
				}
				TooltipHandler.TipRegion(val3, "IW.BreakLinkToOtherBillsTip".Translate());
			}
		}
	}
	[HarmonyPatch(typeof(Bill_Production), "get_RepeatInfoText")]
	public class Bill_Production_RepeatInfoText_Detour
	{
		[HarmonyPrefix]
		private static bool Prefix(Bill_Production __instance, ref string __result)
		{
			if (__instance.repeatMode != BillRepeatModeDefOf.TargetCount || !__instance.pauseWhenSatisfied)
			{
				return true;
			}
			int num = __instance.recipe.WorkerCounter.CountProducts(__instance);
			__result = $"({__instance.unpauseWhenYouHave}) {num}/{__instance.targetCount}";
			return false;
		}
	}
	[HarmonyPatch(typeof(Building), "Destroy")]
	public class Building_Destroy_Detour
	{
		public static bool Prefix(Building __instance)
		{
			if (__instance is Building_WorkTable building_WorkTable)
			{
				Find.World?.GetComponent<WorktableRestrictionDataStorage>()?.RemoveWorktableRestrictionData(building_WorkTable.thingIDNumber);
				if (building_WorkTable.BillStack?.Bills != null)
				{
					foreach (Bill bill2 in building_WorkTable.BillStack.Bills)
					{
						if (bill2 is Bill_Production bill)
						{
							Main.Instance.OnBillDeleted(bill);
						}
					}
				}
			}
			return true;
		}
	}
	[HarmonyPatch(typeof(ITab_Bills), "TabUpdate")]
	public static class ITab_Bills_TabUpdate_Detour
	{
		private static readonly FieldInfo MouseOverBillGetter = typeof(ITab_Bills).GetField("mouseoverBill", BindingFlags.Instance | BindingFlags.NonPublic);

		[HarmonyPrefix]
		public static bool Prefix(ref ITab_Bills __instance)
		{
			if (!(MouseOverBillGetter.GetValue(__instance) is Bill_Production bill_Production))
			{
				return true;
			}
			if (BillUtility.Clipboard != null)
			{
				Main.Instance.BillCopyPasteHandler.DoCopy(bill_Production);
				BillUtility.Clipboard = null;
			}
			Main.Instance.GetExtendedBillDataStorage().MirrorBillToLinkedBills(bill_Production);
			return true;
		}
	}
	[HarmonyPatch(typeof(RecipeWorkerCounter), "CountProducts")]
	public static class RecipeWorkerCounter_CountProducts_Detour
	{
		public static void Postfix(ref RecipeWorkerCounter __instance, ref int __result, ref Bill_Production bill)
		{
			ThingDef product = bill.recipe?.products?.FirstOrDefault()?.thingDef;
			if (product == null || bill.Map == null)
				return;

			var data = Main.Instance.GetExtendedBillDataStorage()?.GetExtendedDataFor(bill);
			if (data?.ProductAdditionalFilter != null)
			{
				foreach (ThingDef additional in data.ProductAdditionalFilter.AllowedThingDefs)
				{
					if (additional != product)
						__result += CountProducts(data, additional, bill, __instance, defaultProduct: false);
				}
			}
			if (ExtendedBillDataStorage.CanOutputBeFiltered(bill))
				__result += CountProducts(data, product, bill, __instance, defaultProduct: true);
		}

		public static int CountProducts(ExtendedBillData extendedBillData, ThingDef productThingDef, Bill_Production bill, RecipeWorkerCounter recipeWorkerCounter, bool defaultProduct)
		{
			int num = 0;
			var map = bill.Map;
			var slotGroup = bill.GetIncludeSlotGroup();
			bool includeNonHumans = Main.Instance.ShouldCountCarriedByNonHumans();
			if (bill.includeEquipped)
			{
				if (!defaultProduct)
				{
					foreach (Pawn pawn in map.mapPawns.FreeColonistsSpawned)
					{
						num += CountPawnApparel(pawn, recipeWorkerCounter, bill, productThingDef);
						num += CountPawnEquipment(pawn, recipeWorkerCounter, bill, productThingDef);
						num += CountPawnInventory(pawn, recipeWorkerCounter, bill, productThingDef);
					}
				}
				if (includeNonHumans)
				{
					foreach (Pawn pawn in AllNonHumanPawnsToCount(map.mapPawns).Distinct())
					{
						num += CountPawnApparel(pawn, recipeWorkerCounter, bill, productThingDef);
						num += CountPawnEquipment(pawn, recipeWorkerCounter, bill, productThingDef);
					}
				}
			}
			if (extendedBillData?.CountAway == true)
			{
				foreach (Pawn item3 in (IEnumerable<Pawn>)PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction)
				{
					if (item3.GetOriginMap() == bill.Map)
					{
						num += CountPawnInventory(item3, recipeWorkerCounter, bill, productThingDef);
						num += CountPawnCarryTracker(item3, recipeWorkerCounter, bill, productThingDef);
						if (bill.includeEquipped)
						{
							num += CountPawnApparel(item3, recipeWorkerCounter, bill, productThingDef);
							num += CountPawnEquipment(item3, recipeWorkerCounter, bill, productThingDef);
						}
					}
				}
			}
			if (slotGroup != null)
				return defaultProduct ? num : num + CountMatchingThingsIn(slotGroup.HeldThings, recipeWorkerCounter, bill, productThingDef);

			if (!defaultProduct)
			{
				var carriers = includeNonHumans
					? map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer)
					: map.mapPawns.FreeColonistsSpawned;
				foreach (Pawn pawn in carriers)
					num += CountPawnCarryTracker(pawn, recipeWorkerCounter, bill, productThingDef);
			}

			if (Main.Instance.ShouldCountInventory())
			{
				if (!bill.includeEquipped)
				{
					foreach (Pawn pawn in map.mapPawns.FreeColonistsSpawned)
						num += CountPawnInventory(pawn, recipeWorkerCounter, bill, productThingDef);
				}
				if (includeNonHumans)
				{
					foreach (Pawn pawn in AllNonHumanPawnsToCount(map.mapPawns).Distinct())
						num += CountPawnInventory(pawn, recipeWorkerCounter, bill, productThingDef);
				}
			}

			var spawnedThings = map.listerThings.ThingsOfDef(productThingDef);
			if (productThingDef.CountAsResource && !bill.includeEquipped && (bill.includeTainted || !productThingDef.IsApparel || !productThingDef.apparel.careIfWornByCorpse) && bill.hpRange.min == 0f && bill.hpRange.max == 1f && bill.qualityRange.min == QualityCategory.Awful && bill.qualityRange.max == QualityCategory.Legendary && !bill.limitToAllowedStuff)
			{
				if (!defaultProduct)
					num += map.resourceCounter.GetCount(productThingDef);
				if (Main.Instance.ShouldCountOutsideStockpiles())
				{
					foreach (Thing thing in spawnedThings)
					{
						if (thing.Position != IntVec3.Invalid && !thing.IsNotFresh() && thing.GetSlotGroup() == null && !thing.Fogged())
							num += thing.stackCount;
					}
				}
				return num;
			}

			// The vanilla List<Thing> scan counts one per matching stack.
			foreach (Thing thing in spawnedThings)
			{
				if ((!defaultProduct || thing.stackCount != 1) && recipeWorkerCounter.CountValidThing(thing, bill, productThingDef))
					num += defaultProduct ? thing.stackCount - 1 : thing.stackCount;
			}
			if (defaultProduct)
				return num;

			foreach (IHaulSource source in map.haulDestinationManager.AllHaulSourcesListForReading)
				num += CountMatchingThingsIn(source.GetDirectlyHeldThings(), recipeWorkerCounter, bill, productThingDef);
			if (productThingDef.Minifiable)
			{
				foreach (MinifiedThing thing in map.listerThings.ThingsInGroup(ThingRequestGroup.MinifiedThing))
				{
					if (recipeWorkerCounter.CountValidThing(thing.InnerThing, bill, productThingDef))
						num += thing.stackCount * thing.InnerThing.stackCount;
				}
			}
			return num;
		}

		private static IEnumerable<Pawn> AllNonHumanPawnsToCount(MapPawns mapPawns)
		{
			return mapPawns.SpawnedColonyAnimals.Concat(mapPawns.SpawnedColonyMechs).Concat(mapPawns.SpawnedColonySubhumansPlayerControlled);
		}

		private static int CountPawnApparel(Pawn pawn, RecipeWorkerCounter counter, Bill_Production bill, ThingDef productThingDef)
		{
			if (pawn.apparel != null)
			{
				return CountMatchingThingsIn(pawn.apparel.WornApparel.Cast<Thing>(), counter, bill, productThingDef);
			}
			return 0;
		}

		private static int CountPawnEquipment(Pawn pawn, RecipeWorkerCounter counter, Bill_Production bill, ThingDef productThingDef)
		{
			if (pawn.equipment != null)
			{
				return CountMatchingThingsIn(pawn.equipment.AllEquipmentListForReading.Cast<Thing>(), counter, bill, productThingDef);
			}
			return 0;
		}

		private static int CountPawnInventory(Pawn pawn, RecipeWorkerCounter counter, Bill_Production bill, ThingDef productThingDef)
		{
			if (pawn.inventory != null)
			{
				return CountMatchingThingsIn(pawn.inventory.innerContainer, counter, bill, productThingDef);
			}
			return 0;
		}

		private static int CountPawnCarryTracker(Pawn pawn, RecipeWorkerCounter counter, Bill_Production bill, ThingDef productThingDef)
		{
			if (pawn.carryTracker != null)
			{
				Thing carried = pawn.carryTracker.CarriedThing;
				return carried != null && counter.CountValidThing(carried.GetInnerIfMinified(), bill, productThingDef) ? carried.stackCount : 0;
			}
			return 0;
		}

		private static int CountMatchingThingsIn(IEnumerable<Thing> things, RecipeWorkerCounter counterClass, Bill_Production bill, ThingDef productThingDef)
		{
			int num = 0;
			foreach (Thing thing in things)
			{
				Thing innerIfMinified = thing.GetInnerIfMinified();
				if (counterClass.CountValidThing(innerIfMinified, bill, productThingDef))
				{
					num += innerIfMinified.stackCount;
				}
			}
			return num;
		}
	}
	[HarmonyPatch(typeof(RecipeWorkerCounter))]
	public static class RecipeWorkerCounter_GetCarriedCount_Patch
	{
		private static List<Pawn> cachedResult = new List<Pawn>();

		[HarmonyPatch("GetCarriedCount")]
        [HarmonyTranspiler]
		public static IEnumerable<CodeInstruction> GetCarriedCount(IEnumerable<CodeInstruction> instructions)
		{
			bool found = false;
			foreach (CodeInstruction instruction in instructions)
			{
				if (instruction.Calls(AccessTools.Method(typeof(MapPawns), nameof(MapPawns.SpawnedPawnsInFaction), new[] { typeof(Faction) })))
				{
					found = true;
					yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(RecipeWorkerCounter_GetCarriedCount_Patch), "GetCarriedCount_Hook")).MoveLabelsFrom(instruction).MoveBlocksFrom(instruction);
				}
				else
				{
					yield return instruction;
				}
			}
			if (!found)
			{
				Log.Error("ImprovedWorkbenches: GetCarriedCount transpiller failed.");
			}
		}

		private static List<Pawn> GetCarriedCount_Hook(MapPawns mapPawns, Faction faction)
		{
			if (!Main.Instance.ShouldCountCarriedByNonHumans())
			{
				return mapPawns.FreeColonistsSpawned;
			}
			return mapPawns.SpawnedPawnsInFaction(faction);
		}
	}
	[HarmonyPatch(typeof(Selector), "Select")]
	public static class Open_Bills_Tab_On_Select
	{
		public static void Postfix(Selector __instance)
		{
			if (!Main.Instance.ShouldExpandBillsTab())
			{
				return;
			}
			try
			{
				if (__instance.NumSelected != 1)
				{
					return;
				}
				List<InspectTabBase> list = GetTabsOfAnySelectedThingWeCareAbout(__instance)?.ToList();
				if (list == null)
				{
					return;
				}
				MainTabWindow_Inspect mainTabWindow_Inspect = (MainTabWindow_Inspect)MainButtonDefOf.Inspect.TabWindow;
				Type openTabType = mainTabWindow_Inspect.OpenTabType;
				if (openTabType != null)
				{
					foreach (InspectTabBase item in list)
					{
						if (item.GetType() == openTabType)
						{
							return;
						}
					}
				}
				InspectTabBase inspectTabBase = list.FirstOrDefault((InspectTabBase t) => t is ITab_Storage || t is ITab_Bills);
				if (inspectTabBase != null)
				{
					inspectTabBase.OnOpen();
					mainTabWindow_Inspect.OpenTabType = inspectTabBase.GetType();
				}
			}
			catch (Exception ex)
			{
				Log.Message("[Better Workbench Management] Error trying to select bill or storage tab. Please report this to the Better Workbench Management mod page");
				Log.Error("[Better Workbench Management] " + ex.Message);
				Log.Error("[Better Workbench Management] " + ex.StackTrace);
			}
		}

		private static IEnumerable<InspectTabBase> GetTabsOfAnySelectedThingWeCareAbout(Selector __instance)
		{
			if (__instance.SelectedZone is Zone_Stockpile zone_Stockpile)
			{
				return zone_Stockpile.GetInspectTabs();
			}
			if (__instance.SingleSelectedThing is Building_WorkTable building_WorkTable)
			{
				return building_WorkTable.GetInspectTabs();
			}
			if (__instance.SingleSelectedThing is Building_Storage building_Storage)
			{
				if (ModLister.HasActiveModWithName("LWM's Deep Storage"))
				{
					return null;
				}
				return building_Storage.GetInspectTabs();
			}
			return null;
		}
	}
	[HarmonyPatch]
	public class Widgets_ButtonImage_Detour
	{
		[HarmonyTargetMethod]
		public static MethodInfo TargetMethod(Harmony inst)
		{
			try
			{
				return AccessTools.Method(typeof(Widgets), "ButtonImage", new Type[5]
				{
					typeof(Rect),
					typeof(Texture2D),
					typeof(Color),
					typeof(bool),
					typeof(string)
				});
			}
			catch (Exception)
			{
				return null;
			}
		}

		private static bool Prefix(ref bool __result, Rect butRect, Texture2D tex, Color baseColor, bool doMouseoverSound)
		{
			Main instance = Main.Instance;
			if (instance == null || !instance.ShouldAllowDragToReorder())
			{
				return true;
			}
			if (BillStack_DoListing_Detour.BlockButtonDraw)
			{
				__result = false;
				return false;
			}
			return true;
		}
	}
	[HarmonyPatch(typeof(Window), "PreClose")]
	public static class BillConfig_PreClose_Detour
	{
		private static readonly FieldInfo BillGetter = typeof(Dialog_BillConfig).GetField("bill", BindingFlags.Instance | BindingFlags.NonPublic);

		[HarmonyPostfix]
		public static void Postfix(Window __instance)
		{
			if (__instance.GetType() != typeof(Dialog_BillConfig) || !(BillGetter?.GetValue(__instance) is Bill_Production bill_Production) || bill_Production == null || !(Find.Selector?.SingleSelectedThing is Building_WorkTable building_WorkTable))
			{
				return;
			}
			WorktableRestrictionData workbenchRestrictionData = Find.World.GetComponent<WorktableRestrictionDataStorage>()?.GetWorktableRestrictionData(building_WorkTable.thingIDNumber);
			if (workbenchRestrictionData == null || !workbenchRestrictionData.isRestricted || (workbenchRestrictionData.restrictionPawn == bill_Production.PawnRestriction && workbenchRestrictionData.restrictionSlavesOnly == bill_Production.SlavesOnly && workbenchRestrictionData.restrictionMechsOnly == bill_Production.MechsOnly && workbenchRestrictionData.restrictionNonMechsOnly == bill_Production.NonMechsOnly && workbenchRestrictionData.restrictionAllowedSkillRange == bill_Production.allowedSkillRange))
			{
				return;
			}
			workbenchRestrictionData.restrictionPawn = bill_Production.PawnRestriction;
			workbenchRestrictionData.restrictionSlavesOnly = bill_Production.SlavesOnly;
			workbenchRestrictionData.restrictionMechsOnly = bill_Production.MechsOnly;
			workbenchRestrictionData.restrictionNonMechsOnly = bill_Production.NonMechsOnly;
			workbenchRestrictionData.restrictionAllowedSkillRange = bill_Production.allowedSkillRange;
			if (building_WorkTable.BillStack?.Bills == null)
			{
				return;
			}
			if (workbenchRestrictionData.restrictionPawn != null)
			{
				building_WorkTable.BillStack.Bills.ForEach((Bill b) =>
				{
					b.SetPawnRestriction(workbenchRestrictionData.restrictionPawn);
					b.allowedSkillRange = workbenchRestrictionData.restrictionAllowedSkillRange;
				});
			}
			else if (workbenchRestrictionData.restrictionSlavesOnly)
			{
				building_WorkTable.BillStack.Bills.ForEach((Bill b) =>
				{
					b.SetAnySlaveRestriction();
					b.allowedSkillRange = workbenchRestrictionData.restrictionAllowedSkillRange;
				});
			}
			else if (workbenchRestrictionData.restrictionMechsOnly)
			{
				building_WorkTable.BillStack.Bills.ForEach((Bill b) =>
				{
					b.SetAnyMechRestriction();
					b.allowedSkillRange = workbenchRestrictionData.restrictionAllowedSkillRange;
				});
			}
			else if (workbenchRestrictionData.restrictionNonMechsOnly)
			{
				building_WorkTable.BillStack.Bills.ForEach((Bill b) =>
				{
					b.SetAnyNonMechRestriction();
					b.allowedSkillRange = workbenchRestrictionData.restrictionAllowedSkillRange;
				});
			}
			else
			{
				building_WorkTable.BillStack.Bills.ForEach((Bill b) =>
				{
					b.SetAnyPawnRestriction();
					b.allowedSkillRange = workbenchRestrictionData.restrictionAllowedSkillRange;
				});
			}
		}
	}
	public class CompPawnOriginalMap : ThingComp
	{
		public Map OriginMap;

		public bool HasOriginMap()
		{
			return OriginMap != null;
		}

		public void SetOriginMap(Map map)
		{
			OriginMap = map;
		}

		public override void PostExposeData()
		{
			base.PostExposeData();
			Faction faction = parent.Faction;
			if (faction != null && faction.IsPlayer)
			{
				Scribe_References.Look(ref OriginMap, "OriginMap");
			}
		}
	}
	public static class PawnExtensions
	{
		public static bool HasOriginMap(this Pawn pawn)
		{
			return pawn.GetComp<CompPawnOriginalMap>()?.HasOriginMap() ?? false;
		}

		public static void SetOriginMap(this Pawn pawn, Map map)
		{
			pawn.GetComp<CompPawnOriginalMap>()?.SetOriginMap(map);
		}

		public static Map GetOriginMap(this Pawn pawn)
		{
			return pawn.GetComp<CompPawnOriginalMap>()?.OriginMap ?? null;
		}
	}
	[StaticConstructorOnStartup]
	public class Main
	{
		[HarmonyPatch(typeof(World), "FinalizeInit")]
		private static class Patch_FinalizeInit
		{
			private static void Postfix()
			{
				Instance._extendedBillDataStorage = Find.World.GetComponent<ExtendedBillDataStorage>();
				Instance.BillCopyPasteHandler.Clear();
			}
		}

		public readonly BillCopyPaste BillCopyPasteHandler = new BillCopyPaste();

		private ExtendedBillDataStorage _extendedBillDataStorage;

		private bool _isRimfactoryLoaded;

		private Type _rimFactoryBillsTabType;

		private Type _rimFactoryBuildingType;

		private bool _isNoMaxBillsLoaded;

		internal static Main Instance { get; private set; }

		public Func<IDictionary> ColonyGroupsBillToPawnGroupDictGetter { get; private set; }

		public Main(Harmony harmony)
		{
			Instance = this;
			IntegrateWithOutfitter(harmony);
			IntegrateWithRimFactory();
			IntegrateWithNoMaxBills();
			IntegrateWithColonyGroups();
		}

		private void IntegrateWithOutfitter(Harmony harmony)
		{
			try
			{
				Type typeInAnyAssembly = GenTypes.GetTypeInAnyAssembly("Outfitter.TabPatch.ITab_Bills_Patch");
				if (!(typeInAnyAssembly == null))
				{
					Log.Message("[Better Workbench Management] Adding support for Outfitter");
					MethodInfo method = typeInAnyAssembly.GetMethod("DoListing");
					MethodInfo method2 = typeof(BillStack_DoListing_Detour).GetMethod("Prefix");
					MethodInfo method3 = typeof(BillStack_DoListing_Detour).GetMethod("Postfix");
					harmony.Patch(method, new HarmonyMethod(method2), new HarmonyMethod(method3));
				}
			}
			catch (Exception ex)
			{
				Log.Message("[Better Workbench Management] Exception while trying to detect Outfitter:");
				Log.Error("[Better Workbench Management] " + ex.Message);
				Log.Error("[Better Workbench Management] " + ex.StackTrace);
			}
		}

		private void IntegrateWithRimFactory()
		{
			_isRimfactoryLoaded = false;
			try
			{
				_rimFactoryBillsTabType = GenTypes.GetTypeInAnyAssembly("ProjectRimFactory.SAL3.UI.ITab_SAL3Bills");
				if (!(_rimFactoryBillsTabType == null))
				{
					Log.Message("[Better Workbench Management] Adding support for ProjectRimFactory");
					_rimFactoryBuildingType = GenTypes.GetTypeInAnyAssembly("ProjectRimFactory.SAL3.Things.Assemblers.Building_DynamicBillGiver");
					_isRimfactoryLoaded = true;
				}
			}
			catch (Exception ex)
			{
				Log.Message("[Better Workbench Management] Exception while trying to detect RimFactory:");
				Log.Error("[Better Workbench Management] " + ex.Message);
				Log.Error("[Better Workbench Management] " + ex.StackTrace);
			}
		}

		private void IntegrateWithNoMaxBills()
		{
			try
			{
				if (!(GenTypes.GetTypeInAnyAssembly("NoMaxBills.Patch_BillStack_DoListing") == null))
				{
					Log.Message("[Better Workbench Management] Adding support for No Max Bills");
					_isNoMaxBillsLoaded = true;
				}
			}
			catch (Exception ex)
			{
				Log.Message("[Better Workbench Management] Exception while trying to detect NoMaxBills:");
				Log.Error("[Better Workbench Management] " + ex.Message);
				Log.Error("[Better Workbench Management] " + ex.StackTrace);
			}
		}

		private void IntegrateWithColonyGroups()
		{
			try
			{
				Type typeInAnyAssembly = GenTypes.GetTypeInAnyAssembly("TacticalGroups.HarmonyPatches_GroupBills");
				if (!(typeInAnyAssembly == null))
				{
					Log.Message("Adding support for Colony Groups");
					MethodInfo getMethod = AccessTools.Property(typeInAnyAssembly, "BillsSelectedGroup").GetMethod;
					Log.Message("getterMethodInfo: " + getMethod);
					ColonyGroupsBillToPawnGroupDictGetter = (Func<IDictionary>)Delegate.CreateDelegate(typeof(Func<IDictionary>), getMethod);
				}
			}
			catch (Exception ex)
			{
				Log.Error("Exception while trying to detect the Colony Groups mod:");
				Log.Error(ex.Message);
				Log.Error(ex.StackTrace);
			}
		}

		public bool IsOfTypeRimFactoryBillsTab(InspectTabBase tab)
		{
			if (_isRimfactoryLoaded)
			{
				return tab?.GetType() == _rimFactoryBillsTabType;
			}
			return false;
		}

		public bool IsOfTypeRimFactoryBuilding(Thing obj)
		{
			if (_isRimfactoryLoaded)
			{
				return obj?.GetType().IsSubclassOf(_rimFactoryBuildingType) ?? false;
			}
			return false;
		}

		public bool ShouldExpandBillsTab()
		{
			return ModSettings_ImprovedWorkbenches._expandBillsTab;
		}

		public bool ShouldAllowDragToReorder()
		{
			return ModSettings_ImprovedWorkbenches._enableDragToReorder;
		}

		public bool ShouldMirrorSuspendedStatus()
		{
			return ModSettings_ImprovedWorkbenches._mirrorSuspendedStatus;
		}

		public bool ShouldDropOnFloorByDefault()
		{
			return ModSettings_ImprovedWorkbenches._dropOnFloorByDefault;
		}

		public bool ShouldCountOutsideStockpiles()
		{
			return ModSettings_ImprovedWorkbenches._countOutsideStockpiles;
		}

		public bool ShouldCountInventory()
		{
			return ModSettings_ImprovedWorkbenches._countInventory;
		}

		public bool ShouldCountCarriedByNonHumans()
		{
			return ModSettings_ImprovedWorkbenches._countCarriedByNonHumans;
		}

		public ExtendedBillDataStorage GetExtendedBillDataStorage()
		{
			return _extendedBillDataStorage;
		}

		public void OnBillDeleted(Bill_Production bill)
		{
			_extendedBillDataStorage?.DeleteExtendedDataFor(bill);
			BillCopyPasteHandler.RemoveBill(bill);
		}

		public int GetMaxBills()
		{
			if (!_isNoMaxBillsLoaded)
			{
				return 15;
			}
			return 125;
		}
	}
	[StaticConstructorOnStartup]
	public class Resources
	{
		public static readonly Texture2D CopyButton = ContentFinder<Texture2D>.Get("UI/Buttons/Copy");

		public static readonly Texture2D PasteButton = ContentFinder<Texture2D>.Get("UI/Buttons/Paste");

		public static readonly Texture2D DragHash = ContentFinder<Texture2D>.Get("UI/Buttons/DragHash");

		public static readonly Texture2D BreakLink = ContentFinder<Texture2D>.Get("BreakLink");

		public static readonly Texture2D Link = ContentFinder<Texture2D>.Get("Link");

		public static readonly Texture2D LeftArrow = ContentFinder<Texture2D>.Get("LeftArrow");

		public static readonly Texture2D RightArrow = ContentFinder<Texture2D>.Get("RightArrow");

		public static readonly Texture2D Rename = ContentFinder<Texture2D>.Get("UI/Buttons/Rename");

		public static readonly Texture2D DropOnFloor = ContentFinder<Texture2D>.Get("DropOnFloor");

		public static readonly Texture2D BestStockpile = ContentFinder<Texture2D>.Get("BestStockpile");
	}
}
namespace ImprovedWorkbenches.Detours
{
	[HarmonyPatch(typeof(BillUtility), "MakeNewBill")]
	public class BillUtility_MakeNewBill_Detour
	{
		public static void Postfix(ref Bill __result)
		{
			if (!(__result is Bill_Production bill_Production))
			{
				return;
			}
			if (Main.Instance.ShouldDropOnFloorByDefault())
			{
				bill_Production?.SetStoreMode(BillStoreModeDefOf.DropOnFloor);
			}
			if (Find.Selector.SingleSelectedThing is Building_WorkTable building_WorkTable)
			{
				WorktableRestrictionData worktableRestrictionData = Find.World.GetComponent<WorktableRestrictionDataStorage>()?.GetWorktableRestrictionData(building_WorkTable.thingIDNumber);
				if (worktableRestrictionData != null && worktableRestrictionData.isRestricted)
				{
					worktableRestrictionData.SetWorktableRestrictionToBill(bill_Production);
				}
			}
		}
	}
	[HarmonyPatch(typeof(Pawn), "DeSpawn")]
	internal class Pawn_DeSpawn_Detour
	{
		public static void Prefix(Pawn __instance)
		{
			if (__instance?.Map?.IsPlayerHome == true && __instance?.Faction?.IsPlayer == true)
			{
				__instance.SetOriginMap(__instance.Map);
			}
		}
	}
	[HarmonyPatch(typeof(Pawn), "SpawnSetup")]
	internal class Pawn_SpawnSetup_Detour
	{
		public static void Postfix(Pawn __instance, Map map, bool respawningAfterLoad)
		{
			if (__instance.HasOriginMap() && map.IsPlayerHome)
			{
				__instance.SetOriginMap(null);
			}
		}
	}
}


