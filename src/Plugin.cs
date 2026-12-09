using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace GCU2OnePlayer
{
    [BepInPlugin("gcu2.singlerace", "GCU2 Single Race", "1.0.4")]
    public class Plugin : BasePlugin
    {
        internal static BepInEx.Logging.ManualLogSource Logger;

        internal static void Patch(Type type)
        {
            try
            {
                Harmony.CreateAndPatchAll(type);
            }
            catch (Exception e)
            {
                Logger.LogWarning("patch " + type.Name + " failed: " + e.Message);
            }
        }

        public override void Load()
        {
            Logger = Log;
            Patch(typeof(PushGameModePatch));
            Patch(typeof(MultiPlayerModePatch));
            Patch(typeof(AllNetworksMergePatch));
            Patch(typeof(SingleRaceButtonPatch));
            Patch(typeof(SingleRaceModePatch));
            Patch(typeof(SingleRaceArcadePatch));
            Patch(typeof(SingleRaceOnePlayerPatch));
            Patch(typeof(SingleRaceCategoryPatch));
            Patch(typeof(SingleRaceBackPatch));
            Patch(typeof(SingleRaceLabelEnablePatch));
            Patch(typeof(SingleRaceLabelUpdatePatch));
            Patch(typeof(SingleRaceLabelChangedPatch));
            Patch(typeof(SingleRaceFocusPatch));
            Patch(typeof(TrackOpponentsPatch));
            Patch(typeof(TrackYCyclingPatch));
            Patch(typeof(OpponentsRightPatch));
            Patch(typeof(OffRoadUnlockEnablePatch));
            Patch(typeof(OffRoadUnlockDisablePatch));
            Patch(typeof(OffRoadEligibilityPatch));
            Patch(typeof(OffRoadUnlockGeneratorPatch));
            Patch(typeof(DirtClassFallbackPatch));
            Patch(typeof(TrackNavPatch));
            Log.LogInfo("GCU2 One Player loaded");
        }
    }

    internal static class SingleRaceFlow
    {
        internal static bool Pending;
        internal static bool Active;
        internal static bool KeeperActive;
        internal static UnityEngine.GameObject CareerObject;
        internal const string ButtonName = "SingleRace";

        internal static void Begin(Eden.GearClub.UI.GTSMainMenuMainPanel mainPanel)
        {
            Plugin.Logger.LogInfo("Single Race: begin");
            Pending = true;
            Active = true;
            mainPanel.OnLocalMultiplayerButtonPressed();
        }
    }

    [HarmonyPatch(typeof(Eden.GearClub.UI.GTSMainMenuMainPanel), "InitializePanel")]
    internal static class SingleRaceButtonPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Eden.GearClub.UI.GTSMainMenuMainPanel __instance)
        {
            try
            {
                SingleRaceFlow.Pending = false;
                SingleRaceFlow.Active = false;
                AddButton(__instance);
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError("Single Race button: " + e);
            }
        }

        private static UnityEngine.Sprite _singleRaceSprite;
        private static bool _singleRaceSpriteTried;

        private static void ApplyCustomBackground(UnityEngine.GameObject clone)
        {
            try
            {
                if (!_singleRaceSpriteTried)
                {
                    _singleRaceSpriteTried = true;
                    var path = System.IO.Path.Combine(BepInEx.Paths.PluginPath, "GCU2OnePlayer_SingleRace.jpg");
                    if (System.IO.File.Exists(path))
                    {
                        var texture = new UnityEngine.Texture2D(2, 2, UnityEngine.TextureFormat.RGBA32, false);
                        bool ok = UnityEngine.ImageConversion.LoadImage(texture, System.IO.File.ReadAllBytes(path));
                        if (ok)
                        {
                            _singleRaceSprite = UnityEngine.Sprite.Create(texture,
                                new UnityEngine.Rect(0f, 0f, texture.width, texture.height),
                                new UnityEngine.Vector2(0.5f, 0.5f), 100f);
                            Plugin.Logger.LogInfo("single race background loaded: " + texture.width + "x" + texture.height);
                        }
                        else
                        {
                            Plugin.Logger.LogWarning("single race background: load failed");
                        }
                    }
                    else
                    {
                        Plugin.Logger.LogWarning("single race background missing: " + path);
                    }
                }

                if (_singleRaceSprite == null) return;

                var images = clone.GetComponentsInChildren<UnityEngine.UI.Image>(true);
                for (int i = 0; i < images.Length; i++)
                {
                    var image = images[i];
                    if (image == null) continue;
                    if (image.gameObject.name.IndexOf("Image", StringComparison.OrdinalIgnoreCase) < 0 &&
                        image.transform.parent != null &&
                        image.transform.parent.gameObject.name.IndexOf("Mask", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }
                    image.sprite = _singleRaceSprite;
                    image.color = UnityEngine.Color.white;
                    image.preserveAspect = false;
                    image.type = UnityEngine.UI.Image.Type.Simple;
                    Plugin.Logger.LogInfo("single race background applied to " + image.gameObject.name);
                    return;
                }

                if (images.Length > 0 && images[0] != null)
                {
                    images[0].sprite = _singleRaceSprite;
                    images[0].color = UnityEngine.Color.white;
                    images[0].preserveAspect = false;
                    images[0].type = UnityEngine.UI.Image.Type.Simple;
                    Plugin.Logger.LogInfo("single race background applied to first image " + images[0].gameObject.name);
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("single race background: " + e.Message);
            }
        }

        private static void AddButton(Eden.GearClub.UI.GTSMainMenuMainPanel panel)
        {
            var buttons = panel.GetComponentsInChildren<Button>(true);
            Button options = null;
            for (int i = 0; i < buttons.Length; i++)
            {
                var b = buttons[i];
                if (b != null && b.gameObject.name == "Options") { options = b; break; }
            }
            if (options == null)
            {
                for (int i = 0; i < buttons.Length; i++)
                {
                    var b = buttons[i];
                    if (b != null && b.gameObject.name.StartsWith("Options", StringComparison.OrdinalIgnoreCase)) { options = b; break; }
                }
            }
            if (options == null)
            {
                Plugin.Logger.LogWarning("Options button not found in main panel");
                return;
            }

            var parent = options.transform.parent;
            if (parent == null)
            {
                return;
            }
            if (parent.Find(SingleRaceFlow.ButtonName) != null)
            {
                return;
            }

            var clone = UnityEngine.Object.Instantiate(options.gameObject, parent);
            clone.name = SingleRaceFlow.ButtonName;

            var cloneBehaviours = clone.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < cloneBehaviours.Length; i++)
            {
                var behaviour = cloneBehaviours[i];
                if (behaviour != null && behaviour.GetType().Name == "LocalizedTextMeshPro")
                {
                    behaviour.enabled = false;
                    UnityEngine.Object.Destroy(behaviour);
                }
            }

            var tmp = clone.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp != null)
            {
                tmp.text = "Single Race";
            }

            ApplyCustomBackground(clone);

            var button = clone.GetComponent<Button>();
            if (button != null)
            {
                var ev = button.onClick;
                int persistent = ev.GetPersistentEventCount();
                for (int i = 0; i < persistent; i++)
                {
                    ev.SetPersistentListenerState(i, UnityEventCallState.Off);
                }
                ev.RemoveAllListeners();
                var action = DelegateSupport.ConvertDelegate<UnityAction>(new Action(() =>
                {
                    try { SingleRaceFlow.Begin(panel); }
                    catch (Exception e) { Plugin.Logger.LogError(e); }
                }));
                ev.AddListener(action);

                var nav = options.navigation;
                nav.mode = UnityEngine.UI.Navigation.Mode.Explicit;
                nav.selectOnRight = button;
                options.navigation = nav;

                var cloneNav = button.navigation;
                cloneNav.mode = UnityEngine.UI.Navigation.Mode.Explicit;
                cloneNav.selectOnLeft = options;
                button.navigation = cloneNav;
            }

            var optRt = options.GetComponent<RectTransform>();
            var cloneRt = clone.GetComponent<RectTransform>();
            var careerRt = GetPanelRect(panel, "Campaign");
            var row = parent.GetComponent<RectTransform>();
            var layoutGroup = parent.GetComponent<LayoutGroup>();
            var horizontal = layoutGroup != null ? layoutGroup.TryCast<HorizontalLayoutGroup>() : null;
            float spacing = horizontal != null ? horizontal.spacing : 16f;

            var rowButtons = new List<Button>();
            for (int i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i);
                if (child == null) continue;
                var childButton = child.GetComponent<Button>();
                if (childButton != null) rowButtons.Add(childButton);
            }

            float rowWidth = row != null ? row.rect.width : 0f;
            if (rowWidth <= 1f && optRt != null) rowWidth = optRt.rect.width * 2f;

            Button exitButton = FindExitButton(rowButtons);
            if (exitButton != null && clone != null)
            {
                clone.transform.SetSiblingIndex(exitButton.transform.GetSiblingIndex());
            }

            rowButtons.Clear();
            for (int i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i);
                if (child == null) continue;
                var childButton = child.GetComponent<Button>();
                if (childButton != null) rowButtons.Add(childButton);
            }

            exitButton = FindExitButton(rowButtons);

            float exitWidth = 0f;
            if (exitButton != null)
            {
                var exitElement = exitButton.GetComponent<LayoutElement>();
                exitWidth = exitElement != null && exitElement.preferredWidth > 1f
                    ? exitElement.preferredWidth
                    : exitButton.GetComponent<RectTransform>().rect.width;
                if (exitWidth < 50f || exitWidth > rowWidth * 0.6f) exitWidth = 0f;
            }

            int gaps = exitButton != null ? 2 : Math.Max(0, rowButtons.Count - 1);
            float partWidth = (rowWidth - spacing * gaps - exitWidth) * 0.5f;
            if (partWidth < 100f) partWidth = 0f;

            if (horizontal != null)
            {
                horizontal.childControlWidth = true;
                horizontal.childForceExpandWidth = false;
            }

            for (int i = 0; i < rowButtons.Count; i++)
            {
                var rowButton = rowButtons[i];
                if (rowButton != exitButton)
                {
                    var element = rowButton.GetComponent<LayoutElement>();
                    if (element == null) element = rowButton.gameObject.AddComponent<LayoutElement>();
                    element.flexibleWidth = 0f;
                    if (partWidth > 0f)
                    {
                        element.preferredWidth = partWidth;
                        element.minWidth = partWidth;
                    }
                }

                var nav = rowButton.navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnLeft = i > 0 ? rowButtons[i - 1] : null;
                nav.selectOnRight = i + 1 < rowButtons.Count ? rowButtons[i + 1] : null;
                rowButton.navigation = nav;
            }

            if (horizontal == null && optRt != null && cloneRt != null && partWidth > 0f)
            {
                optRt.sizeDelta = new Vector2(partWidth, optRt.sizeDelta.y);
                cloneRt.sizeDelta = new Vector2(partWidth, cloneRt.sizeDelta.y);
                cloneRt.anchoredPosition = optRt.anchoredPosition + new Vector2(partWidth + spacing, 0f);
            }

            Plugin.Logger.LogInfo("Single Race row: " + rowButtons.Count + " buttons, part=" + partWidth.ToString("0") + ", exit=" + exitWidth.ToString("0") + ", rowWidth=" + rowWidth.ToString("0") + ", spacing=" + spacing.ToString("0"));

            SingleRaceFlow.CareerObject = careerRt != null ? careerRt.gameObject : null;
            SingleRaceFlow.KeeperActive = true;
            var eventSystem = UnityEngine.EventSystems.EventSystem.current;
            if (eventSystem != null && careerRt != null)
            {
                eventSystem.SetSelectedGameObject(careerRt.gameObject);
            }
        }

        private static Button FindExitButton(List<Button> buttons)
        {
            for (int i = 0; i < buttons.Count; i++)
            {
                var name = buttons[i].gameObject.name;
                if (name.IndexOf("exit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("quit", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return buttons[i];
                }
            }
            return null;
        }

        private static RectTransform GetPanelRect(Eden.GearClub.UI.GTSMainMenuMainPanel panel, string propertyName)
        {
            try
            {
                var property = typeof(Eden.GearClub.UI.GTSMainMenuMainPanel).GetProperty(propertyName);
                if (property == null)
                {
                    return null;
                }

                var value = property.GetValue(panel);
                UnityEngine.GameObject go = value as UnityEngine.GameObject;
                if (go == null)
                {
                    var component = value as UnityEngine.Component;
                    if (component != null)
                    {
                        go = component.gameObject;
                    }
                }
                return go != null ? go.GetComponent<RectTransform>() : null;
            }
            catch
            {
                return null;
            }
        }
    }

    [HarmonyPatch(typeof(Eden.GearClub.UI.MainMenuSelectMultiplayerModePanel), "InitializePanel")]
    internal static class SingleRaceModePatch
    {
        [HarmonyPostfix]
        private static void Postfix(Eden.GearClub.UI.MainMenuSelectMultiplayerModePanel __instance)
        {
            if (!SingleRaceFlow.Pending) return;
            try { __instance.OnLocalMultiplayerModeButtonPressed(); }
            catch (Exception e) { Plugin.Logger.LogWarning("single race mode step: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(Eden.GearClub.UI.MainMenuLocalMultiplayerPanel), "InitializePanel")]
    internal static class SingleRaceArcadePatch
    {
        [HarmonyPostfix]
        private static void Postfix(Eden.GearClub.UI.MainMenuLocalMultiplayerPanel __instance)
        {
            if (!SingleRaceFlow.Pending) return;
            try { __instance.OnArcadeButtonPressed(); }
            catch (Exception e) { Plugin.Logger.LogWarning("single race arcade step: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(Eden.GearClub.UI.MainMenuSelectNumberPlayerPanel), "InitializePanel")]
    internal static class SingleRaceOnePlayerPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Eden.GearClub.UI.MainMenuSelectNumberPlayerPanel __instance)
        {
            if (!SingleRaceFlow.Pending) return;
            SingleRaceFlow.Pending = false;
            try { __instance.OnPlayerCountClick(1); }
            catch (Exception e) { Plugin.Logger.LogWarning("single race player step: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(RaceData.RaceModeData), "GetMultiPlayerMode")]
    internal static class MultiPlayerModePatch
    {
        [HarmonyPostfix]
        private static void Postfix(RaceData.RaceModeData __instance, ref Eden.Graphics.MultiPlayerMode __result)
        {
            try
            {
                var target = PushGameModePatch.InjectedRace;
                if (target != null && __instance != null && __instance.Pointer == target.Pointer)
                {
                    __result = Eden.Graphics.MultiPlayerMode.SinglePlayer;
                }
            }
            catch
            {
            }
        }
    }

    [HarmonyPatch(typeof(Eden.GCU2.MainMenu.MultiRaceDatabaseContainer), "GetMultiNetworkDataArrayByCategories")]
    internal static class AllNetworksMergePatch
    {
        private static bool _busy;

        [HarmonyPostfix]
        private static void Postfix(Eden.GCU2.MainMenu.MultiRaceDatabaseContainer __instance,
                                    Il2CppStructArray<Vehicle.Class> categoryArray,
                                    ref Il2CppReferenceArray<Eden.GCU2.MainMenu.MultiNetworkData> __result,
                                    MethodInfo __originalMethod)
        {
            if (_busy)
            {
                return;
            }

            try
            {
                _busy = true;
                if (__result == null || __result.Length == 0)
                {
                    return;
                }

                var networks = new List<Eden.GCU2.MainMenu.MultiNetworkData>();
                var byName = new Dictionary<string, Eden.GCU2.MainMenu.MultiNetworkData>();
                int before = __result.Length;

                for (int i = 0; i < __result.Length; i++)
                {
                    var network = __result[i];
                    if (network == null)
                    {
                        continue;
                    }
                    networks.Add(network);
                    var name = network.Name;
                    if (!string.IsNullOrEmpty(name) && !byName.ContainsKey(name))
                    {
                        byName[name] = network;
                    }
                }

                foreach (var cls in new[] { Vehicle.Class.A, Vehicle.Class.B, Vehicle.Class.C, Vehicle.Class.D })
                {
                    Il2CppReferenceArray<Eden.GCU2.MainMenu.MultiNetworkData> other = null;
                    try
                    {
                        var arg = MakeArray(cls);
                        other = (Il2CppReferenceArray<Eden.GCU2.MainMenu.MultiNetworkData>)__originalMethod.Invoke(__instance, new object[] { arg });
                    }
                    catch (Exception e)
                    {
                        Plugin.Logger.LogWarning("track merge class " + cls + " failed: " + e.Message);
                        continue;
                    }

                    if (other == null)
                    {
                        continue;
                    }

                    for (int i = 0; i < other.Length; i++)
                    {
                        var variant = other[i];
                        if (variant == null)
                        {
                            continue;
                        }

                        var name = variant.Name;
                        if (string.IsNullOrEmpty(name))
                        {
                            continue;
                        }

                        Eden.GCU2.MainMenu.MultiNetworkData target;
                        if (byName.TryGetValue(name, out target))
                        {
                            MergeRaces(target, variant);
                        }
                        else
                        {
                            byName[name] = variant;
                            networks.Add(variant);
                        }
                    }
                }

                if (networks.Count == before)
                {
                    Plugin.Logger.LogInfo("track merge: no extra networks (networks=" + before + ")");
                    return;
                }

                var merged = new Il2CppReferenceArray<Eden.GCU2.MainMenu.MultiNetworkData>(networks.Count);
                for (int i = 0; i < networks.Count; i++)
                {
                    merged[i] = networks[i];
                }
                __result = merged;
                Plugin.Logger.LogInfo("track merge: networks " + before + " -> " + networks.Count + ", races in first network=" + (networks[0].MultiRaceArray != null ? networks[0].MultiRaceArray.Length : 0));
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("track merge failed: " + e.Message);
            }
            finally
            {
                _busy = false;
            }
        }

        private static void MergeRaces(Eden.GCU2.MainMenu.MultiNetworkData target, Eden.GCU2.MainMenu.MultiNetworkData variant)
        {
            var ids = new HashSet<int>();
            var existing = target.MultiRaceArray;
            if (existing != null)
            {
                for (int i = 0; i < existing.Length; i++)
                {
                    var race = existing[i];
                    if (race != null && race.RoadRaceContext != null)
                    {
                        ids.Add(race.RoadRaceContext.RaceUniqueID);
                    }
                }
            }

            var extra = variant.MultiRaceArray;
            if (extra == null)
            {
                return;
            }

            for (int i = 0; i < extra.Length; i++)
            {
                var race = extra[i];
                if (race == null || race.RoadRaceContext == null)
                {
                    continue;
                }
                if (ids.Add(race.RoadRaceContext.RaceUniqueID))
                {
                    target._multiRaceList.Add(race);
                }
            }
        }

        private static Il2CppStructArray<Vehicle.Class> MakeArray(Vehicle.Class cls)
        {
            var array = new Il2CppStructArray<Vehicle.Class>(1);
            array[0] = cls;
            return array;
        }
    }

    [HarmonyPatch(typeof(Eden.GearClub.UI.MainMenuSelectCategoryPanel), "InitializePanel")]
    internal static class SingleRaceCategoryPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            SingleRaceFlow.Pending = false;
        }
    }

    [HarmonyPatch(typeof(Eden.GearClub.UI.GTSUIMainMenu), "OnBackPressed")]
    internal static class SingleRaceBackPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Eden.GearClub.UI.GTSUIMainMenu __instance)
        {
            if (TrackOpponentsPatch.ReturnToRaceRow())
            {
                return false;
            }

            if (!SingleRaceFlow.Active)
            {
                return true;
            }

            try
            {
                var current = __instance.CurrentPanel;
                if (current == null)
                {
                    return true;
                }
                if (current.TryCast<Eden.GearClub.UI.MainMenuSelectNumberPlayerPanel>() != null ||
                    current.TryCast<Eden.GearClub.UI.MainMenuSelectCategoryPanel>() != null ||
                    current.TryCast<Eden.GearClub.UI.MainMenuSelectCarPanel>() != null ||
                    current.TryCast<Eden.GearClub.UI.MainMenuSelectRacePanel>() != null)
                {
                    SingleRaceFlow.Active = false;
                    __instance.PopMenuPanelToInitialPanel();
                    return false;
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("single race back: " + e.Message);
            }
            return true;
        }
    }

    internal static class SingleRaceLabel
    {
        internal static bool ShouldOwn(UnityEngine.Component component)
        {
            try
            {
                if (component == null) return false;
                var t = component.transform;
                for (int i = 0; i < 8 && t != null; i++)
                {
                    if (t.gameObject.name == SingleRaceFlow.ButtonName) return true;
                    t = t.parent;
                }
            }
            catch
            {
            }
            return false;
        }

        internal static void Apply(UnityEngine.Component component)
        {
            try
            {
                var tmp = component.GetComponent<TextMeshProUGUI>();
                if (tmp != null) tmp.text = "Single Race";
            }
            catch
            {
            }
        }
    }

    [HarmonyPatch(typeof(global::LocalizedTextMeshPro), "OnEnable")]
    internal static class SingleRaceLabelEnablePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(global::LocalizedTextMeshPro __instance)
        {
            if (!SingleRaceLabel.ShouldOwn(__instance)) return true;
            SingleRaceLabel.Apply(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(global::LocalizedTextMeshPro), "UpdateText")]
    internal static class SingleRaceLabelUpdatePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(global::LocalizedTextMeshPro __instance)
        {
            if (!SingleRaceLabel.ShouldOwn(__instance)) return true;
            SingleRaceLabel.Apply(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(global::LocalizedTextMeshPro), "OnTextChanged")]
    internal static class SingleRaceLabelChangedPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(global::LocalizedTextMeshPro __instance)
        {
            if (!SingleRaceLabel.ShouldOwn(__instance)) return true;
            SingleRaceLabel.Apply(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(UnityEngine.EventSystems.EventSystem), "Update")]
    internal static class SingleRaceFocusPatch
    {
        internal static bool _logged;

        [HarmonyPrefix]
        private static void Prefix()
        {
            try
            {
                if (!SingleRaceFlow.KeeperActive)
                {
                    return;
                }

                var career = SingleRaceFlow.CareerObject;
                if (career == null || !career.activeInHierarchy)
                {
                    SingleRaceFlow.KeeperActive = false;
                    return;
                }

                var eventSystem = UnityEngine.EventSystems.EventSystem.current;
                if (eventSystem == null)
                {
                    return;
                }

                if (eventSystem.currentSelectedGameObject == null)
                {
                    eventSystem.SetSelectedGameObject(career);
                    if (!_logged)
                    {
                        _logged = true;
                        Plugin.Logger.LogInfo("focus keeper: selected " + career.name);
                    }
                }
            }
            catch
            {
            }
        }
    }

    internal static class SingleRaceSettings
    {
        internal const int MinOpponents = 1;
        internal const int MaxOpponents = 5;
        internal static int OpponentCount = 3;
    }

    [HarmonyPatch(typeof(Eden.GearClub.UI.MainMenuSelectRacePanel), "InitializePanel")]
    internal static class TrackOpponentsPatch
    {
        internal static UnityEngine.GameObject OpponentsButton;
        internal static UnityEngine.UI.Selectable RaceTarget;
        internal static bool ReturnToRaceRow()
        {
            return false;
        }

        [HarmonyPostfix]
        private static void Postfix(Eden.GearClub.UI.MainMenuSelectRacePanel __instance)
        {
            try
            {
                EnsureLayout(__instance);
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("opponents button: " + e.Message);
            }
        }

        private static void EnsureLayout(Eden.GearClub.UI.MainMenuSelectRacePanel panel)
        {
            var buttons = panel.GetComponentsInChildren<Button>(true);
            Button random = null;
            for (int i = 0; i < buttons.Length; i++)
            {
                var b = buttons[i];
                if (b != null && b.gameObject.name.IndexOf("Random", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    random = b;
                    break;
                }
            }
            if (random == null)
            {
                Plugin.Logger.LogInfo("opponents button: random button not found");
                return;
            }

            var parent = random.transform.parent;
            if (parent == null) return;

            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i);
                if (child != null && child.gameObject.name == "OpponentsLabel")
                {
                    UnityEngine.Object.Destroy(child.gameObject);
                }
            }

            var existing = parent.Find("OpponentsButton");
            if (existing != null)
            {
                OpponentsButton = existing.gameObject;
                SetLabel(existing.gameObject);
                return;
            }

            var clone = UnityEngine.Object.Instantiate(random.gameObject, parent);
            clone.name = "OpponentsButton";
            clone.transform.SetSiblingIndex(random.transform.GetSiblingIndex());
            clone.SetActive(true);
            OpponentsButton = clone;

            DisableLocalization(clone);
            SetLabel(clone);

            var button = clone.GetComponent<Button>();
            if (button != null)
            {
                var ev = button.onClick;
                int persistent = ev.GetPersistentEventCount();
                for (int i = 0; i < persistent; i++) ev.SetPersistentListenerState(i, UnityEventCallState.Off);
                ev.RemoveAllListeners();
                var action = DelegateSupport.ConvertDelegate<UnityAction>(new Action(() =>
                {
                    try
                    {
                        Cycle();
                    }
                    catch (Exception e)
                    {
                        Plugin.Logger.LogError(e);
                    }
                }));
                ev.AddListener(action);
            }

            var rowRect = parent.GetComponent<RectTransform>();
            var randomRt = random.GetComponent<RectTransform>();
            var cloneRt = clone.GetComponent<RectTransform>();
            var layoutGroup = parent.GetComponent<LayoutGroup>();

            float rowWidth = rowRect != null ? rowRect.rect.width : 0f;
            if (rowWidth <= 1f && randomRt != null) rowWidth = randomRt.rect.width * 2f;
            float gap = 16f;
            float half = (rowWidth - gap) * 0.5f;

            if (layoutGroup == null)
            {
                if (randomRt != null)
                {
                    randomRt.sizeDelta = new Vector2(half, randomRt.sizeDelta.y);
                    randomRt.anchoredPosition = new Vector2((half + gap) * 0.5f, randomRt.anchoredPosition.y);
                }
                if (cloneRt != null)
                {
                    cloneRt.sizeDelta = new Vector2(half, cloneRt.sizeDelta.y);
                    cloneRt.anchoredPosition = new Vector2(-(half + gap) * 0.5f, cloneRt.anchoredPosition.y);
                }
            }
            else
            {
                var horizontal = layoutGroup.TryCast<HorizontalLayoutGroup>();
                if (horizontal != null)
                {
                    horizontal.childControlWidth = true;
                    horizontal.childForceExpandWidth = false;
                }
                var randomLe = random.GetComponent<LayoutElement>();
                if (randomLe == null) randomLe = random.gameObject.AddComponent<LayoutElement>();
                randomLe.preferredWidth = half;
                randomLe.minWidth = half;
                randomLe.flexibleWidth = 0f;
                var cloneLe = clone.GetComponent<LayoutElement>();
                if (cloneLe == null) cloneLe = clone.AddComponent<LayoutElement>();
                cloneLe.preferredWidth = half;
                cloneLe.minWidth = half;
                cloneLe.flexibleWidth = 0f;
            }

            Plugin.Logger.LogInfo("opponents button added (count " + SingleRaceSettings.OpponentCount + ")");
        }

        internal static void SetLabel(UnityEngine.GameObject go)
        {
            var tmp = go.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp != null) tmp.text = "OPPONENTS: " + SingleRaceSettings.OpponentCount;
        }

        internal static void Cycle()
        {
            SingleRaceSettings.OpponentCount++;
            if (SingleRaceSettings.OpponentCount > SingleRaceSettings.MaxOpponents)
            {
                SingleRaceSettings.OpponentCount = SingleRaceSettings.MinOpponents;
            }
            if (OpponentsButton != null) SetLabel(OpponentsButton);
            Plugin.Logger.LogInfo("AI opponents set to " + SingleRaceSettings.OpponentCount);
        }

        private static void DisableLocalization(UnityEngine.GameObject go)
        {
            try
            {
                var comps = go.GetComponentsInChildren<MonoBehaviour>(true);
                for (int i = 0; i < comps.Length; i++)
                {
                    var comp = comps[i];
                    if (comp == null) continue;
                    var classPtr = comp.ObjectClass;
                    var namePtr = Il2CppInterop.Runtime.IL2CPP.il2cpp_class_get_name(classPtr);
                    var name = System.Runtime.InteropServices.Marshal.PtrToStringAnsi(namePtr);
                    if (name == "LocalizedTextMeshPro")
                    {
                        comp.enabled = false;
                        UnityEngine.Object.Destroy(comp);
                    }
                }
            }
            catch
            {
            }
        }
    }

    [HarmonyPatch(typeof(UnityEngine.UI.Selectable), "FindSelectableOnRight")]
    internal static class OpponentsRightPatch
    {
        [HarmonyPostfix]
        private static void Postfix(UnityEngine.UI.Selectable __instance, ref UnityEngine.UI.Selectable __result)
        {
            try
            {
                if (__instance == null || __instance.gameObject.name != "OpponentsButton") return;
                var canvas = __instance.GetComponentInParent<Canvas>();
                var root = canvas != null ? canvas.transform : __instance.transform;
                var buttons = root.GetComponentsInChildren<Button>(true);
                for (int i = 0; i < buttons.Length; i++)
                {
                    var b = buttons[i];
                    if (b != null && b.gameObject.name.IndexOf("Random", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        __result = b;
                        return;
                    }
                }
            }
            catch
            {
            }
        }
    }

    [HarmonyPatch(typeof(Eden.UI.MainMenu.ArcadeSelectRacePanel), "Update")]
    internal static class TrackYCyclingPatch
    {
        private static bool _wasDown;

        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                bool down = UnityEngine.Input.GetKey(KeyCode.Y) ||
                            UnityEngine.Input.GetKey(KeyCode.JoystickButton3) ||
                            UnityEngine.Input.GetKey(KeyCode.JoystickButton2);
                if (down && !_wasDown)
                {
                    TrackOpponentsPatch.Cycle();
                }
                _wasDown = down;
            }
            catch
            {
            }
        }
    }

    [HarmonyPatch(typeof(Eden.UI.MainMenu.ArcadeSelectRacePanel), "Update")]
    internal static class TrackNavPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Eden.UI.MainMenu.ArcadeSelectRacePanel __instance)
        {
            try
            {
                var canvas = __instance.GetComponentInParent<Canvas>();
                var root = canvas != null ? canvas.transform : __instance.transform;
                Transform opponents = null;
                var transforms = root.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < transforms.Length; i++)
                {
                    var t = transforms[i];
                    if (t != null && t.gameObject.name == "OpponentsButton")
                    {
                        opponents = t;
                        break;
                    }
                }
                if (opponents == null) return;

                var opponentsButton = opponents.GetComponent<UnityEngine.UI.Button>();
                if (opponentsButton == null) return;

                UnityEngine.UI.Selectable raceTarget = null;
                var selectables = __instance.GetComponentsInChildren<UnityEngine.UI.Selectable>(true);
                for (int i = 0; i < selectables.Length; i++)
                {
                    var sel = selectables[i];
                    if (sel == null || !sel.gameObject.activeInHierarchy) continue;
                    var n = sel.gameObject.name;
                    if (n == "OpponentsButton" || n.IndexOf("Random", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (n.IndexOf("Race", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        raceTarget = sel;
                        break;
                    }
                    if (raceTarget == null && sel.GetComponent<Eden.UI.MainMenu.IRaceItem>() != null)
                    {
                        raceTarget = sel;
                    }
                }

                if (raceTarget == null)
                {
                    for (int i = 0; i < selectables.Length; i++)
                    {
                        var sel = selectables[i];
                        if (sel == null || !sel.gameObject.activeInHierarchy) continue;
                        var n = sel.gameObject.name;
                        if (n == "OpponentsButton" || n.IndexOf("Random", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        if (n.IndexOf("Separator", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        raceTarget = sel;
                        break;
                    }
                }

                TrackOpponentsPatch.RaceTarget = raceTarget;
                if (raceTarget != null)
                {
                    var nav = opponentsButton.navigation;
                    nav.mode = UnityEngine.UI.Navigation.Mode.Explicit;
                    nav.selectOnUp = raceTarget;
                    nav.selectOnLeft = null;
                    nav.selectOnDown = null;
                    opponentsButton.navigation = nav;
                }

                Button randomButton = null;
                var allButtons = root.GetComponentsInChildren<Button>(true);
                for (int i = 0; i < allButtons.Length; i++)
                {
                    var b = allButtons[i];
                    if (b != null && b.gameObject != opponentsButton.gameObject &&
                        b.gameObject.name.IndexOf("Random", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        randomButton = b;
                        break;
                    }
                }

                if (randomButton != null)
                {
                    var rn = randomButton.navigation;
                    rn.mode = UnityEngine.UI.Navigation.Mode.Explicit;
                    rn.selectOnLeft = opponentsButton;
                    rn.selectOnRight = null;
                    rn.selectOnDown = null;
                    if (raceTarget != null) rn.selectOnUp = raceTarget;
                    randomButton.navigation = rn;

                    var on = opponentsButton.navigation;
                    on.selectOnRight = randomButton;
                    opponentsButton.navigation = on;
                }
            }
            catch
            {
            }
        }
    }

    internal static class OffRoadUnlock
    {
        internal static bool Active;
        internal static bool _logged;
    }

    [HarmonyPatch(typeof(Eden.GearClub.UI.MainMenuSelectCarPanel), "InitializePanel")]
    internal static class OffRoadUnlockEnablePatch
    {
        [HarmonyPrefix]
        private static void Prefix()
        {
            OffRoadUnlock.Active = true;
        }
    }

    [HarmonyPatch(typeof(Eden.GCU2.VehicleSelector.GCU2PlayerVehicleSelectorDataGenerator), "GenerateAsync")]
    internal static class OffRoadUnlockGeneratorPatch
    {
        [HarmonyPrefix]
        private static void Prefix()
        {
            OffRoadUnlock.Active = true;
        }
    }

    [HarmonyPatch(typeof(Eden.GearClub.UI.MainMenuSelectCarPanel), "TerminatePanel")]
    internal static class OffRoadUnlockDisablePatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            OffRoadUnlock.Active = false;
        }
    }

    [HarmonyPatch(typeof(Eden.GCU2.VehicleSelector.GCU2PlayerVehicleSelectorDataGenerator), "OffRoadEligibility")]
    internal static class OffRoadEligibilityPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(int roadType, ref bool __result)
        {
            if (!OffRoadUnlock.Active)
            {
                return true;
            }
            __result = true;
            if (!OffRoadUnlock._logged)
            {
                OffRoadUnlock._logged = true;
                Plugin.Logger.LogInfo("offroad unlock active: roadType=" + roadType);
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(Eden.GCU2.VehicleSelector.GCU2MultiVehicleSelectorDataGenerator), "Generate")]
    internal static class DirtClassFallbackPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Eden.GCU2.VehicleSelector.GCU2MultiVehicleSelectorDataGenerator __instance,
                                    object[] __args,
                                    System.Reflection.MethodInfo __originalMethod,
                                    ref Il2CppSystem.Collections.Generic.List<Eden.Common.VehicleSelector.VehicleSelectorData> __result)
        {
            try
            {
                if (!OffRoadUnlock.Active)
                {
                    return;
                }
                if (__result != null && __result.Count > 0)
                {
                    return;
                }
                if (__args == null || __args.Length < 2)
                {
                    return;
                }

                var menu = UnityEngine.Object.FindObjectOfType<Eden.GearClub.UI.GTSUIMainMenu>();
                if (menu == null)
                {
                    Plugin.Logger.LogInfo("dirt fallback: menu not found");
                    return;
                }

                var databases = menu.VehicleProfileGeneratorDatabaseArray;
                if (databases == null)
                {
                    return;
                }

                for (int i = 0; i < databases.Length; i++)
                {
                    var database = databases[i];
                    if (database == null)
                    {
                        continue;
                    }
                    var alternate = (Il2CppSystem.Collections.Generic.List<Eden.Common.VehicleSelector.VehicleSelectorData>)__originalMethod.Invoke(__instance, new object[] { __args[0], database });
                    if (alternate != null && alternate.Count > 0)
                    {
                        __result = alternate;
                        Plugin.Logger.LogInfo("dirt fallback: database " + i + " gives " + alternate.Count + " cars");
                        return;
                    }
                }

                Plugin.Logger.LogInfo("dirt fallback: no database had cars for this category");
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("dirt fallback: " + e.Message);
            }
        }
    }

    [HarmonyPatch(typeof(GameManager), "PushGameMode")]
    internal static class PushGameModePatch
    {
        private static int AiCount { get { return SingleRaceSettings.OpponentCount; } }
        private const float AiSetupRatio = 0.5f;

        internal static RaceData.RaceModeData InjectedRace;

        [HarmonyPrefix]
        private static void Prefix(IGameModeData gameModeData)
        {
            try
            {
                SingleRaceFlow.Pending = false;
                if (gameModeData == null)
                {
                    Plugin.Logger.LogInfo("PushGameMode: null data");
                    return;
                }

                var data = gameModeData.TryCast<RaceData.RaceModeData>();
                if (data == null)
                {
                    Plugin.Logger.LogInfo("PushGameMode: non-race data " + gameModeData.GetType().Name);
                    return;
                }

                var racers = data.PredefinedRacers;
                Plugin.Logger.LogInfo("PushGameMode: race data, predefined racers = " + (racers != null ? racers.Count.ToString() : "null"));


                if (racers == null || racers.Count != 1)
                {
                    return;
                }

                var first = racers[0];
                if (first == null || first.TryCast<RaceData.SplitScreenPlayerData>() == null)
                {
                    Plugin.Logger.LogInfo("PushGameMode: not a 1-player split-screen race");
                    return;
                }

                InjectOnePlayer(data, racers, first);
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError("AI injection failed: " + e);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void InjectOnePlayer(RaceData.RaceModeData data, Il2CppSystem.Collections.Generic.List<RaceData.RacerData> racers, RaceData.RacerData first)
        {
            InjectedRace = data;

            var race = data.Race;
            var gcu2Race = race != null ? race.TryCast<Eden.GCU2.Race.GCU2Race>() : null;
            if (gcu2Race == null)
            {
                Plugin.Logger.LogWarning("race is not GCU2Race; cannot resolve vehicle database");
                return;
            }

            var roadType = gcu2Race.GetRoadType();
            Plugin.Logger.LogInfo("roadType=" + roadType + " raceOpponentCount=" + gcu2Race.OpponentCount);

            var profile = first.VehicleProfile;
            if (profile == null)
            {
                Plugin.Logger.LogWarning("player vehicle profile is null");
                return;
            }

            var container = VehicleProfileDatabaseNavigator.GetDatabaseForRoadType(roadType);
            var database = container != null ? container.Database : null;
            int profileCount = database != null ? database.ProfileCount : -1;
            Plugin.Logger.LogInfo("vehicle database: profiles=" + profileCount + " models=" + CountModels(database));

            if (profileCount <= 0 && container != null)
            {
                container.Load();
                database = container.Database;
                profileCount = database != null ? database.ProfileCount : -1;
                Plugin.Logger.LogInfo("after Load: profiles=" + profileCount + " models=" + CountModels(database));
            }

            if (database == null || profileCount <= 0)
            {
                Plugin.Logger.LogWarning("no usable vehicle database");
                return;
            }

            if (roadType != RoadType.Normal && roadType != RoadType.OffRoad && !DatabaseContainsModel(database, profile.ModelDescUniqueID))
            {
                try
                {
                    var normalContainer = VehicleProfileDatabaseNavigator.GetDatabaseForRoadType(RoadType.Normal);
                    var normalDatabase = normalContainer != null ? normalContainer.Database : null;
                    if (normalDatabase == null || normalDatabase.ProfileCount <= 0)
                    {
                        if (normalContainer != null) normalContainer.Load();
                        normalDatabase = normalContainer != null ? normalContainer.Database : null;
                    }
                    if (normalDatabase != null && DatabaseContainsModel(normalDatabase, profile.ModelDescUniqueID))
                    {
                        Plugin.Logger.LogInfo("opponent database switched to Normal (player car not in " + roadType + " database)");
                        database = normalDatabase;
                    }
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogWarning("normal database fallback failed: " + e.Message);
                }
            }

            int added = 0;
            bool offroad = roadType == RoadType.OffRoad;
            if (offroad)
            {
                Plugin.Logger.LogInfo("offroad race: using generator-built opponents");
            }
            else
            {
                try
                {
                    added = AddClassMatchedOpponents(race, profile, database, racers);
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogWarning("class-matched opponents failed: " + e.Message);
                }
            }

            if (added == 0)
            {
                try
                {
                    added = AddGeneratedOpponents(race, profile, database, racers);
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogWarning("generated opponents failed: " + e.Message);
                }
            }

            if (added == 0 && !offroad)
            {
                added = AddClonedOpponents(racers, profile);
            }

            if (added > 0 && racers.Count > 1)
            {
                try
                {
                    var player = racers[0];
                    racers.RemoveAt(0);
                    racers.Add(player);
                    Plugin.Logger.LogInfo("player moved to last grid slot (racer order: AI first)");
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogWarning("player reorder failed: " + e.Message);
                }
            }

            Plugin.Logger.LogInfo("Added " + added + " AI opponents; predefined racers now " + racers.Count);
        }

        private static bool DatabaseContainsModel(VehicleProfileDatabase database, int modelUid)
        {
            try
            {
                var templates = database != null ? database._database : null;
                if (templates == null) return false;
                var scan = templates.GetEnumerator();
                while (scan.MoveNext())
                {
                    var template = scan.Current;
                    if (template != null && template.ModelDescUID == modelUid) return true;
                }
            }
            catch
            {
            }
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int AddClassMatchedOpponents(Eden.Catalogs.IRace race, GTSProfile.GTSVehicleProfile playerProfile, VehicleProfileDatabase database, Il2CppSystem.Collections.Generic.List<RaceData.RacerData> racers)
        {
            int playerModelUid = playerProfile.ModelDescUniqueID;
            var templates = database._database;
            if (templates == null)
            {
                return 0;
            }

            Vehicle.Class playerClass = default(Vehicle.Class);
            bool classKnown = false;
            int playerIp = 0;
            var scan = templates.GetEnumerator();
            while (scan.MoveNext())
            {
                var template = scan.Current;
                if (template != null && template.ModelDescUID == playerModelUid)
                {
                    playerClass = template.VehicleClass;
                    playerIp = (int)template.IP;
                    classKnown = true;
                    break;
                }
            }

            if (!classKnown)
            {
                Plugin.Logger.LogInfo("player model " + playerModelUid + " not found in database; skipping class match");
                return 0;
            }

            int minIp = 0;
            int maxIp = 0;
            float worstRatio = 0.5f;
            float bestRatio = 0.5f;
            try
            {
                var gcu2Race = race != null ? race.TryCast<Eden.GCU2.Race.GCU2Race>() : null;
                if (gcu2Race != null)
                {
                    minIp = gcu2Race.OpponentsMinIP;
                    maxIp = gcu2Race.OpponentsMaxIP;
                    var aiSetup = gcu2Race.AiSetup;
                    if (aiSetup != null)
                    {
                        worstRatio = aiSetup.WorstAiRatio;
                        bestRatio = aiSetup.BestAiRatio;
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("ai setup read failed: " + e.Message);
            }

            if (minIp <= 0 && maxIp <= 0)
            {
                minIp = UnityEngine.Mathf.RoundToInt(playerIp * 0.9f);
                maxIp = UnityEngine.Mathf.RoundToInt(playerIp * 1.1f);
            }
            if (minIp > maxIp)
            {
                int swap = minIp;
                minIp = maxIp;
                maxIp = swap;
            }
            if (worstRatio < 0f) worstRatio = 0f;
            if (bestRatio < worstRatio) bestRatio = worstRatio;
            Plugin.Logger.LogInfo("AI balance: playerIp=" + playerIp + " window=[" + minIp + "," + maxIp + "] aiSetup=[" + worstRatio.ToString("0.00") + "," + bestRatio.ToString("0.00") + "]");

            var uids = new List<int>();
            var allClassUids = new List<int>();

            var seen = new HashSet<int>();
            var seenAll = new HashSet<int>();
            var candidates = templates.GetEnumerator();
            while (candidates.MoveNext())
            {
                var template = candidates.Current;
                if (template == null || template.VehicleClass != playerClass)
                {
                    continue;
                }
                int uid = template.ModelDescUID;
                if (uid == 0 || uid == playerModelUid)
                {
                    continue;
                }
                if (seenAll.Add(uid))
                {
                    allClassUids.Add(uid);
                }
                float ip = template.IP;
                if (ip < minIp || ip > maxIp)
                {
                    continue;
                }
                if (!seen.Add(uid))
                {
                    continue;
                }
                uids.Add(uid);
            }

            Plugin.Logger.LogInfo("class " + playerClass + " candidates in window: " + uids.Count + " (class total " + allClassUids.Count + ")");
            if (uids.Count < AiCount)
            {
                Plugin.Logger.LogWarning("AI balance: not enough cars in window, using whole class");
                uids = allClassUids;
            }
            if (uids.Count < AiCount)
            {
                return 0;
            }

            Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Eden.GCU2.RivalPortrait> portraits = null;
            try
            {
                var rivalPortraits = Eden.GCU2.Database.GCU2DatabaseHelper.RivalPortraits;
                if (rivalPortraits != null)
                {
                    portraits = rivalPortraits.GetRandomOpponentsArray(AiCount);
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("rival portraits unavailable: " + e.Message);
            }

            var random = new System.Random();
            var used = new HashSet<int>();
            int added = 0;
            int guard = 0;

            while (added < AiCount && used.Count < uids.Count && guard++ < 200)
            {
                int index = random.Next(uids.Count);
                if (!used.Add(index))
                {
                    continue;
                }

                GTSProfile.GTSVehicleProfile opponentProfile;
                try
                {
                    opponentProfile = database.TryFindNearestProfile(playerIp, uids[index]);
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogWarning("profile lookup failed for model " + uids[index] + ": " + e.Message);
                    continue;
                }

                if (opponentProfile == null)
                {
                    continue;
                }

                Eden.GCU2.RivalPortrait portrait = null;
                if (portraits != null && added < portraits.Length)
                {
                    portrait = portraits[added];
                }

                float ratio = worstRatio + (bestRatio - worstRatio) * (float)random.NextDouble();
                var opponent = new Eden.GCU2.GCU2OpponentRacerData(opponentProfile, ratio, portrait, null);
                racers.Add(opponent);
                added++;
                Plugin.Logger.LogInfo("AI opponent " + added + ": model=" + uids[index] + " ratio=" + ratio.ToString("0.00"));
            }

            Plugin.Logger.LogInfo("class-matched opponents added: " + added + " (class " + playerClass + ")");
            return added;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int AddGeneratedOpponents(Eden.Catalogs.IRace race, GTSProfile.GTSVehicleProfile playerProfile, VehicleProfileDatabase database, Il2CppSystem.Collections.Generic.List<RaceData.RacerData> racers)
        {
            var allUids = new Il2CppSystem.Collections.Generic.List<int>();
            var templates = database._database;
            if (templates == null)
            {
                return 0;
            }

            var scan = templates.GetEnumerator();
            while (scan.MoveNext())
            {
                var template = scan.Current;
                if (template != null)
                {
                    allUids.Add(template.ModelDescUID);
                }
            }

            Plugin.Logger.LogInfo("all models: " + allUids.Count);
            if (allUids.Count == 0)
            {
                return 0;
            }

            return GenerateWith(race, playerProfile, database, racers, allUids, "all");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int GenerateWith(Eden.Catalogs.IRace race, GTSProfile.GTSVehicleProfile playerProfile, VehicleProfileDatabase database,
                                        Il2CppSystem.Collections.Generic.List<RaceData.RacerData> racers,
                                        Il2CppSystem.Collections.Generic.List<int> uids, string label)
        {
            var filter = new Vehicle.VehicleFilterModelDescription(uids.Cast<Il2CppSystem.Collections.Generic.IEnumerable<int>>()).Cast<Vehicle.IVehicleFilter>();
            var generator = new Eden.GCU2.ExhibitionRacerDataGenerator(race);
            var generated = generator.Generate(playerProfile, AiCount, filter, database);
            int count = generated != null ? generated.Length : 0;
            Plugin.Logger.LogInfo(label + " filter: Generate returned " + count + " racer data");
            if (generated == null)
            {
                return 0;
            }

            int added = 0;
            for (int i = 0; i < generated.Length; i++)
            {
                var candidate = generated[i];
                if (candidate == null)
                {
                    continue;
                }

                var playerLike = candidate.TryCast<RaceData.PlayerRacerData>();
                if (playerLike != null)
                {
                    Plugin.Logger.LogWarning("generator returned player-like racer at " + i + " (" + candidate.GetType().Name + "); skipped");
                    continue;
                }

                var generatedOpponent = candidate.TryCast<Eden.GCU2.GCU2OpponentRacerData>();
                Plugin.Logger.LogInfo("generated racer " + i + ": " + (generatedOpponent != null ? "Opponent" : candidate.GetType().Name));
                racers.Add(candidate);
                added++;
            }
            return added;
        }

        private static int CountModels(VehicleProfileDatabase database)
        {
            var dict = database != null ? database._modelDescriptionIPRangeDictionary : null;
            return dict != null ? dict.Count : 0;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int AddClonedOpponents(Il2CppSystem.Collections.Generic.List<RaceData.RacerData> racers, GTSProfile.GTSVehicleProfile playerProfile)
        {
            Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Eden.GCU2.RivalPortrait> portraits = null;
            try
            {
                var rivalPortraits = Eden.GCU2.Database.GCU2DatabaseHelper.RivalPortraits;
                if (rivalPortraits != null)
                {
                    portraits = rivalPortraits.GetRandomOpponentsArray(AiCount);
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("rival portraits unavailable: " + e.Message);
            }

            int added = 0;
            for (int i = 0; i < AiCount; i++)
            {
                var clone = new GTSProfile.GTSVehicleProfile();
                clone.ModelDescUniqueID = playerProfile.ModelDescUniqueID;
                clone.DescUniqueID = playerProfile.DescUniqueID;
                clone.Name = playerProfile.Name;
                clone.CopyCosmeticsFrom(playerProfile);

                Eden.GCU2.RivalPortrait portrait = null;
                if (portraits != null && i < portraits.Length)
                {
                    portrait = portraits[i];
                }

                var opponent = new Eden.GCU2.GCU2OpponentRacerData(clone, AiSetupRatio, portrait, null);
                racers.Add(opponent);
                added++;
            }

            Plugin.Logger.LogInfo("cloned player profile " + added + " times for opponents");
            return added;
        }
    }
}
