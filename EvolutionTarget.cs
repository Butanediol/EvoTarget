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

[BepInPlugin(Id, "Evolution Target", "1.1.0")]
public sealed class EvolutionTarget : BasePlugin
{
    private const string Id = "local.ballxpit.evolutiontarget";
    private const string CardMarker = "EvolutionTargetCardMarker";
    private const string TrackerButton = "EvolutionTargetTrackerButton";
    private static readonly Color Gold = new(1f, 0.78f, 0.32f, 1f);
    private static readonly Color Background = new(0.14f, 0.08f, 0.06f, 0.97f);
    private static readonly HashSet<string> Materials = new(StringComparer.Ordinal);
    private static ConfigEntry<string> target;
    private static ConfigEntry<KeyCode> hotkey;
    private static ManualLogSource logger;
    private static InfoDB recipeDatabase;
    private static string resolvedSlug;

    public override void Load()
    {
        target = Config.Bind("Tracking", "TargetSlug", "", "The tracked evolution. Set it in the Encyclopedia or enter its internal slug here.");
        hotkey = Config.Bind("Tracking", "ToggleKey", KeyCode.F8, "Toggle tracking for the focused Encyclopedia evolution.");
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

    private static void ToggleTarget(EncyclopediaUI ui)
    {
        var selected = FocusedRecipe(ui);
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
                    MarkCard(card.Xfm ? card.Xfm : card.transform, card.TxtLvl, card.TgtInfo ? card.TgtInfo : choices[index]?.Info);
            }
        }
        var evolutions = ui.EvoSelectBtns;
        if (evolutions != null)
        {
            foreach (var card in evolutions)
                if (card && card.gameObject.activeInHierarchy && card.IsVisible())
                    MarkCard(card.transform, card.TxtNumVotes, card.GetInfo());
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

    private static void UpdateTracker(EncyclopediaUI ui)
    {
        if (!ui.ScrlDetails)
            return;
        var parent = ui.ScrlDetails.transform;
        var widget = parent.Find(TrackerButton);
        var selected = FocusedRecipe(ui);
        if (!CanTrack(selected))
        {
            if (widget) widget.gameObject.SetActive(false);
            return;
        }
        if (!widget)
        {
            var rect = NewRect(TrackerButton, parent, new Vector2(0.18f, 0.01f), new Vector2(0.82f, 0.10f));
            var background = AddImage(rect, Background, raycast: true);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener((UnityAction)(() => ToggleTarget(ui)));
            MakeLabel(rect, ui.ItemInfPanel?.NameAutosizer?.Txt, 22);
            widget = rect;
        }
        widget.gameObject.SetActive(true);
        GetLabel(widget.Find("Label")).text = target.Value.Trim() == selected.Slug
            ? $"正在追踪 / 取消 [{hotkey.Value} / Y]"
            : $"设为追踪目标 [{hotkey.Value} / Y]";
    }

    private static void MarkCard(Transform parent, TextMeshProUGUI template, UpgradeInfo info)
    {
        if (!parent)
            return;
        var marker = parent.Find(CardMarker);
        var slug = target.Value.Trim();
        string text = null;
        if (slug.Length > 0 && info)
        {
            ResolveRecipe();
            if (info.Slug == slug) text = "追踪目标";
            else if (Materials.Contains(info.Slug)) text = "目标材料";
        }
        if (text == null)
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
            var badge = NewRect("Badge", marker, new Vector2(0.06f, 0.78f), new Vector2(0.94f, 0.96f));
            AddImage(badge, Background);
            MakeLabel(badge, template, 20);
            logger.LogInfo($"Highlighted {info.Slug} for {slug}.");
        }
        GetLabel(marker.Find("Badge/Label")).text = text;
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
            var input = InputMgr.I;
            if (!Input.GetKeyDown(hotkey.Value) && (!input || !input.IsFaceBtnDown(CardinalDir.kUp)))
                return;

            var ui = EncyclopediaUI.I;
            if (ui && ui.ScrlDetails && ui.ScrlDetails.gameObject.activeInHierarchy)
                ToggleTarget(ui);
        }
    }

    [HarmonyPatch(typeof(LevelUpBtn), nameof(LevelUpBtn.SetHero))]
    private static class HeroCard
    {
        private static void Postfix(LevelUpBtn __instance, HeroInfo __1) =>
            MarkCard(__instance.Xfm ? __instance.Xfm : __instance.transform, __instance.TxtLvl, __1);
    }

    [HarmonyPatch(typeof(LevelUpBtn), nameof(LevelUpBtn.SetPassive))]
    private static class PassiveCard
    {
        private static void Postfix(LevelUpBtn __instance, PassiveInfo __1) =>
            MarkCard(__instance.Xfm ? __instance.Xfm : __instance.transform, __instance.TxtLvl, __1);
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
            MarkCard(__instance.Xfm ? __instance.Xfm : __instance.transform, __instance.TxtLvl, null);
    }

    [HarmonyPatch(typeof(EvoSelectBtn), nameof(EvoSelectBtn.SetEvo))]
    private static class FusionCard
    {
        private static void Postfix(EvoSelectBtn __instance, UpgradeChoice __1) =>
            MarkCard(__instance.transform, __instance.TxtNumVotes, __1?.Info);
    }
}
