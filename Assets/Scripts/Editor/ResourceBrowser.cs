using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TheLastArk.Data;
using TheLastArk.Character;
using TheLastArk.UI;
using UnityEditor;
using UnityEngine;

internal static class ResourceBrowser
{
    private const int PageSize = 60;
    private const string IconSizeKey = "TheLastArk.ResourceBrowser.IconSize";
    private const string LabelSizeKey = "TheLastArk.ResourceBrowser.LabelSize";
    private const string TooltipSizeKey = "TheLastArk.ResourceBrowser.TooltipSize";
    private static readonly List<string> paths = new List<string>();
    private static readonly List<string> filtered = new List<string>();
    private static readonly Dictionary<string, string> displayNames = new Dictionary<string, string>();
    private static readonly Dictionary<string, string> groups = new Dictionary<string, string>();
    private static readonly Dictionary<string, string> descriptions = new Dictionary<string, string>();
    private static readonly string[] categoryNames = { "전체", "장비", "유물", "시너지", "상태이상", "사이클" };
    private static readonly string[] categoryFolders = { "", "Equipment", "Relic", "Synergy", "Status", "Cycle" };
    private static string search = "";
    private static int kind;
    private static int iconCategory;
    private static int page;
    private static bool dirty = true;
    private static Vector2 scroll;
    private static UnityEngine.Object selected;
    private static GUIStyle centeredLabel;
    private static GUIStyle tooltipStyle;
    private static int iconSize = Mathf.Clamp(EditorPrefs.GetInt(IconSizeKey, 128), 64, 256);
    private static int labelSize = Mathf.Clamp(EditorPrefs.GetInt(LabelSizeKey, 15), 10, 28);
    private static int tooltipSize = Mathf.Clamp(EditorPrefs.GetInt(TooltipSizeKey, 16), 10, 28);
    private static string hoveredDescription;
    private static Vector2 hoveredScreenPosition;
    private static readonly Type audioUtil = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
    private static readonly MethodInfo play = audioUtil?.GetMethod("PlayPreviewClip", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(AudioClip), typeof(int), typeof(bool) }, null);
    private static readonly MethodInfo stop = audioUtil?.GetMethod("StopAllPreviewClips", BindingFlags.Static | BindingFlags.Public);

    public static void Invalidate() { dirty = true; }
    public static void StopAudio() { stop?.Invoke(null, null); }

    public static void DrawFilters()
    {
        EditorGUILayout.LabelField("리소스", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        int nextKind = GUILayout.Toolbar(kind, new[] { "전체", "이미지", "사운드" });
        if (nextKind != kind) { kind = nextKind; iconCategory = 0; }
        search = EditorGUILayout.TextField("검색", search);
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("아이콘 분류", EditorStyles.boldLabel);
        for (int i = 1; i < categoryNames.Length; i++)
        {
            if (GUILayout.Toggle(kind != 2 && iconCategory == i, i + ". " + categoryNames[i], "Button", GUILayout.Height(24)))
            {
                if (iconCategory != i || kind == 2) { iconCategory = i; kind = 1; GUI.changed = true; }
            }
        }
        if (EditorGUI.EndChangeCheck()) { dirty = true; page = 0; scroll = Vector2.zero; }
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("보기 크기", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        iconSize = EditorGUILayout.IntSlider("이미지", iconSize, 64, 256);
        labelSize = EditorGUILayout.IntSlider("이름 글씨", labelSize, 10, 28);
        tooltipSize = EditorGUILayout.IntSlider("효과 글씨", tooltipSize, 10, 28);
        if (EditorGUI.EndChangeCheck())
        {
            EditorPrefs.SetInt(IconSizeKey, iconSize);
            EditorPrefs.SetInt(LabelSizeKey, labelSize);
            EditorPrefs.SetInt(TooltipSizeKey, tooltipSize);
        }
        if (GUILayout.Button("새로고침")) { AssetDatabase.Refresh(); dirty = true; }
        EditorGUILayout.HelpBox("아이콘에 마우스를 올려 효과를 확인하세요. 클릭하면 Inspector에서 설정을 볼 수 있습니다.", MessageType.None);
    }

    private static void AddName(Sprite sprite, string name, string group)
    {
        if (sprite == null || string.IsNullOrEmpty(name)) return;
        string path = AssetDatabase.GetAssetPath(sprite);
        if (string.IsNullOrEmpty(path)) return;
        if (displayNames.TryGetValue(path, out string existing) && existing != name)
            displayNames[path] = existing + " / " + name;
        else displayNames[path] = name;
        if (!groups.ContainsKey(path)) groups[path] = group;
    }

    private static void AddDescription(Sprite sprite, string description)
    {
        if (sprite == null || string.IsNullOrWhiteSpace(description)) return;
        string path = AssetDatabase.GetAssetPath(sprite);
        if (string.IsNullOrEmpty(path)) return;
        if (descriptions.TryGetValue(path, out string existing))
        {
            if (!existing.Contains(description)) descriptions[path] = existing + "\n\n" + description;
        }
        else descriptions[path] = description;
    }

    internal static string EquipmentTooltip(EquipmentData item)
    {
        string label = item.isSpecial ? "특수 장비" : item.category + " 장비 · " + item.starLevel + "단계";
        string text = item.equipmentName + "\n" + label;
        string details = ManagementInventory.EquipmentDescription(item);
        if (!string.IsNullOrWhiteSpace(details)) text += "\n\n" + details;
        if (!string.IsNullOrEmpty(item.parentEquipmentID))
        {
            var parent = EquipmentDatabase.GetEquipment(item.parentEquipmentID);
            if (parent != null) text += "\n\n이전 단계: " + parent.equipmentName;
        }
        if (item.synthesisResultIDs != null && item.synthesisResultIDs.Count > 0)
        {
            var next = item.synthesisResultIDs.Select(EquipmentDatabase.GetEquipment).Where(e => e != null).Select(e => e.equipmentName).ToArray();
            if (next.Length > 0) text += "\n다음 단계: " + string.Join(" / ", next);
        }
        return text;
    }

    internal static string StatusDescription(EffectType type)
    {
        switch (type)
        {
            case EffectType.Damage: return "체력 피해를 표시합니다.";
            case EffectType.Heal: return "체력 회복을 표시합니다.";
            case EffectType.MentalDamage: return "정신력 피해를 표시합니다.";
            case EffectType.MentalHeal: return "정신력 회복을 표시합니다.";
            case EffectType.Resurrection: return "부활 효과를 표시합니다.";
            case EffectType.Stun: return "기절한 대상은 행동할 수 없습니다.";
            case EffectType.Bleed: return "물리 공격으로 체력 피해를 받을 때 현재 출혈만큼 추가 피해를 받습니다. 출혈이 1 줄어든 뒤 해당 타격의 출혈이 더해집니다.";
            case EffectType.Poison: return "라운드 종료에 독 수치만큼 피해를 받습니다. 발동 후 독 수치는 10% 감소합니다.";
            case EffectType.Burn: return "라운드 종료에 최대 체력과 화상 수치에 비례해 피해를 받습니다.";
            case EffectType.Fear: return "라운드 종료에 정신 피해를 받습니다. 잃은 정신력 비율이 높을수록 피해가 증가합니다.";
            case EffectType.Strength: return "공격력이 증가합니다.";
            case EffectType.Weakness: return "공격력이 감소합니다.";
            case EffectType.Amplification: return "주문력이 증가합니다.";
            case EffectType.Frailty: return "주문력이 감소합니다.";
            case EffectType.Protection: return "방어력이 증가합니다.";
            case EffectType.Vulnerable: return "방어력이 감소합니다.";
            case EffectType.MagicGuard: return "마법 저항력이 증가합니다.";
            case EffectType.Corrosion: return "마법 저항력이 감소합니다.";
            default: return "효과 정보 미연결";
        }
    }

    private static void BuildNames()
    {
        displayNames.Clear(); groups.Clear(); descriptions.Clear();
        foreach (var item in EquipmentDatabase.GetAllEquipments())
        {
            string path = "Assets/Resources/Icons/Equipment/" + item.equipmentID + ".png";
            displayNames[path] = item.equipmentName;
            groups[path] = item.category == "특수" ? "특수 장비" : item.category + " 장비";
            descriptions[path] = EquipmentTooltip(item);
        }
        foreach (string guid in AssetDatabase.FindAssets("t:RelicData", new[] { "Assets/Resources/Relics" }))
        {
            var item = AssetDatabase.LoadAssetAtPath<RelicData>(AssetDatabase.GUIDToAssetPath(guid));
            if (item != null)
            {
                string group = item.rarity == RelicRarity.Legendary ? "전설 유물" : "일반 유물";
                AddName(item.icon, item.relicName, group);
                AddDescription(item.icon, item.relicName + "\n" + group + "\n\n" + (string.IsNullOrWhiteSpace(item.description) ? "효과 정보 미연결" : item.description));
            }
        }
        foreach (SynergyType type in Enum.GetValues(typeof(SynergyType)))
        {
            var info = SynergyDatabase.GetInfo(type);
            var sprite = SynergyDatabase.GetIcon(type);
            string group = info.isFaction ? "진영 시너지" : "직업 시너지";
            AddName(sprite, info.displayName, group);
            string tiers = info.tiers == null ? "" : string.Join("\n", info.tiers.Select(t => t.description).ToArray());
            string detail = string.Join("\n\n", new[] { info.summaryDescription, tiers }.Where(s => !string.IsNullOrWhiteSpace(s)).ToArray());
            AddDescription(sprite, info.displayName + "\n" + group + "\n\n" + (string.IsNullOrWhiteSpace(detail) ? "효과 정보 미연결" : detail));
        }
        var library = AssetDatabase.LoadAssetAtPath<IconLibrary>("Assets/Resources/Icons/IconLibrary.asset");
        if (library != null && library.entries != null)
            foreach (var entry in library.entries)
                if (entry != null)
                {
                    string name = IconLibrary.GetDisplayName(entry.effectType);
                    AddName(entry.icon, name, "상태이상·전투 효과");
                    AddDescription(entry.icon, name + "\n상태이상·전투 효과\n\n" + StatusDescription(entry.effectType));
                }
        if (library != null)
        {
            AddName(library.commonEnhancementIcon, "적 강화", "상태이상·전투 효과");
            AddDescription(library.commonEnhancementIcon, "적 강화\n상태이상·전투 효과\n\n일반 적의 강화 상태를 표시합니다.");
        }
        displayNames["Assets/Resources/Icons/Cycle/cycle_gear.png"] = "사이클";
        groups["Assets/Resources/Icons/Cycle/cycle_gear.png"] = "사이클";
        descriptions["Assets/Resources/Icons/Cycle/cycle_gear.png"] = "사이클\n\n전투 중 사이클 번호와 아군·적군 턴을 표시하는 시계의 톱니 아이콘입니다.";
    }

    private static void Refresh()
    {
        if (!dirty) return;
        BuildNames(); paths.Clear();
        if (kind != 2) paths.AddRange(AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath));
        if (kind != 1) paths.AddRange(AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath));
        filtered.Clear();
        filtered.AddRange(paths.Where(p => (kind == 2 || iconCategory == 0 || IconCategory(p) == iconCategory)
            && (p.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 || (displayNames.TryGetValue(p, out string name) && name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)))
            .Distinct().OrderBy(p => p, StringComparer.OrdinalIgnoreCase));
        page = Mathf.Clamp(page, 0, Mathf.Max(0, (filtered.Count - 1) / PageSize));
        dirty = false;
    }

    internal static int IconCategory(string path)
    {
        for (int i = 1; i < categoryFolders.Length; i++)
            if (path.StartsWith("Assets/Resources/Icons/" + categoryFolders[i] + "/", StringComparison.OrdinalIgnoreCase)) return i;
        return 0;
    }

    private static string Group(string path)
    {
        return groups.TryGetValue(path, out string group) ? group : "이름 미연결";
    }

    private static int GroupOrder(string group)
    {
        string[] order = { "공격력 장비", "주문력 장비", "방어력 장비", "마법 저항력 장비", "체력 장비", "정신력 장비", "특수 장비", "일반 유물", "전설 유물", "진영 시너지", "직업 시너지", "상태이상·전투 효과", "사이클", "이름 미연결" };
        int index = Array.IndexOf(order, group);
        return index < 0 ? order.Length : index;
    }

    public static void DrawContent(float availableWidth)
    {
        Refresh();
        hoveredDescription = null;
        EditorGUILayout.BeginVertical(GUI.skin.box, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField($"검색 결과 {filtered.Count}개", EditorStyles.boldLabel);
        if (iconCategory == 0 || kind == 2)
        {
            using (new EditorGUI.DisabledScope(page <= 0)) if (GUILayout.Button("이전", GUILayout.Width(65))) page--;
            GUILayout.Label($"{page + 1} / {Mathf.Max(1, (filtered.Count + PageSize - 1) / PageSize)}", GUILayout.Width(70));
            using (new EditorGUI.DisabledScope((page + 1) * PageSize >= filtered.Count)) if (GUILayout.Button("다음", GUILayout.Width(65))) page++;
        }
        EditorGUILayout.EndHorizontal();
        scroll = EditorGUILayout.BeginScrollView(scroll);
        if (iconCategory > 0 && kind != 2) DrawIconGrid(availableWidth);
        else DrawResourceList();
        EditorGUILayout.EndScrollView();
        if (selected != null)
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            EditorGUILayout.ObjectField("선택", selected, typeof(UnityEngine.Object), false);
            if (GUILayout.Button("프로젝트에서 찾기", GUILayout.Width(130))) { Selection.activeObject = selected; EditorGUIUtility.PingObject(selected); }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndVertical();
        DrawHoverDescription(availableWidth);
    }

    private static void DrawHoverDescription(float availableWidth)
    {
        if (string.IsNullOrEmpty(hoveredDescription) || Event.current.type != EventType.Repaint) return;
        if (tooltipStyle == null) tooltipStyle = new GUIStyle(EditorStyles.label) { wordWrap = true, alignment = TextAnchor.UpperLeft, padding = new RectOffset(10, 10, 8, 8) };
        tooltipStyle.fontSize = tooltipSize;
        tooltipStyle.normal.textColor = Color.white;
        float width = Mathf.Min(Mathf.Max(360f, tooltipSize * 22f), Mathf.Max(180f, availableWidth - 20f));
        float height = tooltipStyle.CalcHeight(new GUIContent(hoveredDescription), width);
        Vector2 mouse = GUIUtility.ScreenToGUIPoint(hoveredScreenPosition);
        float x = Mathf.Clamp(mouse.x + 18f, 0f, Mathf.Max(0f, EditorGUIUtility.currentViewWidth - width - 8f));
        float viewHeight = EditorWindow.mouseOverWindow != null ? EditorWindow.mouseOverWindow.position.height : 600f;
        float y = Mathf.Clamp(mouse.y + 18f, 0f, Mathf.Max(0f, viewHeight - height - 8f));
        var rect = new Rect(x, y, width, height);
        Color previousColor = GUI.color;
        GUI.color = Color.white;
        EditorGUI.DrawRect(rect, new Color(0.08f, 0.08f, 0.09f, 1f));
        GUI.Label(rect, hoveredDescription, tooltipStyle);
        GUI.color = previousColor;
    }

    private static void DrawIconGrid(float availableWidth)
    {
        if (centeredLabel == null) centeredLabel = new GUIStyle(EditorStyles.label) { alignment = TextAnchor.UpperCenter, wordWrap = true };
        centeredLabel.fontSize = labelSize;
        float cellWidth = iconSize + 32f;
        int columns = Mathf.Max(1, Mathf.FloorToInt((availableWidth - 36f) / cellWidth));
        foreach (var group in filtered.GroupBy(Group).OrderBy(g => GroupOrder(g.Key)).ThenBy(g => g.Key))
        {
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField(group.Key, EditorStyles.boldLabel);
            var items = group.OrderBy(p => displayNames.TryGetValue(p, out string n) ? n : "").ThenBy(p => p).ToList();
            for (int start = 0; start < items.Count; start += columns)
            {
                EditorGUILayout.BeginHorizontal();
                for (int i = start; i < Mathf.Min(start + columns, items.Count); i++)
                {
                    string path = items[i];
                    var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                    if (texture == null) continue;
                    EditorGUILayout.BeginVertical(GUILayout.Width(cellWidth));
                    if (GUILayout.Button(texture, GUILayout.Width(iconSize), GUILayout.Height(iconSize))) { selected = texture; Selection.activeObject = texture; EditorGUIUtility.PingObject(texture); }
                    string label = displayNames.TryGetValue(path, out string name) ? name : "이름 미연결";
                    if (GUILayoutUtility.GetLastRect().Contains(Event.current.mousePosition))
                    {
                        hoveredDescription = descriptions.TryGetValue(path, out string description) ? description : label + "\n\n효과 정보 미연결";
                        hoveredScreenPosition = GUIUtility.GUIToScreenPoint(Event.current.mousePosition);
                    }
                    float labelWidth = cellWidth - 8f;
                    float labelHeight = Mathf.Max(labelSize * 2.5f, centeredLabel.CalcHeight(new GUIContent(label), labelWidth));
                    GUILayout.Label(label, centeredLabel, GUILayout.Width(labelWidth), GUILayout.Height(labelHeight));
                    EditorGUILayout.EndVertical();
                }
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
            }
        }
    }

    private static void DrawResourceList()
    {
        int end = Mathf.Min(filtered.Count, (page + 1) * PageSize);
        for (int i = page * PageSize; i < end; i++)
        {
            string path = filtered[i];
            UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (asset == null) continue;
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            Texture preview = AssetPreview.GetAssetPreview(asset) ?? AssetPreview.GetMiniThumbnail(asset);
            if (GUILayout.Button(preview, GUILayout.Width(58), GUILayout.Height(58))) { selected = asset; Selection.activeObject = asset; }
            EditorGUILayout.BeginVertical();
            string label = displayNames.TryGetValue(path, out string name) ? name : Path.GetFileName(path);
            if (GUILayout.Button(label, EditorStyles.linkLabel)) { selected = asset; Selection.activeObject = asset; EditorGUIUtility.PingObject(asset); }
            EditorGUILayout.LabelField(path, EditorStyles.miniLabel);
            var clip = asset as AudioClip;
            if (clip != null)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"{clip.length:F2}초 · {clip.frequency} Hz", GUILayout.Width(150));
                using (new EditorGUI.DisabledScope(play == null)) if (GUILayout.Button("재생", GUILayout.Width(60))) { StopAudio(); play.Invoke(null, new object[] { clip, 0, false }); }
                if (GUILayout.Button("정지", GUILayout.Width(60))) StopAudio();
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndVertical(); EditorGUILayout.EndHorizontal();
        }
    }
}
