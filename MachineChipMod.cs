using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MachineChip
{
	public class MachineChipMod : IMod
	{
		public const string LegacyId = "machine_chip"; // first test chip, kept so old saves still load. Works on every machine.
		public const string FarmId = "machine_chip_farm";
		public const string GeneralId = "machine_chip_general";
		public const string ModId = "MachineChip";

		public static bool IsChip(GameItem item)
		{
			return item != null && (item.identifier == FarmId || item.identifier == GeneralId || item.identifier == LegacyId);
		}

		public static bool IsFarmMachine(GameItem machine)
		{
			return machine.IsTag("HYDROPONIC_MACHINE_TAG") || machine.IsTag("AUTO_BUTCHER_TAG");
		}

		// farm chips only work on farm machines, general chips on everything else
		public static bool Fits(GameItem chip, GameItem machine)
		{
			if (chip.identifier == LegacyId)
			{
				return true;
			}
			bool farm = IsFarmMachine(machine);
			return chip.identifier == FarmId ? farm : !farm;
		}

		// per-chip settings live in item tags (saved with the game). Tag not enabled = default (on).
		public const string TagEnabled = "MC_ENABLED_INT";
		public const string TagProgress = "MC_SHOW_PROGRESS_INT";
		public const string TagEmpty = "MC_SHOW_EMPTY_INT";
		public const string TagHideIdle = "MC_HIDE_IDLE_INT";

		private GameObject host;

		public void Init(ModManifest manifest)
		{
			ModHook.OnModItemDirectoryInit += OnItemDirectoryInit;
			ModHook.OnGenerateCustomerNormal += JacksonVisit.OnGenerateCustomer;
		}

		public void OnEnable()
		{
			ModHelper.AddDebugFunction(ModId, "Machine Chip", "Spawn farm chip", () => ModHelper.MoveItemToInventory(ModHelper.SpawnItem(FarmId)));
			ModHelper.AddDebugFunction(ModId, "Machine Chip", "Spawn general chip", () => ModHelper.MoveItemToInventory(ModHelper.SpawnItem(GeneralId)));
			ModHelper.AddDebugFunction(ModId, "Machine Chip", "Spawn farm decryption chip", () => ModHelper.MoveItemToInventory(ModHelper.SpawnItem(JacksonVisit.FarmBlueprintId)));
			ModHelper.AddDebugFunction(ModId, "Machine Chip", "Spawn general decryption chip", () => ModHelper.MoveItemToInventory(ModHelper.SpawnItem(JacksonVisit.GeneralBlueprintId)));
			ModHelper.AddDebugFunction(ModId, "Machine Chip", "Reset Dr. Jackson visit", () => JacksonVisit.Reset());
			if (host == null)
			{
				host = new GameObject("MachineChipHud");
				UnityEngine.Object.DontDestroyOnLoad(host);
				host.AddComponent<ChipHud>();
			}
		}

		public void OnDisable()
		{
			ModHook.OnModItemDirectoryInit -= OnItemDirectoryInit;
			ModHook.OnGenerateCustomerNormal -= JacksonVisit.OnGenerateCustomer;
			ModHelper.RemoveDebugFunctions(ModId);
			if (host != null)
			{
				UnityEngine.Object.Destroy(host);
				host = null;
			}
		}

		private static void OnItemDirectoryInit(ModItemDirectory directory)
		{
			directory.Add(FarmId, () => CreateChip(FarmId));
			directory.Add(GeneralId, () => CreateChip(GeneralId));
			directory.Add(LegacyId, () => CreateChip(LegacyId));
			directory.Add(JacksonVisit.FarmBlueprintId, () => JacksonVisit.CreateBlueprint(JacksonVisit.FarmBlueprintId, FarmId, "Farm Module Decryption Chip", "Put it in a cryptographic desequencer's chip slot, feed it a corrupted or ruined module, and it rebuilds it into a Farm Machine Module. Takes about 1.5 days.", "machine_chip_bp_farm"));
			directory.Add(JacksonVisit.GeneralBlueprintId, () => JacksonVisit.CreateBlueprint(JacksonVisit.GeneralBlueprintId, GeneralId, "General Module Decryption Chip", "Put it in a cryptographic desequencer's chip slot, feed it a corrupted or ruined module, and it rebuilds it into a General Machine Module. Takes about 1.5 days.", "machine_chip_bp_general"));
		}

		public static string BaseName(string id)
		{
			if (id == FarmId)
			{
				return "Farm Machine Module";
			}
			if (id == GeneralId)
			{
				return "General Machine Module";
			}
			return "Machine Chip";
		}

		private static GameItem CreateChip(string id)
		{
			GameItem item = ItemDirectory.CreateEmptyItem(id);
			item.name = BaseName(id);
			if (id == FarmId)
			{
				item.shortDescription = "For FARM machines only: hydroponic systems (put it in the module bay), and animal cages / fish tanks (put it in the output of their auto butcher). Shows the machine on the HUD screen. Double-click for settings, right-click > Toggle to switch it on or off.";
			}
			else if (id == GeneralId)
			{
				item.shortDescription = "For every machine that is NOT a farm machine: evaporator, water purifier, furnace, chem machines, printers and so on (put it in the module bay). Shows the machine on the HUD screen. Double-click for settings, right-click > Toggle to switch it on or off.";
			}
			else
			{
				item.shortDescription = "Old test chip. Works on any machine. Double-click for settings.";
			}
			item.flavorText = "";
			item.unitValue = 40L;
			string sprite = id == FarmId ? "machine_chip_farm" : "machine_chip_general";
			item.SetSpriteAndShapeFromMod(ModId, sprite);
			if (!item.useSpriteFromMod)
			{
				item.SetSpriteAndShape("Items/items_tool", "printer_chip_pistol");
			}
			ModuleHelper.InitModuleItem(item, "MODULE_TYPE_UNIVERSAL");
			// double-click opens the settings window
			item.mayActivateSlotItemFunc = (GameItem _, GameInventory _, SlotMarker _) => true;
			item.canActivateSlotItemFunc = (GameItem _, GameInventory _, SlotMarker _) => true;
			item.onActivateSlotItemFunc = (GameItem self, GameInventory _, SlotMarker _) => ChipSettings.Open(self);
			// right-click > Toggle turns the whole chip on or off
			item.mayToggleSlotItemFunc = (GameItem _, GameInventory _, SlotMarker _) => true;
			item.canToggleSlotItemFunc = (GameItem _, GameInventory _, SlotMarker _) => true;
			item.onToggleSlotItemFunc = (GameItem self, GameInventory _, SlotMarker _) =>
			{
				bool now = !ChipSettings.Get(self, TagEnabled);
				ChipSettings.Set(self, TagEnabled, now, false);
				self.name = BaseName(self.identifier) + (now ? "" : " (off)");
			};
			return item;
		}
	}

	public static class ChipSettings
	{
		public const string WindowId = "machine_chip_settings";
		private static bool applyToAll;

		public static bool Get(GameItem chip, string tag)
		{
			TagState state = chip.GetTagReadonly(tag);
			return !state.IsEnabled() || state.GetInt() != 0;
		}

		public static void Set(GameItem chip, string tag, bool value, bool all)
		{
			if (!all)
			{
				Write(chip, tag, value);
				return;
			}
			foreach (GameItem item in EmporiumEntry.Instance.GetAllItems())
			{
				if (MachineChipMod.IsChip(item))
				{
					Write(item, tag, value);
				}
			}
		}

		private static void Write(GameItem chip, string tag, bool value)
		{
			chip.ModifyTag(tag, (TagState state) =>
			{
				state.Enable().SetInt(value ? 1 : 0);
			});
		}

		public const string MoveWindowId = "machine_chip_move";

		private static void StartMoving()
		{
			CustomUIManager.Instance?.CloseWindow(WindowId);
			HudLayout.Moving = true;
			CustomUIBuilder b = CustomUIManager.Instance?.CreateWindow(MoveWindowId, "Move HUD", CustomUIManager.LAYER_OVERLAY, null, CustomUIManager.Style.Machinery);
			if (b == null)
			{
				HudLayout.Moving = false;
				return;
			}
			b.AddLabel("Drag the chip screens where you want them.");
			b.AddButton("Done", () =>
			{
				HudLayout.Moving = false;
				CustomUIManager.Instance?.CloseWindow(MoveWindowId);
			});
			b.Center();
			b.Show();
		}

		public static void Open(GameItem chip)
		{
			CustomUIBuilder b = CustomUIManager.Instance?.CreateWindow(WindowId, MachineChipMod.BaseName(chip.identifier), CustomUIManager.LAYER_OVERLAY, null, CustomUIManager.Style.Machinery);
			if (b == null)
			{
				return;
			}
			b.SetCloseOnEscape(true);
			b.AddToggle("Apply changes to ALL chips", applyToAll, (bool v) => applyToAll = v);
			b.AddSeparator();
			b.AddToggle("Hide screen when no light is on", Get(chip, MachineChipMod.TagHideIdle), (bool v) => Set(chip, MachineChipMod.TagHideIdle, v, applyToAll));
			b.AddToggle("Yellow light: machine is working", Get(chip, MachineChipMod.TagProgress), (bool v) => Set(chip, MachineChipMod.TagProgress, v, applyToAll));
			b.AddToggle("Red light: machine is empty / idle", Get(chip, MachineChipMod.TagEmpty), (bool v) => Set(chip, MachineChipMod.TagEmpty, v, applyToAll));
			b.AddSeparator();
			b.AddLabel("HUD layout (applies to the whole row)");
			b.AddDropdown(new List<string> { "Next screens go: Left", "Next screens go: Right", "Next screens go: Up", "Next screens go: Down" }, (int)HudLayout.Dir, (int i) => HudLayout.SetDir((HudLayout.Direction)i));
			b.AddButton("Move HUD...", StartMoving);
			b.AddButton("Reset HUD position", HudLayout.ResetPosition);
			b.AddSpace(6f);
			b.AddCloseButton(null);
			b.Center();
			b.Show();
		}
	}

	public class ChipTileHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
	{
		public Outline outline;

		public void OnPointerEnter(PointerEventData eventData)
		{
			if (outline != null)
			{
				outline.enabled = true;
			}
		}

		public void OnPointerExit(PointerEventData eventData)
		{
			if (outline != null)
			{
				outline.enabled = false;
			}
		}

		private void OnDisable()
		{
			if (outline != null)
			{
				outline.enabled = false;
			}
		}
	}

	public static class HudLayout
	{
		public enum Direction { Left = 0, Right = 1, Up = 2, Down = 3 }

		private const string KeyDir = "MachineChip_dir";
		private const string KeyX = "MachineChip_nx";
		private const string KeyY = "MachineChip_ny";
		private const string KeyCustom = "MachineChip_custom2";

		public static bool Moving;
		public static int Version { get; private set; }

		public static Direction Dir => (Direction)Mathf.Clamp(PlayerPrefs.GetInt(KeyDir, 0), 0, 3);
		public static bool HasCustomPosition => PlayerPrefs.GetInt(KeyCustom, 0) == 1;
		public static Vector2 Position => new Vector2(PlayerPrefs.GetFloat(KeyX, 0f), PlayerPrefs.GetFloat(KeyY, 0f));

		public static void SetDir(Direction d)
		{
			PlayerPrefs.SetInt(KeyDir, (int)d);
			PlayerPrefs.Save();
			Version++;
		}

		public static void SetPosition(Vector2 pos)
		{
			PlayerPrefs.SetFloat(KeyX, pos.x);
			PlayerPrefs.SetFloat(KeyY, pos.y);
			PlayerPrefs.SetInt(KeyCustom, 1);
			PlayerPrefs.Save();
			Version++;
		}

		public static void ResetPosition()
		{
			PlayerPrefs.SetInt(KeyCustom, 0);
			PlayerPrefs.Save();
			Version++;
		}

		public static Vector2 DirVector()
		{
			switch (Dir)
			{
				case Direction.Right: return new Vector2(1f, 0f);
				case Direction.Up: return new Vector2(0f, 1f);
				case Direction.Down: return new Vector2(0f, -1f);
				default: return new Vector2(-1f, 0f);
			}
		}
	}

	public class ChipHud : MonoBehaviour
	{
		private const string ScreenSpriteKey = "chip_screen";
		private const int HighQualityPurity = 9900;

		// screen sprite is 44x41 px; these are its regions in normalized (0..1, y up) coordinates
		private const float SpriteW = 44f;
		private const float SpriteH = 41f;

		private static readonly string[] InputRoles = { "input", "seed", "ingredients", "input_disk" };
		private static readonly string[] OutputRoles = { "output", "distillate", "output_disk", "pure_water", "hq_water", "eject" };

		private enum Light { None, Green, Yellow, Red }

		private class Entry
		{
			public GameItem chip;
			public GameItem machine;
			public GameItem iconItem;
			public int count;
			public bool showCount = true;
			public string text;
			public Light light;
			public string tooltip;
			public string signature;
		}

		private class Tile
		{
			public GameObject root;
			public Image icon;
			public TextMeshProUGUI count;
			public Image red;
			public Image yellow;
			public Image green;
			public CustomUITooltipTrigger tooltip;
			public List<TextMeshProUGUI> shadows = new List<TextMeshProUGUI>();
			public Light mode;
			public string signature;
			public RectTransform rect;
			public Image background;
		}

		private RectTransform row;
		private Vector2 defaultPos;
		private float tileStep;
		private float tileHeight = 72f;
		private const int PreviewKey = int.MinValue;
		private Sprite screenSprite;
		private readonly Dictionary<int, Tile> tiles = new Dictionary<int, Tile>();
		private float nextPoll;
		private bool loggedLayout;

		private bool dragging;
		private Vector2 lastMouse;

		private Vector2 RootSize()
		{
			RectTransform parent = row != null ? row.parent as RectTransform : null;
			return parent != null ? parent.rect.size : new Vector2(1920f, 1080f);
		}

		private Vector2 ToFraction(Vector2 pos)
		{
			Vector2 size = RootSize();
			return new Vector2(pos.x / Mathf.Max(1f, size.x), pos.y / Mathf.Max(1f, size.y));
		}

		private Vector2 FromFraction(Vector2 f)
		{
			Vector2 size = RootSize();
			return new Vector2(f.x * size.x, f.y * size.y);
		}

		private void HandleMoveDrag()
		{
			if (!HudLayout.Moving || row == null)
			{
				dragging = false;
				return;
			}
			Canvas canvas = row.GetComponentInParent<Canvas>();
			Canvas root = canvas != null ? canvas.rootCanvas : null;
			float scale = (root != null && root.scaleFactor > 0f) ? root.scaleFactor : 1f;
			Camera cam = (root != null && root.renderMode != RenderMode.ScreenSpaceOverlay) ? root.worldCamera : null;
			Vector2 mouse = Input.mousePosition;
			if (Input.GetMouseButtonDown(0))
			{
				foreach (Tile tile in tiles.Values)
				{
					if (tile.rect != null && RectTransformUtility.RectangleContainsScreenPoint(tile.rect, mouse, cam))
					{
						dragging = true;
						lastMouse = mouse;
						break;
					}
				}
			}
			else if (dragging && Input.GetMouseButton(0))
			{
				row.anchoredPosition += (mouse - lastMouse) / scale;
				lastMouse = mouse;
			}
			if (dragging && Input.GetMouseButtonUp(0))
			{
				dragging = false;
				HudLayout.SetPosition(ToFraction(row.anchoredPosition));
			}
		}

		private bool wasPaused;
		private readonly List<CustomUIWindow> hiddenByPause = new List<CustomUIWindow>();

		private static bool IsPauseMenuOpen()
		{
			StoreUIManager ui = StoreUIManager.Instance;
			return ui != null && ui.escapeUIManager != null && ui.escapeUIManager.menuPanel != null && ui.escapeUIManager.menuPanel.activeSelf;
		}

		// the HUD row and our windows sit on the top overlay layer: hide them while the pause menu is open
		private void HandlePause()
		{
			bool paused = IsPauseMenuOpen();
			if (paused == wasPaused)
			{
				return;
			}
			wasPaused = paused;
			if (row != null)
			{
				row.gameObject.SetActive(!paused);
			}
			CustomUIManager manager = CustomUIManager.Instance;
			if (paused)
			{
				hiddenByPause.Clear();
				if (manager != null)
				{
					foreach (string id in new[] { ChipSettings.WindowId, ChipSettings.MoveWindowId })
					{
						CustomUIWindow window = manager.GetWindow(id);
						if (window != null && window.IsAlive && window.IsVisible)
						{
							window.Hide();
							hiddenByPause.Add(window);
						}
					}
				}
			}
			else
			{
				foreach (CustomUIWindow window in hiddenByPause)
				{
					if (window != null && window.IsAlive)
					{
						window.Show();
					}
				}
				hiddenByPause.Clear();
			}
		}

		private void Update()
		{
			HandlePause();
			if (wasPaused)
			{
				return;
			}
			HandleMoveDrag();
			float flash = 0.3f + 0.7f * Mathf.PingPong(Time.unscaledTime * 2.5f, 1f);
			foreach (Tile tile in tiles.Values)
			{
				if (tile.green != null && tile.mode == Light.Green)
				{
					Color c = tile.green.color;
					c.a = flash;
					tile.green.color = c;
				}
			}
			if (Time.unscaledTime < nextPoll)
			{
				return;
			}
			nextPoll = Time.unscaledTime + 1f;
			try
			{
				Refresh();
			}
			catch (Exception e)
			{
				Debug.LogError("[MachineChip] refresh failed: " + e);
			}
		}

		private void OnDestroy()
		{
			if (row != null)
			{
				UnityEngine.Object.Destroy(row.gameObject);
			}
		}

		// ---------- data ----------

		private void Refresh()
		{
			if (EmporiumEntry.Instance == null || CustomUIManager.Instance == null)
			{
				return;
			}
			AllowChipInButchers();
			RedirectChipsToButchers();
			JacksonVisit.PatchDesequencers();
			List<Entry> entries = Collect();
			EnsureRow();
			if (row == null)
			{
				return;
			}
			if (HudLayout.Moving && entries.Count == 0)
			{
				// nothing to show right now: keep a dummy screen so the HUD can still be dragged
				entries.Add(new Entry { signature = "preview", tooltip = "Drag me", showCount = false });
			}
			HashSet<int> seen = new HashSet<int>();
			HashSet<int> seenMachines = new HashSet<int>();
			entries.Sort((Entry x, Entry y) => (x.chip != null ? x.chip.uniqueId : int.MinValue).CompareTo(y.chip != null ? y.chip.uniqueId : int.MinValue));
			foreach (Entry e in entries)
			{
				int key = e.machine != null ? e.chip.uniqueId : PreviewKey;
				if (e.machine != null && !seenMachines.Add(e.machine.uniqueId))
				{
					continue;
				}
				seen.Add(key);
				if (!tiles.TryGetValue(key, out Tile tile) || tile.root == null)
				{
					tile = CreateTile(e);
					tiles[key] = tile;
				}
				Apply(tile, e);
			}
			List<int> stale = new List<int>();
			foreach (KeyValuePair<int, Tile> pair in tiles)
			{
				if (!seen.Contains(pair.Key))
				{
					stale.Add(pair.Key);
				}
			}
			foreach (int key in stale)
			{
				if (tiles[key].root != null)
				{
					UnityEngine.Object.Destroy(tiles[key].root);
				}
				tiles.Remove(key);
			}
			LayoutTiles();
		}

		private void LayoutTiles()
		{
			if (row == null)
			{
				return;
			}
			if (!HudLayout.Moving)
			{
				row.anchoredPosition = HudLayout.HasCustomPosition ? FromFraction(HudLayout.Position) : defaultPos;
			}
			List<int> keys = new List<int>(tiles.Keys);
			keys.Sort();
			Vector2 dir = HudLayout.DirVector();
			for (int i = 0; i < keys.Count; i++)
			{
				Tile tile = tiles[keys[i]];
				if (tile.rect != null)
				{
					tile.rect.anchoredPosition = dir * (i * tileStep);
				}
				if (tile.background != null)
				{
					tile.background.color = HudLayout.Moving ? new Color(0.7f, 1f, 0.7f, 1f) : Color.white;
				}
			}
		}

		private static readonly HashSet<GameInventory> patchedGrids = new HashSet<GameInventory>();

		// the butcher's output grid only accepts butchered items. Let it accept the chip too.
		private static void AllowChipInButchers()
		{
			foreach (GameItem item in EmporiumEntry.Instance.GetAllItems())
			{
				if (item == null || !item.IsTag("AUTO_BUTCHER_TAG") || item.contentWindow == null)
				{
					continue;
				}
				try
				{
					GameGridInventory grid = MachineAutoButcher.GetOutputGrid(item);
					if (grid == null || !patchedGrids.Add(grid))
					{
						continue;
					}
					Func<GameItem, GameInventory, bool> original = grid.mayInventoryAddItemFunc;
					grid.mayInventoryAddItemFunc = (GameItem added, GameInventory inv) =>
					{
						if (MachineChipMod.IsChip(added))
						{
							return GeneralHelper.IsItemOwned(added);
						}
						return original != null && original(added, inv);
					};
				}
				catch (Exception ex)
				{
					Debug.LogWarning("[MachineChip] butcher patch failed: " + ex.Message);
				}
			}
		}

		private static readonly HashSet<GameInventory> patchedHosts = new HashSet<GameInventory>();

		private static GameGridInventory ButcherGridOf(GameItem host)
		{
			try
			{
				GameSlotInventory slot = host.IsTag("CAGE_TAG") ? AnimalCage.GetButcherSlot(host) : MachineRAS.GetButcherSlot(host);
				GameItem butcher = slot != null ? slot.childItem : null;
				return butcher != null ? MachineAutoButcher.GetOutputGrid(butcher) : null;
			}
			catch (Exception)
			{
				return null;
			}
		}

		// dropping a chip on a cage or fish tank sends it straight into that cage/tank's butcher output
		private static void RedirectChipsToButchers()
		{
			foreach (GameItem host in EmporiumEntry.Instance.GetAllItems())
			{
				if (host == null || host.contentWindow == null || !(host.IsTag("CAGE_TAG") || host.IsTag("RAS_TAG")))
				{
					continue;
				}
				try
				{
					GameGridInventory grid = host.IsTag("CAGE_TAG") ? AnimalCage.GetCageInventory(host) : MachineRAS.GetTankGrid(host);
					if (grid == null || !patchedHosts.Add(grid))
					{
						continue;
					}
					GameItem capturedHost = host;
					Func<GameItem, GameInventory, bool> originalAdd = grid.mayInventoryAddItemFunc;
					grid.mayInventoryAddItemFunc = (GameItem added, GameInventory inv) =>
					{
						if (MachineChipMod.IsChip(added))
						{
							return GeneralHelper.IsItemOwned(added) && ButcherGridOf(capturedHost) != null;
						}
						return originalAdd != null && originalAdd(added, inv);
					};
					Action<GameItem, GameInventory, SlotMarker> originalEnd = grid.onSlotAddItemEndFunc;
					grid.onSlotAddItemEndFunc = (GameItem added, GameInventory inv, SlotMarker slot) =>
					{
						originalEnd?.Invoke(added, inv, slot);
						if (MachineChipMod.IsChip(added))
						{
							GameGridInventory target = ButcherGridOf(capturedHost);
							if (target != null)
							{
								GraphUtils.TryAcceptAll(target, added);
							}
						}
					};
				}
				catch (Exception ex)
				{
					Debug.LogWarning("[MachineChip] cage/tank patch failed: " + ex.Message);
				}
			}
		}

		private static List<Entry> Collect()
		{
			List<Entry> result = new List<Entry>();
			foreach (GameItem chip in EmporiumEntry.Instance.GetAllItems())
			{
				if (!MachineChipMod.IsChip(chip))
				{
					continue;
				}
				GameItem machine = chip.parentInventory?.GetParentItem();
				if (machine == null || !IsMonitorable(machine) || !MachineChipMod.Fits(chip, machine) || !ChipSettings.Get(chip, MachineChipMod.TagEnabled))
				{
					continue;
				}
				Entry e = Evaluate(chip, machine);
				if (e == null)
				{
					continue;
				}
				if (e.light == Light.None && ChipSettings.Get(chip, MachineChipMod.TagHideIdle))
				{
					continue; // no light on: hide the screen
				}
				result.Add(e);
			}
			return result;
		}

		private static bool IsMonitorable(GameItem machine)
		{
			if (machine.contentWindow == null)
			{
				return false;
			}
			return machine.contentWindow.childElement is MachineryPanelRow
				|| machine.IsTag("STANDARD_MACHINE_TAG")
				|| machine.IsTag("AUTO_BUTCHER_TAG")
				|| machine.IsGameItemType("MACHINE");
		}

		internal static List<GameInventory> Storages(GameItem machine, params string[] roles)
		{
			List<GameInventory> result = new List<GameInventory>();
			if (!(machine.contentWindow?.childElement is MachineryPanelRow rowElement))
			{
				return result;
			}
			foreach (MachineryPanel panel in rowElement.Panels)
			{
				if (panel == null || Array.IndexOf(roles, panel.role) < 0)
				{
					continue;
				}
				List<GraphNodeStorage> storages = new List<GraphNodeStorage>();
				panel.CollectStorage(storages);
				foreach (GraphNodeStorage storage in storages)
				{
					if (storage is GameInventory inv)
					{
						result.Add(inv);
					}
				}
			}
			return result;
		}

		private static GameItem FirstItem(GameItem machine, string role)
		{
			foreach (GameInventory inv in Storages(machine, role))
			{
				foreach (GameItem item in inv.childItems)
				{
					if (item != null && !MachineChipMod.IsChip(item))
					{
						return item;
					}
				}
			}
			return null;
		}

		// null = machine has no power panel (do not judge power)
		private static bool? HasPower(GameItem machine)
		{
			try
			{
				List<GameInventory> power = Storages(machine, "power");
				if (power.Count == 0 || !(power[0] is GameSlotInventory slot))
				{
					return null;
				}
				return MachineHelper.CanPower(machine, slot);
			}
			catch (Exception)
			{
				return null;
			}
		}

		private static string MachineState(GameItem machine)
		{
			try
			{
				return MachineProgressHelper.GetMachineState(machine) ?? "";
			}
			catch (Exception)
			{
				return "";
			}
		}

		private static bool SafeIsEmpty(GameItem container)
		{
			try
			{
				return WaterHelper.IsEmpty(container);
			}
			catch (Exception)
			{
				return true;
			}
		}

		private static int LiquidVolume(GameItem container)
		{
			try
			{
				return container == null ? 0 : WaterHelper.GetTotalVolume(container);
			}
			catch (Exception)
			{
				return 0;
			}
		}

		private static void AddOutput(Entry e, IEnumerable<GameItem> items)
		{
			GameItem best = null;
			int bestCount = 0;
			foreach (GameItem item in items)
			{
				if (item == null || MachineChipMod.IsChip(item))
				{
					continue;
				}
				int c = Mathf.Max(1, item.unitCount);
				e.count += c;
				if (c > bestCount)
				{
					bestCount = c;
					best = item;
				}
			}
			if (best != null && e.iconItem == null)
			{
				e.iconItem = best;
			}
		}

		private static Entry Evaluate(GameItem chip, GameItem machine)
		{
			Entry e = new Entry { chip = chip, machine = machine };
			bool showProgress = ChipSettings.Get(chip, MachineChipMod.TagProgress);
			bool showEmpty = ChipSettings.Get(chip, MachineChipMod.TagEmpty);
			string reason = "";
			Light light = Light.None;
			string label = machine.GetDisplayName(preferCustomName: true);

			// ---- auto butcher (cages and fish tanks): the chip lives in the butcher's output grid ----
			if (machine.IsTag("AUTO_BUTCHER_TAG"))
			{
				try
				{
					GameGridInventory grid = MachineAutoButcher.GetOutputGrid(machine);
					if (grid != null)
					{
						AddOutput(e, grid.childItems);
					}
				}
				catch (Exception ex)
				{
					Debug.LogWarning("[MachineChip] butcher read failed: " + ex.Message);
				}
				if (e.count <= 0)
				{
					return null; // nothing inside: no tile
				}
				e.light = Light.Green;
				e.tooltip = label + "\nButcher output: " + e.count + "\n(click to open)";
				e.signature = Signature(e);
				return e;
			}

			bool? power = HasPower(machine);
			string state = MachineState(machine);

			// ---- evaporator ----
			if (machine.contentWindow.childElement is MachineryPanelRow && Storages(machine, "distillate").Count > 0)
			{
				GameItem input = FirstItem(machine, "container");
				GameItem distillate = FirstItem(machine, "distillate");
				bool hasInput = false;
				try
				{
					hasInput = input != null && MachineEvaporator.CanEvaporateContainer(input);
				}
				catch (Exception)
				{
				}
				bool inputHasContents = input != null && (LiquidVolume(input) > 0 || !SafeIsEmpty(input));
				e.iconItem = null; // show the evaporator itself
				e.showCount = false;
				if (inputHasContents && !hasInput)
				{
					// all the water is gone, what is left in the container is the finished product
					light = Light.Green;
					reason = "Done: water evaporated";
				}
				else if (!hasInput)
				{
					light = showEmpty ? Light.Red : Light.None;
					reason = "Empty: nothing to evaporate";
				}
				else if (power == false)
				{
					light = showEmpty ? Light.Red : Light.None;
					reason = "Not enough power";
				}
				else if (distillate == null)
				{
					light = showEmpty ? Light.Red : Light.None;
					reason = "Missing distillate container";
				}
				else
				{
					light = showProgress ? Light.Yellow : Light.None;
					reason = "Evaporating";
				}
				return Finish(e, label, light, reason);
			}

			// ---- water purifier ----
			if (machine.contentWindow.childElement is MachineryPanelRow && Storages(machine, "container").Count > 0 && machine.identifier != null && machine.identifier.Contains("purifier"))
			{
				GameItem bottle = FirstItem(machine, "container");
				e.iconItem = null; // show the purifier itself
				e.showCount = false;
				bool hasWater = bottle != null && LiquidVolume(bottle) > 0;
				int purity = bottle != null ? WaterHelper.GetWaterPurity(bottle) : 0;
				if (hasWater && purity >= HighQualityPurity)
				{
					light = Light.Green;
					float liters = LiquidVolume(bottle) / 1000000f;
					e.text = liters < 1f ? "<1L" : Mathf.Min(99, (int)Mathf.Floor(liters)) + "L";
					reason = "High quality water ready: " + e.text;
				}
				else if (power == false)
				{
					light = showEmpty ? Light.Red : Light.None;
					reason = "Not enough power";
				}
				else if (!hasWater)
				{
					light = showEmpty ? Light.Red : Light.None;
					reason = bottle == null ? "Missing water container" : "Empty: no water to purify";
				}
				else
				{
					light = showProgress ? Light.Yellow : Light.None;
					reason = "Purifying (" + (purity / 100f).ToString("0.0") + "%)";
				}
				return Finish(e, label, light, reason);
			}

			// ---- furnace ----
			if (machine.identifier != null && machine.identifier.Contains("furnace") && Storages(machine, "input").Count > 0)
			{
				foreach (GameInventory inv in Storages(machine, "output"))
				{
					AddOutput(e, inv.childItems);
				}
				int ores = 0;
				int junk = 0;
				foreach (GameInventory inv in Storages(machine, "input"))
				{
					foreach (GameItem item in inv.childItems)
					{
						if (item == null)
						{
							continue;
						}
						if (item.identifier == "scrap_metal" || item.identifier == "common_ore")
						{
							ores++;
						}
						else if (item.identifier == "junk")
						{
							junk++;
						}
					}
				}
				bool blast = false;
				bool junkModule = false;
				try
				{
					foreach (GameItem module in MachineHelper.GetModules(machine))
					{
						blast |= module.identifier == "furnace_module_blast";
						junkModule |= module.identifier == "furnace_module_junk";
					}
				}
				catch (Exception)
				{
				}
				int needed = blast ? 3 : 2;
				bool canSmelt = ores >= needed || (junkModule && junk >= 6);
				if (e.count > 0)
				{
					light = Light.Green;
					reason = "Output ready";
				}
				else if (!canSmelt)
				{
					light = showEmpty ? Light.Red : Light.None;
					reason = "Missing materials: needs " + needed + " ore/scrap (has " + ores + ")";
				}
				else if (power == false)
				{
					light = showEmpty ? Light.Red : Light.None;
					reason = "Not enough power";
				}
				else
				{
					light = showProgress ? Light.Yellow : Light.None;
					reason = "Will make an ingot tonight";
				}
				return Finish(e, label, light, reason);
			}

			// ---- everything else: output panels ----
			foreach (GameInventory inv in Storages(machine, OutputRoles))
			{
				AddOutput(e, inv.childItems);
			}

			bool hydroponicStarved = false;
			if (machine.IsTag("HYDROPONIC_MACHINE_TAG"))
			{
				try
				{
					GameItem seed = MachineHydroponic.GetInputSlot(machine).childItem;
					GameItem water = MachineHydroponic.GetWaterSlotItem(machine);
					hydroponicStarved = seed != null && (water == null || WaterHelper.GetCurrentCapacityML(water) < HydroponicHelper.GetWaterUsePerCycle(seed));
				}
				catch (Exception)
				{
				}
			}

			if (e.count > 0)
			{
				light = Light.Green;
				reason = "Output ready";
			}
			else if (power == false)
			{
				light = showEmpty ? Light.Red : Light.None;
				reason = "Not enough power";
			}
			else if (hydroponicStarved)
			{
				light = showEmpty ? Light.Red : Light.None;
				reason = "Not enough water";
			}
			else if (state == "STATE_WORKING")
			{
				light = showProgress ? Light.Yellow : Light.None;
				reason = "Working";
				try
				{
					var (num, total) = MachineProgressHelper.GetProgress(machine);
					reason += " " + num + "/" + total;
				}
				catch (Exception)
				{
				}
			}
			else if (state == "STATE_READY")
			{
				List<GameInventory> inputs = Storages(machine, InputRoles);
				bool hasInput = false;
				foreach (GameInventory inv in inputs)
				{
					foreach (GameItem item in inv.childItems)
					{
						if (item != null && !MachineChipMod.IsChip(item))
						{
							hasInput = true;
						}
					}
				}
				if (inputs.Count == 0)
				{
					light = Light.None;
				}
				else if (hasInput)
				{
					light = showProgress ? Light.Yellow : Light.None;
					reason = "Ready: will run when you sleep";
				}
				else
				{
					light = showEmpty ? Light.Red : Light.None;
					reason = "Empty: will not produce anything";
				}
			}
			return Finish(e, label, light, reason);
		}

		private static Entry Finish(Entry e, string label, Light light, string reason)
		{
			e.light = light;
			StringBuilder tip = new StringBuilder(label);
			if (!string.IsNullOrEmpty(reason))
			{
				tip.Append("\n").Append(reason);
			}
			if (e.count > 0 && e.showCount)
			{
				tip.Append("\nOutput: ").Append(e.count);
			}
			tip.Append("\n(click to open)");
			e.tooltip = tip.ToString();
			e.signature = Signature(e);
			return e;
		}

		private static string Signature(Entry e)
		{
			return e.text + "|" + e.count + "|" + (int)e.light + "|" + e.showCount + "|" + (e.iconItem != null ? e.iconItem.identifier : "") + "|" + e.tooltip;
		}

		// ---------- ui ----------

		private Sprite GetScreenSprite()
		{
			if (screenSprite != null)
			{
				return screenSprite;
			}
			foreach (LoadedMod mod in ModLoader.Mods)
			{
				if (mod.Manifest.ID == MachineChipMod.ModId && mod.Sprites.TryGetValue(ScreenSpriteKey, out Sprite sprite))
				{
					screenSprite = sprite;
					break;
				}
			}
			return screenSprite;
		}

		private void EnsureRow()
		{
			if (row != null)
			{
				return;
			}
			CustomUIManager manager = CustomUIManager.Instance;
			RectTransform root = manager != null ? manager.GetLayerRoot(CustomUIManager.LAYER_OVERLAY) : null;
			if (root == null)
			{
				return;
			}
			GameObject counter = StoreUIManager.Instance != null ? StoreUIManager.Instance.clientCounter : null;
			RectTransform counterRect = counter != null ? counter.transform as RectTransform : null;
			if (!loggedLayout && counter != null)
			{
				loggedLayout = true;
				Debug.Log("[MachineChip] clientCounter layout: " + Describe(counter.transform, 0));
			}
			GameObject go = new GameObject("MachineChipRow", typeof(RectTransform));
			row = go.transform as RectTransform;
			row.SetParent(root, worldPositionStays: false);
			row.anchorMin = row.anchorMax = new Vector2(0.5f, 0.5f);
			row.pivot = new Vector2(0.5f, 0.5f);
			row.sizeDelta = Vector2.zero;
			row.SetAsLastSibling();

			Canvas rootCanvas = root.GetComponentInParent<Canvas>();
			float scale = (rootCanvas != null && rootCanvas.rootCanvas.scaleFactor > 0f) ? rootCanvas.rootCanvas.scaleFactor : 1f;
			float counterHeight = 36f;
			// fallback: top right area of the screen
			Vector2 leftCenter = new Vector2(root.rect.width * 0.5f - 220f, root.rect.height * 0.5f - 50f);
			if (counterRect != null)
			{
				Canvas counterCanvas = counterRect.GetComponentInParent<Canvas>();
				Camera cam = (counterCanvas != null && counterCanvas.renderMode != RenderMode.ScreenSpaceOverlay) ? counterCanvas.worldCamera : null;
				Vector3[] corners = new Vector3[4];
				counterRect.GetWorldCorners(corners);
				Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
				Vector2 c = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
				float minX = Mathf.Min(a.x, c.x);
				float minY = Mathf.Min(a.y, c.y);
				float maxY = Mathf.Max(a.y, c.y);
				counterHeight = (maxY - minY) / scale;
				if (RectTransformUtility.ScreenPointToLocalPointInRectangle(root, new Vector2(minX, (minY + maxY) * 0.5f), null, out Vector2 local))
				{
					leftCenter = local;
				}
			}
			tileHeight = 2f * Mathf.Max(36f, counterHeight);
			float tileWidth = tileHeight * SpriteW / SpriteH;
			tileStep = Mathf.Max(tileWidth, tileHeight) + 3f;
			defaultPos = new Vector2(leftCenter.x - 6f - tileWidth * 0.5f, leftCenter.y);
			row.anchoredPosition = HudLayout.HasCustomPosition ? FromFraction(HudLayout.Position) : defaultPos;
		}

		private static string Describe(Transform t, int depth)
		{
			StringBuilder sb = new StringBuilder();
			sb.Append('\n').Append(' ', depth * 2).Append(t.name);
			RectTransform rt = t as RectTransform;
			if (rt != null)
			{
				sb.Append(" size=").Append(rt.rect.size).Append(" pos=").Append(rt.anchoredPosition);
			}
			Image img = t.GetComponent<Image>();
			if (img != null)
			{
				sb.Append(" Image(").Append(img.sprite != null ? img.sprite.name : "null").Append(")");
			}
			if (t.GetComponent<TextMeshProUGUI>() != null)
			{
				sb.Append(" TMP");
			}
			if (depth < 3)
			{
				foreach (Transform child in t)
				{
					sb.Append(Describe(child, depth + 1));
				}
			}
			return sb.ToString();
		}

		private static RectTransform Child(string name, Transform parent, float xMin, float yMin, float xMax, float yMax, params Type[] components)
		{
			GameObject go = new GameObject(name, components.Length == 0 ? new Type[] { typeof(RectTransform) } : Prepend(typeof(RectTransform), components));
			go.transform.SetParent(parent, worldPositionStays: false);
			RectTransform rt = go.transform as RectTransform;
			rt.anchorMin = new Vector2(xMin, yMin);
			rt.anchorMax = new Vector2(xMax, yMax);
			rt.offsetMin = rt.offsetMax = Vector2.zero;
			return rt;
		}

		private static Type[] Prepend(Type first, Type[] rest)
		{
			Type[] all = new Type[rest.Length + 1];
			all[0] = first;
			Array.Copy(rest, 0, all, 1, rest.Length);
			return all;
		}

		// LED sockets in the sprite: 3x3 px at x = 26 / 31 / 36, rows 34..36 from the top
		private static Image Led(Transform parent, string name, int x, Color color)
		{
			float yTop = 34f, h = 3f;
			RectTransform rt = Child(name, parent, x / SpriteW, 1f - (yTop + h) / SpriteH, (x + 3f) / SpriteW, 1f - yTop / SpriteH, typeof(Image));
			Image img = rt.GetComponent<Image>();
			img.color = color;
			img.raycastTarget = false;
			img.enabled = false;
			return img;
		}

		private static TextMeshProUGUI MakeText(Transform parent, string name, TextMeshProUGUI font, float size, Color color, Vector2 shift)
		{
			RectTransform rt = Child(name, parent, 0f, 0f, 1f, 1f, typeof(TextMeshProUGUI));
			rt.offsetMin = new Vector2(shift.x, shift.y);
			rt.offsetMax = new Vector2(shift.x, shift.y);
			TextMeshProUGUI text = rt.GetComponent<TextMeshProUGUI>();
			if (font != null)
			{
				text.font = font.font;
				text.fontSharedMaterial = font.fontSharedMaterial;
			}
			text.fontSize = size;
			text.fontStyle = FontStyles.Bold;
			text.alignment = TextAlignmentOptions.Center;
			text.color = color;
			text.raycastTarget = false;
			text.enableWordWrapping = false;
			text.overflowMode = TextOverflowModes.Overflow;
			return text;
		}

		private Tile CreateTile(Entry e)
		{
			GameObject counter = StoreUIManager.Instance != null ? StoreUIManager.Instance.clientCounter : null;
			TextMeshProUGUI textSource = counter != null ? counter.GetComponentInChildren<TextMeshProUGUI>(includeInactive: true) : null;
			float height = tileHeight;
			float width = height * SpriteW / SpriteH;

			Tile tile = new Tile();
			GameObject root = new GameObject("chip_tile", typeof(RectTransform), typeof(Image), typeof(Button));
			root.transform.SetParent(row, worldPositionStays: false);
			RectTransform tileRect = root.transform as RectTransform;
			tileRect.anchorMin = tileRect.anchorMax = tileRect.pivot = new Vector2(0.5f, 0.5f);
			tileRect.sizeDelta = new Vector2(width, height);
			Image bg = root.GetComponent<Image>();
			tile.rect = tileRect;
			tile.background = bg;
			Sprite sprite = GetScreenSprite();
			if (sprite != null)
			{
				bg.sprite = sprite;
			}
			else
			{
				Image bgSource = counter != null ? counter.GetComponentInChildren<Image>(includeInactive: true) : null;
				if (bgSource != null)
				{
					bg.sprite = bgSource.sprite;
					bg.type = bgSource.type;
					bg.color = bgSource.color;
				}
			}
			GameItem machine = e.machine;
			root.GetComponent<Button>().onClick.AddListener(() =>
			{
				if (!HudLayout.Moving)
				{
					OpenMachine(machine);
				}
			});
			tile.root = root;
			tile.tooltip = root.AddComponent<CustomUITooltipTrigger>();
			Outline hoverOutline = root.AddComponent<Outline>();
			hoverOutline.effectColor = new Color(1f, 0.93f, 0.55f, 1f);
			float od = Mathf.Max(1.5f, height * 0.03f);
			hoverOutline.effectDistance = new Vector2(od, -od);
			hoverOutline.useGraphicAlpha = false;
			hoverOutline.enabled = false;
			root.AddComponent<ChipTileHover>().outline = hoverOutline;

			// screen area of the sprite (x 7..37, rows 6..27 from the top)
			RectTransform screen = Child("screen", root.transform, 7f / SpriteW, 1f - 28f / SpriteH, 38f / SpriteW, 1f - 6f / SpriteH);
			RectTransform iconRect = Child("icon", screen, 0.05f, 0.05f, 0.95f, 0.95f, typeof(Image));
			tile.icon = iconRect.GetComponent<Image>();
			tile.icon.preserveAspect = true;
			tile.icon.raycastTarget = false;

			// number: orange, thick, on the little yellow plate in the metal part (bottom left)
			RectTransform plate = Child("plate", root.transform, 4f / SpriteW, 1f - 38f / SpriteH, 24f / SpriteW, 1f - 33f / SpriteH);
			float fontSize = Mathf.Max(6f, height * (5f / SpriteH) * 1.15f);
			float o = Mathf.Max(0.7f, height * 0.011f);
			Color outline = new Color(0.28f, 0.14f, 0.07f, 1f);
			Color orange = new Color(0.93f, 0.46f, 0.1f, 1f);
			Vector2[] shifts = { new Vector2(o, -o), new Vector2(-o, -o), new Vector2(o, o), new Vector2(-o, o), new Vector2(0f, -o), new Vector2(0f, o), new Vector2(o, 0f), new Vector2(-o, 0f) };
			for (int i = 0; i < shifts.Length; i++)
			{
				tile.shadows.Add(MakeText(plate, "count_outline_" + i, textSource, fontSize, outline, shifts[i]));
			}
			tile.count = MakeText(plate, "count", textSource, fontSize, orange, Vector2.zero);

			tile.red = Led(root.transform, "led_red", 28, new Color(1f, 0.2f, 0.2f, 1f));
			tile.yellow = Led(root.transform, "led_yellow", 32, new Color(1f, 0.85f, 0.15f, 1f));
			tile.green = Led(root.transform, "led_green", 36, new Color(0.25f, 1f, 0.35f, 1f));
			return tile;
		}

		private static void Apply(Tile tile, Entry e)
		{
			if (tile.signature == e.signature)
			{
				return;
			}
			tile.signature = e.signature;
			tile.tooltip.tooltipText = e.tooltip;
			tile.mode = e.light;

			Sprite sprite = null;
			GameItem source = e.iconItem ?? e.machine;
			if (source == null)
			{
				tile.icon.enabled = false;
				tile.count.text = "";
				tile.red.enabled = tile.yellow.enabled = tile.green.enabled = false;
				return;
			}
			if (!source.useSpriteFromMod && !string.IsNullOrEmpty(source.spriteAtlasPath) && !string.IsNullOrEmpty(source.spritePath))
			{
				sprite = RenderHandler.TryLoadFromAtlas(source.spriteAtlasPath, source.spritePath);
			}
			if (sprite == null && source != e.machine && !e.machine.useSpriteFromMod)
			{
				sprite = RenderHandler.TryLoadFromAtlas(e.machine.spriteAtlasPath, e.machine.spritePath);
			}
			tile.icon.sprite = sprite;
			tile.icon.enabled = sprite != null;

			string label = !string.IsNullOrEmpty(e.text) ? e.text : ((e.count > 0 && e.showCount) ? (e.count > 99 ? "99+" : "x" + e.count) : "");
			tile.count.text = label;
			foreach (TextMeshProUGUI shadow in tile.shadows)
			{
				shadow.text = label;
			}

			tile.red.enabled = e.light == Light.Red;
			tile.yellow.enabled = e.light == Light.Yellow;
			tile.green.enabled = e.light == Light.Green;
		}

		private static void OpenMachine(GameItem machine)
		{
			if (machine == null || machine.contentWindow == null || ItemMouseDoubleClickHandler.current == null)
			{
				return;
			}
			ItemMouseDoubleClickHandler.current.OpenContentAction(machine, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
			machine.contentWindow.ToFront();
		}
	}
}
