using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

[BepInPlugin(Id, "Evolution Target", "1.2.1")]
public sealed class EvolutionTarget : BasePlugin
{
    private const string Id = "local.ballxpit.evolutiontarget";
    private const string CardMarker = "EvolutionTargetCardMarker";
    private const string TrackerButton = "EvolutionTargetTrackerButton";
    private const string PickerName = "EvolutionTargetPicker";
    private static readonly Color Gold = new(1f, 0.78f, 0.32f, 1f);
    private static readonly Color Background = new(0.14f, 0.08f, 0.06f, 0.97f);
    private static readonly HashSet<string> Materials = new(StringComparer.Ordinal);
    private static ConfigEntry<string> target;
    private static ConfigEntry<KeyCode> hotkey;
    private static ManualLogSource logger;
    private static InfoDB recipeDatabase;
    private static string resolvedSlug;
    private static UpgradeInfo resolvedTarget;
    private static readonly List<(UpgradeInfo Info, string Name)> PickerTargets = new();
    private static int pickerIndex;

    public override void Load()
    {
        target = Config.Bind("Tracking", "TargetSlug", "", "The tracked evolution. Set it in the Encyclopedia or enter its internal slug here.");
        hotkey = Config.Bind("Tracking", "ToggleKey", KeyCode.F8, "Open the target picker or select the displayed recipe.");
        logger = Log;
        new Harmony(Id).PatchAll(typeof(EvolutionTarget).Assembly);
        AddComponent<EncyclopediaShortcut>();
        Log.LogInfo("Evolution Target ready. Choose an evolution in the Encyclopedia to start tracking.");
    }

    private static bool CanTrack(UpgradeInfo info) => info && !string.IsNullOrEmpty(info.Slug) && info.IsMerged();

    private static void ResolveRecipe()
    {
        var slug = target.Value.Trim();
        if (slug.Length == 0)
            return;

        var database = InfoDB.I;
        if (!database || (database == recipeDatabase && slug == resolvedSlug))
            return;

        recipeDatabase = database;
        resolvedSlug = slug;
        Materials.Clear();
        UpgradeInfo root = null;
        foreach (var hero in database.Heroes)
            if (hero && hero.Slug == slug) { root = hero; break; }
        if (!root)
        {
            foreach (var passive in database.Passives)
                if (passive && passive.Slug == slug) { root = passive; break; }
        }
        resolvedTarget = root;
        if (CanTrack(root))
        {
            Materials.Add(slug);
            AddMaterials(root);
            Materials.Remove(slug);
            logger.LogInfo($"Tracking {slug}. Recipe ingredients: {string.Join(", ", Materials)}.");
        }
        else
        {
            logger.LogWarning($"No evolution recipe found for target '{slug}'.");
        }
    }

    private static void AddMaterials(UpgradeInfo item)
    {
        var groups = item.MergeComponents;
        if (groups == null)
            return;
        foreach (var group in groups)
        {
            if (group == null)
                continue;
            foreach (var ingredient in group)
                if (ingredient && !string.IsNullOrEmpty(ingredient.Slug) && Materials.Add(ingredient.Slug))
                    AddMaterials(ingredient);
        }
    }

    private static UpgradeInfo FocusedRecipe(EncyclopediaUI ui)
    {
        var selected = ui._selectedItem;
        return selected && selected.gameObject.activeInHierarchy ? selected.TgtInf : null;
    }

    private static void ToggleTarget(EncyclopediaUI ui, UpgradeInfo selected)
    {
        if (!CanTrack(selected))
            return;
        target.Value = target.Value.Trim() == selected.Slug ? "" : selected.Slug;
        if (target.Value.Length == 0)
            logger.LogInfo($"Stopped tracking {selected.Slug}.");
        resolvedSlug = null;
        ResolveRecipe();
        UpdateTracker(ui);
        RefreshCurrentChoices();
    }

