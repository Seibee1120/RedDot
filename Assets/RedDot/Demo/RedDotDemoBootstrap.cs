using System;
using System.Diagnostics;
using RedDotFramework.Unity;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RedDotFramework.Demo
{
    public sealed class RedDotDemoBootstrap : MonoBehaviour
    {
        private const int Root = 1;
        private const int Mail = 2;
        private const int Weapon = 3;
        private const int Skill = 4;
        private const int Stress = 10;
        private const int StressGroups = 100;
        private const int StressLeavesPerGroup = 10;

        private readonly System.Random random = new System.Random(12345);
        private readonly int[] stressLeaves = new int[StressGroups * StressLeavesPerGroup];

        private RedDotSystem system;
        private Text statusText;
        private Text stressText;

        private void Start()
        {
            RedDotUnityHost host = RedDotUnityHost.Create();
            host.Initialize(BuildConfig, new InMemoryRedDotSeenStore(), 4096);
            system = RedDotUnityHost.System;
            BuildUI();
        }

        private RedDotConfig BuildConfig()
        {
            RedDotConfig config = new RedDotConfig()
                .Add(new RedDotNodeDefinition(Root).WithName("Root").WithAggregation(RedDotAggregation.Any))
                .Add(new RedDotNodeDefinition(Mail).WithName("Mail").WithParents(Root))
                .Add(new RedDotNodeDefinition(Weapon).WithName("Weapon").WithParents(Root))
                .Add(new RedDotNodeDefinition(Skill).WithName("Skill").WithParents(Root))
                .Add(new RedDotNodeDefinition(Stress).WithName("Stress").WithAggregation(RedDotAggregation.Sum));

            int index = 0;
            for (int group = 0; group < StressGroups; group++)
            {
                int groupId = 1000 + group;
                config.Add(new RedDotNodeDefinition(groupId).WithName($"Stress/Group{group}").WithParents(Stress));
                for (int leaf = 0; leaf < StressLeavesPerGroup; leaf++)
                {
                    int leafId = 10000 + group * StressLeavesPerGroup + leaf;
                    config.Add(new RedDotNodeDefinition(leafId).WithName($"Stress/Group{group}/Leaf{leaf}").WithParents(groupId));
                    stressLeaves[index++] = leafId;
                }
            }

            return config;
        }

        private void Update()
        {
            if (system == null)
            {
                return;
            }

            RedDotDiagnostics diagnostics = system.Diagnostics;
            statusText.text = $"Root {system.GetCount(Root)} | Mail {system.GetCount(Mail)} | Weapon {system.GetCount(Weapon)} | Skill {system.GetCount(Skill)} | Stress {system.GetCount(Stress)}\n" +
                              $"pending {diagnostics.DirtyCount} | flush {diagnostics.LastFlushMilliseconds:F3} ms | processed {diagnostics.LastProcessedNodes} | notify {diagnostics.LastNotificationCount}";
        }

        private void BuildUI()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (EventSystem.current == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            }

            GameObject canvasObject = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);

            GameObject panel = CreateUiObject("Panel", canvasObject.transform);
            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.06f, 0.04f);
            panelRect.anchorMax = new Vector2(0.94f, 0.96f);
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;
            Image panelImage = panel.AddComponent<Image>();
            panelImage.color = new Color(0.08f, 0.09f, 0.12f, 0.96f);
            VerticalLayoutGroup layout = panel.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 10f;
            layout.padding = new RectOffset(24, 24, 24, 24);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            CreateLabel(panel.transform, "Red Dot Framework Demo", font, 36, 1f);
            CreateRedDotRow(panel.transform, "Mail", Mail, font);
            CreateRedDotRow(panel.transform, "Weapon", Weapon, font);
            CreateRedDotRow(panel.transform, "Skill", Skill, font);
            CreateRedDotRow(panel.transform, "Root", Root, font);

            CreateButton(panel.transform, "Mail +1", font, () => AddCount(Mail, 1));
            CreateButton(panel.transform, "Mail Clear", font, () => system.SetCount(Mail, 0, true));
            CreateButton(panel.transform, "Mail Seen", font, () =>
            {
                system.SetSeen(Mail, true);
                system.Flush();
            });
            CreateButton(panel.transform, "Weapon +1", font, () => AddCount(Weapon, 1));
            CreateButton(panel.transform, "Skill +1", font, () => AddCount(Skill, 1));
            CreateButton(panel.transform, "Flush", font, () => system.Flush());
            CreateButton(panel.transform, "Stress 10000 updates", font, RunStress);

            statusText = CreateLabel(panel.transform, string.Empty, font, 24, 2.2f);
            stressText = CreateLabel(panel.transform, string.Empty, font, 24, 0.6f);
        }

        private void AddCount(int id, int delta)
        {
            RedDotId redDotId = new RedDotId(id);
            system.SetCount(redDotId, system.GetValue(redDotId).Count + delta, true);
        }

        private void RunStress()
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            for (int i = 0; i < 10000; i++)
            {
                system.SetCount(stressLeaves[random.Next(stressLeaves.Length)], random.Next(0, 2));
            }

            int processed = system.Flush();
            stopwatch.Stop();
            stressText.text = $"10000 updates: {stopwatch.Elapsed.TotalMilliseconds:F2} ms, processed {processed} nodes";
        }

        private void CreateRedDotRow(Transform parent, string name, int id, Font font)
        {
            GameObject row = CreateUiObject(name, parent);
            Image background = row.AddComponent<Image>();
            background.color = new Color(0.14f, 0.16f, 0.21f, 1f);
            HorizontalLayoutGroup layout = row.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 12f;
            layout.padding = new RectOffset(16, 16, 8, 8);
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            LayoutElement rowElement = row.AddComponent<LayoutElement>();
            rowElement.preferredHeight = 64f;

            Text label = CreateLabel(row.transform, $"{name} ({id})", font, 26, 0f);
            LayoutElement labelElement = label.GetComponent<LayoutElement>();
            labelElement.flexibleWidth = 1f;
            labelElement.preferredWidth = 320f;

            GameObject dot = CreateUiObject("Dot", row.transform);
            Image dotImage = dot.AddComponent<Image>();
            dotImage.color = new Color(1f, 0.21f, 0.21f, 1f);
            dotImage.raycastTarget = false;
            LayoutElement dotElement = dot.AddComponent<LayoutElement>();
            dotElement.preferredWidth = 28f;
            dotElement.preferredHeight = 28f;

            Button button = row.AddComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener(() => AddCount(id, 1));

            RedDotBinder binder = row.AddComponent<RedDotBinder>();
            binder.Bind(id, dot);
        }

        private Button CreateButton(Transform parent, string text, Font font, Action onClick)
        {
            GameObject buttonObject = CreateUiObject(text, parent);
            Image image = buttonObject.AddComponent<Image>();
            image.color = new Color(0.18f, 0.32f, 0.56f, 1f);
            Button button = buttonObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => onClick());
            LayoutElement element = buttonObject.AddComponent<LayoutElement>();
            element.preferredHeight = 58f;
            CreateLabel(buttonObject.transform, text, font, 24, 1f);
            return button;
        }

        private static Text CreateLabel(Transform parent, string text, Font font, int size, float preferredHeight)
        {
            GameObject labelObject = CreateUiObject("Label", parent);
            Text label = labelObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.color = Color.white;
            label.alignment = TextAnchor.MiddleLeft;
            label.raycastTarget = false;
            label.text = text;
            RectTransform rect = labelObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            LayoutElement element = labelObject.AddComponent<LayoutElement>();
            element.preferredHeight = preferredHeight > 0f ? preferredHeight * size : size + 8f;
            return label;
        }

        private static GameObject CreateUiObject(string name, Transform parent)
        {
            GameObject gameObject = new GameObject(name, typeof(RectTransform));
            gameObject.transform.SetParent(parent, false);
            return gameObject;
        }
    }
}
