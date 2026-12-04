using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MachineChip
{
	// Dr. Jackson drops by, gives away the machine modules and two decryption chips.
	// The decryption chips work in the cryptographic desequencer and turn corrupted / ruined modules into new machine modules.
	public static class JacksonVisit
	{
		public const string FarmBlueprintId = "machine_chip_bp_farm";
		public const string GeneralBlueprintId = "machine_chip_bp_general";

		private const string FlagKey = "MachineChip.jackson_visit_done";
		private const string ClientId = "mc_jackson_visit";
		private const int DaysNeeded = 12;
		private const int CashNeeded = 1000;

		// progress target of the decryption chips. The desequencer adds 33 per night at base speed,
		// so 50 is about a day and a half (modules that raise the machine's speed make it faster).
		private const int ProgressTarget = 50;

		// ---------- visit ----------

		public static bool IsDone()
		{
			Dictionary<string, string> data = PlayerStore.Instance != null ? PlayerStore.Instance.ModData() : null;
			return data != null && data.ContainsKey(FlagKey);
		}

		public static void Reset()
		{
			Dictionary<string, string> data = PlayerStore.Instance != null ? PlayerStore.Instance.ModData() : null;
			data?.Remove(FlagKey);
		}

		private static bool IsDue()
		{
			PlayerStore ps = PlayerStore.Instance;
			if (ps == null || StoreStation.Instance == null || IsDone())
			{
				return false;
			}
			bool knowsJackson = ps.storeClientData.isJacksonIntroduced || ps.skipIntro;
			if (!knowsJackson)
			{
				return false;
			}
			return StoreStation.Instance.dayCounter >= DaysNeeded || ps.playerCash >= CashNeeded;
		}

		public static void OnGenerateCustomer(StoreClientManager manager)
		{
			try
			{
				if (manager == null || !IsDue())
				{
					return;
				}
				foreach (StoreClient existing in manager.clientStack)
				{
					if (existing != null && existing.identifier == ClientId)
					{
						return;
					}
				}
				manager.AddClient(CreateClient());
			}
			catch (Exception e)
			{
				Debug.LogError("[MachineChip] Jackson visit failed: " + e);
			}
		}

		private static StoreClient CreateClient()
		{
			StoreClient client = new StoreClient();
			client.identifier = ClientId;
			client.displayName = LocHelper.GetLocalizedClientName("name_dr._jackson");
			client.spriteName = SpriteDict.GetInventorSpriteName();
			client.clientFaction = "FACTION_LOWER_LEVEL";
			client.nonShootable = true;
			client.isMultiBuyDisabled = true;
			client.isBargainAvailable = false;
			client.dismissable = false;
			client.clientIntent = StoreClient.ClientIntent.SELL;
			string name = client.displayName;
			client.mainDialogue.SetText(name, "Finally made some time to stop by.")
				.NextDialogue()
				.SetText(name, "Been working on these for a while. Got no use for them anymore.")
				.NextDialogue()
				.SetText(name, "Take them.")
				.SetEndAction(() =>
				{
					PlayerStore ps = PlayerStore.Instance;
					ps.AddDirectSellingItemToTable(ModHelper.SpawnItem(MachineChipMod.FarmId), isOwend: true);
					ps.AddDirectSellingItemToTable(ModHelper.SpawnItem(MachineChipMod.GeneralId), isOwend: true);
					ps.AddDirectSellingItemToTable(ModHelper.SpawnItem(FarmBlueprintId), isOwend: true);
					ps.AddDirectSellingItemToTable(ModHelper.SpawnItem(GeneralBlueprintId), isOwend: true);
					ps.ModData()[FlagKey] = "1";
					client.dismissable = true;
				});
			return client;
		}

		// ---------- decryption chips ----------

		public static GameItem CreateBlueprint(string id, string targetId, string name, string description, string sprite)
		{
			GameItem item = ItemDirectory.CreateEmptyItem(id);
			item.name = name;
			item.shortDescription = description;
			item.flavorText = "";
			item.unitValue = 220L;
			item.SetSpriteAndShapeFromMod(MachineChipMod.ModId, sprite);
			if (!item.useSpriteFromMod)
			{
				item.SetSpriteAndShape("Items/items_tool", "sec_module");
			}
			item.ModifyTag("DESEQUENCER_TARGET_ID_TAG", (TagState state) =>
			{
				state.Enable().SetString(targetId);
			});
			MachineProgressHelper.InitProgressSourceItem(item, ProgressTarget);
			AudioHelper.InitSmallModule(item);
			return item;
		}

		private static bool IsBlueprint(GameItem item)
		{
			return item != null && (item.identifier == FarmBlueprintId || item.identifier == GeneralBlueprintId);
		}

		private static bool IsRuinedModule(GameItem item)
		{
			return item != null && (item.identifier == "system_module_corrupt" || item.identifier == "system_module_ruined");
		}

		private static readonly HashSet<GameItem> patched = new HashSet<GameItem>();

		// teach the desequencers about our chips
		public static void PatchDesequencers()
		{
			foreach (GameItem machine in EmporiumEntry.Instance.GetAllItems())
			{
				if (machine == null || machine.contentWindow == null || !machine.IsTag("DESEQUENCER_STATE_TAG") || patched.Contains(machine))
				{
					continue;
				}
				try
				{
					GameSlotInventory chipSlot = First(machine, "chip");
					GameSlotInventory inputSlot = First(machine, "input");
					GameSlotInventory outputSlot = First(machine, "output");
					GameSlotInventory powerSlot = First(machine, "power");
					List<GameInventory> modules = ChipHud.Storages(machine, "module");
					if (chipSlot == null || inputSlot == null || outputSlot == null || powerSlot == null || modules.Count == 0)
					{
						continue;
					}
					patched.Add(machine);
					GameInventory moduleInv = modules[0];

					Func<GameItem, GameInventory, bool> oldInput = inputSlot.mayInventoryAddItemFunc;
					inputSlot.mayInventoryAddItemFunc = (GameItem it, GameInventory inv) =>
					{
						if (IsRuinedModule(it))
						{
							return GeneralHelper.IsItemOwned(it);
						}
						return oldInput != null && oldInput(it, inv);
					};
					Func<GameItem, GameInventory, bool> oldOutput = outputSlot.mayInventoryAddItemFunc;
					outputSlot.mayInventoryAddItemFunc = (GameItem it, GameInventory inv) =>
					{
						if (it != null && (it.identifier == MachineChipMod.FarmId || it.identifier == MachineChipMod.GeneralId))
						{
							return GeneralHelper.IsItemOwned(it);
						}
						return oldOutput != null && oldOutput(it, inv);
					};

					Action<GameItem, GameInventory, SlotMarker> original = machine.onCycleEndSlotItemFunc;
					machine.onCycleEndSlotItemFunc = (GameItem item, GameInventory parent, SlotMarker marker) =>
					{
						if (IsBlueprint(chipSlot.childItem) || JobIsOurs(item))
						{
							OurCycle(item, chipSlot, inputSlot, outputSlot, powerSlot, moduleInv);
						}
						else
						{
							original?.Invoke(item, parent, marker);
						}
					};
				}
				catch (Exception ex)
				{
					Debug.LogWarning("[MachineChip] desequencer patch failed: " + ex.Message);
				}
			}
		}

		private static GameSlotInventory First(GameItem machine, string role)
		{
			List<GameInventory> list = ChipHud.Storages(machine, role);
			return list.Count > 0 ? list[0] as GameSlotInventory : null;
		}

		private static bool JobIsOurs(GameItem machine)
		{
			if (machine.GetTagReadonly("DESEQUENCER_STATE_TAG").GetString() != "STATE_DESEQUENCING")
			{
				return false;
			}
			string target = machine.GetTagReadonly("DESEQUENCER_TARGET_ID_TAG").GetString();
			return target == MachineChipMod.FarmId || target == MachineChipMod.GeneralId;
		}

		private static void SetState(GameItem machine, string state, int progress)
		{
			machine.ModifyTag("DESEQUENCER_STATE_TAG", (TagState t) =>
			{
				t.Enable().SetString(state);
			});
			machine.ModifyTag("DESEQUQUENCER_PROGRESS_TAG", (TagState t) =>
			{
				t.Enable().SetInt(progress);
			});
		}

		private static void OurCycle(GameItem machine, GameSlotInventory chipSlot, GameSlotInventory inputSlot, GameSlotInventory outputSlot, GameSlotInventory powerSlot, GameInventory moduleInv)
		{
			int usage = MachineryHelper.GetMachinePowerUsage(machine);
			if (powerSlot.childItem == null || !PowerHelper.CanDrawPowerSource(powerSlot.childItem, usage))
			{
				return;
			}
			string state = machine.GetTagReadonly("DESEQUENCER_STATE_TAG").GetString();
			GameItem input = inputSlot.childItem;

			if (state == "STATE_DESEQUENCING")
			{
				if (!IsRuinedModule(input))
				{
					// the module was taken out: abort the job
					SetState(machine, "STATE_READY", 0);
					MachineProgressHelper.FinishProgressTypeMachine(machine);
					return;
				}
				if (outputSlot.childItem != null)
				{
					return;
				}
				PowerHelper.DrawPowerSource(powerSlot.childItem, usage);
				MachineHelper.OnMachineActioned(machine, moduleInv);
				MachineProgressHelper.ContinueProgressTypeMachine(machine);
				Progress(machine, inputSlot, outputSlot);
			}
			else if (state == "STATE_READY" && IsRuinedModule(input) && IsBlueprint(chipSlot.childItem) && outputSlot.childItem == null)
			{
				PowerHelper.DrawPowerSource(powerSlot.childItem, usage);
				MachineHelper.OnMachineActioned(machine, moduleInv);
				string target = chipSlot.childItem.GetTagReadonly("DESEQUENCER_TARGET_ID_TAG").GetString();
				machine.ModifyTag("DESEQUENCER_TARGET_ID_TAG", (TagState t) =>
				{
					t.Enable().SetString(target);
				});
				SetState(machine, "STATE_DESEQUENCING", 0);
				MachineProgressHelper.StartProgressTypeMachine(machine, chipSlot.childItem);
				MachineProgressHelper.ContinueProgressTypeMachine(machine);
				Progress(machine, inputSlot, outputSlot);
			}
		}

		private static void Progress(GameItem machine, GameSlotInventory inputSlot, GameSlotInventory outputSlot)
		{
			var (current, total) = MachineProgressHelper.GetProgress(machine);
			if (MachineProgressHelper.IsProgressTypeMachineFinished(machine))
			{
				string target = machine.GetTagReadonly("DESEQUENCER_TARGET_ID_TAG").GetString();
				SetState(machine, "STATE_READY", 0);
				MachineProgressHelper.FinishProgressTypeMachine(machine);
				GraphUtils.TryAcceptAll(outputSlot, ModHelper.SpawnItem(target));
				GameItem input = inputSlot.childItem;
				if (input != null)
				{
					input.mayInventoryRemoveItemFunc = (GameItem _, GameInventory _) => true;
					input.Destroy();
				}
			}
			else
			{
				machine.ModifyTag("DESEQUQUENCER_PROGRESS_TAG", (TagState t) =>
				{
					t.Enable().SetInt(current);
				});
				GameItem input = inputSlot.childItem;
				if (input != null)
				{
					input.shortDescription = "Being rebuilt: " + current + " / " + total;
				}
			}
		}
	}
}