    private static void RefreshCurrentChoices()
    {
        var ui = LevelUpUI.I;
        if (!ui || !ui.IsActiveOverlay())
            return;
        var cards = ui.Btns;
        var choices = ui._choices;
        if (cards != null && choices != null)
        {
            for (var index = 0; index < Math.Min(cards.Length, choices.Count); index++)
            {
                var card = cards[index];
                if (card && card.gameObject.activeInHierarchy)
                    MarkCard(card.Xfm ? card.Xfm : card.transform, card.TgtInfo ? card.TgtInfo : choices[index]?.Info);
            }
        }
        var evolutions = ui.EvoSelectBtns;
        if (evolutions != null)
        {
            foreach (var card in evolutions)
                if (card && card.gameObject.activeInHierarchy && card.IsVisible())
                    MarkCard(card.transform, card.GetInfo());
        }
    }

    private static RectTransform NewRect(string name, Transform parent, Vector2 min, Vector2 max)
    {
        var obj = new GameObject(name, new[] { Il2CppType.Of<RectTransform>() });
        var rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static Image AddImage(RectTransform rect, Color color, bool raycast = false)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }

    private static TextMeshProUGUI MakeLabel(Transform parent, TextMeshProUGUI template, float size)
    {
        var rect = NewRect("Label", parent, new Vector2(0.03f, 0f), new Vector2(0.97f, 1f));
        var label = new TextMeshProUGUI(rect.gameObject.AddComponent(Il2CppType.Of<TextMeshProUGUI>()).Pointer);
        if (template && template.font)
            label.font = template.font;
        label.color = Gold;
        label.alignment = TextAlignmentOptions.Center;
        label.enableWordWrapping = false;
        label.enableAutoSizing = true;
        label.fontSizeMin = 5;
        label.fontSizeMax = size;
        label.raycastTarget = false;
        return label;
    }

    private static TextMeshProUGUI GetLabel(Transform rect) =>
        new(rect.GetComponent(Il2CppType.Of<TextMeshProUGUI>()).Pointer);

    private static RectTransform AddButton(string name, Transform parent, Vector2 min, Vector2 max,
        TextMeshProUGUI font, string text, UnityAction clicked)
    {
        var rect = NewRect(name, parent, min, max);
        var background = AddImage(rect, Background, raycast: true);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.onClick.AddListener(clicked);
        MakeLabel(rect, font, 22).text = text;
        return rect;
    }

    private static void UpdateTracker(EncyclopediaUI ui)
    {
        if (!ui.WrapperItems)
            return;
        var parent = ui.WrapperItems.transform;
        var widget = parent.Find(TrackerButton);
        if (!widget)
        {
            var font = ui.ItemInfPanel?.NameAutosizer?.Txt;
            widget = AddButton(TrackerButton, parent, new Vector2(0.60f, 0.03f), new Vector2(0.94f, 0.10f),
                font, "", (UnityAction)(() => OpenPicker(ui)));
        }
        var slug = target.Value.Trim();
        ResolveRecipe();
        GetLabel(widget.Find("Label")).text = slug.Length == 0
            ? $"未追踪  [{hotkey.Value} / Y]"
            : $"正在追踪: {(slug == resolvedSlug && resolvedTarget ? DisplayName(resolvedTarget) : slug)}  [{hotkey.Value} / Y]";
    }

    private static Transform FindPicker(EncyclopediaUI ui) =>
        ui.WrapperItems ? ui.WrapperItems.transform.Find(PickerName) : null;

    private static void OpenPicker(EncyclopediaUI ui)
    {
        var database = InfoDB.I;
        if (!database || !ui.WrapperItems)
            return;

        PickerTargets.Clear();
        foreach (var hero in database.Heroes)
            AddPickerTarget(hero);
        foreach (var passive in database.Passives)
            AddPickerTarget(passive);
        if (PickerTargets.Count == 0)
            return;

        PickerTargets.Sort((left, right) => StringComparer.CurrentCulture.Compare(left.Name, right.Name));
        var focused = FocusedRecipe(ui);
        var slug = target.Value.Trim();
        if (slug.Length == 0 && CanTrack(focused))
            slug = focused.Slug;
        pickerIndex = Math.Max(0, PickerTargets.FindIndex(entry => entry.Info.Slug == slug));

        var picker = FindPicker(ui);
        if (!picker)
        {
            var parent = ui.WrapperItems.transform;
            var font = ui.ItemInfPanel?.NameAutosizer?.Txt;
            var panel = NewRect(PickerName, parent, new Vector2(0.60f, 0.105f), new Vector2(0.94f, 0.255f));
            AddImage(panel, Background, raycast: true);
            MakeLabel(NewRect("Recipe", panel, new Vector2(0.15f, 0.44f), new Vector2(0.85f, 1f)), font, 20);
            AddButton("Previous", panel, new Vector2(0.01f, 0.44f), new Vector2(0.15f, 1f), font,
                "LB", (UnityAction)(() => StepPicker(panel, -1)));
            AddButton("Next", panel, new Vector2(0.85f, 0.44f), new Vector2(0.99f, 1f), font,
                "RB", (UnityAction)(() => StepPicker(panel, 1)));
            AddButton("Confirm", panel, new Vector2(0.03f, 0.02f), new Vector2(0.64f, 0.44f), font,
                "开始追踪 [Y]", (UnityAction)(() => ConfirmPicker(ui, panel)));
            AddButton("Close", panel, new Vector2(0.68f, 0.02f), new Vector2(0.97f, 0.44f), font,
                "关闭 [X]", (UnityAction)(() => panel.gameObject.SetActive(false)));
            picker = panel;
        }
        picker.SetAsLastSibling();
        picker.gameObject.SetActive(true);
        StepPicker(picker, 0);
        logger.LogInfo($"Opened target picker with {PickerTargets.Count} evolutions.");
    }

    private static void AddPickerTarget(UpgradeInfo info)
    {
        if (!CanTrack(info) || !info.IsInGame)
            return;
        PickerTargets.Add((info, DisplayName(info)));
    }

    private static string DisplayName(UpgradeInfo info)
    {
        var term = info.GetNameSlug();
        var name = I2.Loc.LocalizationManager.GetTranslation(term);
        return string.IsNullOrWhiteSpace(name) || name == term ? info.Name : name;
    }

    private static void StepPicker(Transform picker, int direction)
    {
        pickerIndex = (pickerIndex + direction + PickerTargets.Count) % PickerTargets.Count;
        var entry = PickerTargets[pickerIndex];
        var isTracked = entry.Info.Slug == target.Value.Trim();
        var status = isTracked ? "  正在追踪" : "";
        GetLabel(picker.Find("Recipe/Label")).text = $"{entry.Name}  {pickerIndex + 1}/{PickerTargets.Count}{status}";
        GetLabel(picker.Find("Confirm/Label")).text = isTracked ? "取消追踪 [Y]" : "开始追踪 [Y]";
    }

    private static void ConfirmPicker(EncyclopediaUI ui, Transform picker)
    {
        ToggleTarget(ui, PickerTargets[pickerIndex].Info);
        picker.gameObject.SetActive(false);
    }

    [HarmonyPatch(typeof(EncyclopediaUI), nameof(EncyclopediaUI.Activate))]
    private static class ResetPickerOnOpen
    {
        private static void Postfix(EncyclopediaUI __instance)
        {
            var picker = FindPicker(__instance);
            if (picker) picker.gameObject.SetActive(false);
            UpdateTracker(__instance);
        }
    }

    private static void MarkCard(Transform parent, UpgradeInfo info)
    {
        if (!parent)
            return;
        var marker = parent.Find(CardMarker);
        var slug = target.Value.Trim();
        var highlight = false;
        if (slug.Length > 0 && info)
        {
            ResolveRecipe();
            highlight = info.Slug == slug || Materials.Contains(info.Slug);
        }
        if (!highlight)
        {
            if (marker) marker.gameObject.SetActive(false);
            return;
        }
        if (!marker)
        {
            marker = NewRect(CardMarker, parent, Vector2.zero, Vector2.one);
            AddImage(NewRect("Top", marker, new Vector2(0, 0.98f), Vector2.one), Gold);
            AddImage(NewRect("Bottom", marker, Vector2.zero, new Vector2(1, 0.02f)), Gold);
            AddImage(NewRect("Left", marker, Vector2.zero, new Vector2(0.02f, 1)), Gold);
            AddImage(NewRect("Right", marker, new Vector2(0.98f, 0), Vector2.one), Gold);
            logger.LogInfo($"Highlighted {info.Slug} for {slug}.");
        }
        marker.gameObject.SetActive(true);
    }

    [HarmonyPatch(typeof(EncyclopediaUI), nameof(EncyclopediaUI.HoverItem))]
    private static class EncyclopediaFocus
    {
        private static void Postfix(EncyclopediaUI __instance) => UpdateTracker(__instance);
    }

    [HarmonyPatch(typeof(EncyclopediaUI), nameof(EncyclopediaUI.SetPage))]
    private static class EncyclopediaPage
    {
        private static void Postfix(EncyclopediaUI __instance) => UpdateTracker(__instance);
    }

    public sealed class EncyclopediaShortcut : MonoBehaviour
    {
        public EncyclopediaShortcut(IntPtr pointer) : base(pointer) { }

        public void Update()
        {
            var ui = EncyclopediaUI.I;
            if (!ui || !ui.WrapperItems || !ui.WrapperItems.activeInHierarchy)
                return;
            var input = InputMgr.I;
            var confirm = Input.GetKeyDown(hotkey.Value) || (input && input.IsFaceBtnDown(CardinalDir.kUp));
            var picker = FindPicker(ui);
            if (!picker || !picker.gameObject.activeInHierarchy)
            {
                if (confirm) OpenPicker(ui);
                return;
            }
            if (confirm) ConfirmPicker(ui, picker);
            else if (input && input.IsFaceBtnDown(CardinalDir.kLeft)) picker.gameObject.SetActive(false);
            else if (Input.GetKeyDown(KeyCode.LeftArrow) || (input && input.IsBtnDown(ControllerBtn.kLeftBumper))) StepPicker(picker, -1);
            else if (Input.GetKeyDown(KeyCode.RightArrow) || (input && input.IsBtnDown(ControllerBtn.kRightBumper))) StepPicker(picker, 1);
        }
    }

    [HarmonyPatch(typeof(LevelUpBtn), nameof(LevelUpBtn.SetHero))]
    private static class HeroCard
    {
        private static void Postfix(LevelUpBtn __instance, HeroInfo __1) =>
            MarkCard(__instance.Xfm ? __instance.Xfm : __instance.transform, __1);
    }

    [HarmonyPatch(typeof(LevelUpBtn), nameof(LevelUpBtn.SetPassive))]
    private static class PassiveCard
    {
        private static void Postfix(LevelUpBtn __instance, PassiveInfo __1) =>
            MarkCard(__instance.Xfm ? __instance.Xfm : __instance.transform, __1);
    }

    [HarmonyPatch(typeof(LevelUpUI), nameof(LevelUpUI.SetPage))]
    private static class LevelUpPage
    {
        private static void Postfix() => RefreshCurrentChoices();
    }

    [HarmonyPatch(typeof(LevelUpUI), nameof(LevelUpUI.RefreshRerolls))]
    private static class RerollRefresh
    {
        private static void Postfix() => RefreshCurrentChoices();
    }

    [HarmonyPatch(typeof(LevelUpBtn), nameof(LevelUpBtn.SetResource))]
    private static class ResourceCard
    {
        private static void Postfix(LevelUpBtn __instance) =>
            MarkCard(__instance.Xfm ? __instance.Xfm : __instance.transform, null);
    }

    [HarmonyPatch(typeof(EvoSelectBtn), nameof(EvoSelectBtn.SetEvo))]
    private static class FusionCard
    {
        private static void Postfix(EvoSelectBtn __instance, UpgradeChoice __1) =>
            MarkCard(__instance.transform, __1?.Info);
    }
}
