#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TheLastArk.Battle;
using UnityEngine;

namespace TheLastArk.UI
{
    /// <summary>
    /// 사운드 테스트룸 (F9). 좌측 목록 + 우측 후보 비교/피드백 2단 패널.
    /// 후보는 Resources/SoundCandidates/&lt;소리 이름&gt;/ 에 넣습니다.
    /// 피드백은 Assets/Resources/SoundCandidates/_feedback.md (및 _feedback.json)에 자동 저장됩니다.
    /// </summary>
    public sealed class SoundTestRoom : MonoBehaviour
    {
        private const KeyCode ToggleKey = KeyCode.F9;
        private const string CandidateFolder = "SoundCandidates/";
        private const string FeedbackJsonFile = "_feedback.json";
        private const string FeedbackMarkdownFile = "_feedback.md";
        private const string SearchControlName = "SoundTestRoomSearch";
        private const string NoteControlName = "SoundTestRoomNote";
        private const string BgmFolder = "Sound/BGM/";
        private const string BgmCategory = "BGM";
        private const float BgmLoopCheckSeconds = 8f;
        private const float TestAmount = 5f;
        private const float LethalAmount = 999999f;
        private const string OriginalPrefix = "원래_";
        private static readonly string[] AudioExtensions = { ".wav", ".mp3", ".ogg" };

        private static readonly string[] VerdictValues = { "미정", "합격", "재생성", "기존유지", "보류" };
        private static readonly string[] QuickTags =
        {
            "장난감같음", "타격감부족", "너무길음", "너무짧음", "너무날카로움",
            "먹먹함", "기차톤안맞음", "더묵직하게", "더가볍게", "레이어링필요", "완전다른방향"
        };

        private static readonly Color PanelColor = new Color(0.06f, 0.08f, 0.10f, 0.98f);
        private static readonly Color SubPanelColor = new Color(0.09f, 0.12f, 0.15f, 1f);
        private static readonly Color SelectedRowColor = new Color(0.18f, 0.30f, 0.42f, 1f);
        private static readonly Color ActiveTagColor = new Color(0.24f, 0.40f, 0.28f, 1f);
        private static readonly Color WarnTagColor = new Color(0.45f, 0.24f, 0.18f, 1f);
        private static readonly Color DividerColor = new Color(0.22f, 0.27f, 0.33f, 1f);

        private enum FilterTab
        {
            All,
            Battle,
            World,
            Ui,
            Bgm,
            HasCandidates,
            NeedsRegen,
            Muted
        }

        [Serializable]
        private sealed class CandidateRating
        {
            public string candidateName;
            public int rating; // 1 = 좋아요, -1 = 별로
        }

        [Serializable]
        private sealed class SoundFeedbackItem
        {
            public string key;
            public string verdict = "미정";
            public string note = "";
            public List<CandidateRating> ratings = new List<CandidateRating>();
        }

        [Serializable]
        private sealed class FeedbackStore
        {
            public string updatedAt = "";
            public List<SoundFeedbackItem> items = new List<SoundFeedbackItem>();
        }

        private sealed class Entry
        {
            public string Label;
            public string Where;
            public string Path;
            public string Category;
            public Action Situation;
            public string SituationLabel;
            public AudioClip[] Candidates;
            public string AppliedBgmCandidateName;

            public bool IsBgm => Category == BgmCategory;
            public string Key => Path.Substring(Path.LastIndexOf('/') + 1);
        }

        private static SoundTestRoom instance;
        private readonly List<Entry> entries = new List<Entry>();
        private readonly List<Entry> filtered = new List<Entry>();
        private readonly Dictionary<string, SoundFeedbackItem> feedbackByKey = new Dictionary<string, SoundFeedbackItem>();

        private bool open;
        private FilterTab currentFilter = FilterTab.All;
        private string searchQuery = "";
        private int selectedIndex;
        private Vector2 listScroll;
        private Vector2 detailScroll;
        private string message = "";
        private bool feedbackDirty;
        private float lastEditTime;
        private float previewPitch = 1f;
        private Coroutine sequenceRoutine;

        private GUIStyle labelStyle, smallStyle, mutedSmallStyle, buttonStyle, headerStyle, subHeaderStyle;
        private GUIStyle rowButtonStyle, selectedRowButtonStyle, goodButtonStyle, warnButtonStyle, searchStyle, noteStyle;
        private Texture2D selectedBgTex, subPanelBgTex, activeTagTex, warnTagTex, dividerTex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (instance != null) return;
            var root = new GameObject("Sound Test Room");
            DontDestroyOnLoad(root);
            instance = root.AddComponent<SoundTestRoom>();
        }

        private void Awake()
        {
            string battle = BattleSound.ResourceFolder;
            // 전투 · 주사위 & 공격
            Add("주사위 굴림", "전투: 굴림·리롤", battle + "dice_roll", "전투", null, null);
            Add("주사위 집기", "전투: 주사위 드래그 시작", battle + "dice_pick", "전투", null, null);
            Add("주사위 투입", "전투: 스킬에 주사위 넣기", battle + "dice_place", "전투", null, null);
            Add("충전 완료", "전투: 충전 다 참 → 자동 발동", battle + "complete", "전투", null, null);
            Add("휘두름 약", "물리 공격 계수 1.0 미만", battle + "swing_light", "전투", () => Swing("swing_light"), "적 1명 공격");
            Add("휘두름 중", "물리 공격 계수 1.0~1.8", battle + "swing_medium", "전투", () => Swing("swing_medium"), "적 1명 공격");
            Add("휘두름 강", "물리 공격 계수 1.8 이상", battle + "swing_heavy", "전투", () => Swing("swing_heavy"), "적 1명 공격");
            Add("마법 시전", "단일 마법 공격 시전", battle + "magic_cast", "전투", () => Swing("magic_cast"), "적 1명 마법");
            Add("폭발·광역", "광역 마법·폭발 스킬", battle + "explosion", "전투", () => Swing("explosion"), "적 1명 폭발");
            Add("피격", "체력 직접 피해", battle + "hit", "전투", () => HitEnemy(TestAmount), "적 1명 피해 5");
            Add("보호막 방어", "보호막으로 피해 흡수(유지)", battle + "shield_block", "전투", null, null);
            Add("보호막 파괴", "보호막이 전부 깨짐", battle + "shield_break", "전투", null, null);
            Add("보호막 획득", "보호막 얻음", battle + "shield", "전투", () => { var a = FirstAlly(); a?.GainShield(TestAmount, a); }, "아군 보호막 5");
            Add("회복", "체력 회복", battle + "heal", "전투", () => { var a = FirstAlly(); a?.ReceiveHeal(TestAmount, a); }, "아군 회복 5 (만피면 무음)");
            Add("버프 적용", "힘·보호·집중·회피 등 이로운 상태", battle + "buff_apply", "전투", null, null);
            Add("디버프 적용", "출혈·독·기절·취약 등 해로운 상태", battle + "debuff_apply", "전투", null, null);
            Add("정신 피해", "아군 정신력 감소", battle + "mental_damage", "전투", () => FirstAlly()?.TakeMentalDamage(TestAmount), "아군 정신 피해 5");
            Add("패닉 발생", "정신 붕괴 연출", PanicImpactAudio.ClipPath, "전투", Panic, "아군 패닉(환각)");
            Add("특수 카드·모듈", "갬블/리미트/클러스터/아르카나/죄악 확정", battle + "card_use", "전투", null, null);
            Add("플레이어 턴 시작", "전투: 내 턴 시작", battle + "turn_player", "전투", null, null);
            Add("적 턴 시작", "전투: 턴 종료 후", battle + "turn_enemy", "전투", null, null);
            Add("적 쓰러짐", "적 체력 0", battle + "enemy_die", "전투", () => HitEnemy(LethalAmount), "적 1명 처치");
            Add("아군 쓰러짐", "아군 체력 0", battle + "ally_down", "전투", KillAlly, "아군 1명 쓰러뜨림 (주의)");
            Add("전투 승리", "전투 승리 결과창", SfxPlayer.BattleVictory, "전투", null, null);
            Add("전투 패배", "전투 패배 결과창", SfxPlayer.BattleDefeat, "전투", null, null);

            // 탐험 · 마을 · 정비
            Add("지도 이동", "탐험: 다음 노드로 열차 이동", SfxPlayer.MapMove, "탐험", null, null);
            Add("상점 구매", "상점·대장간 구매 / 유료 갱신", SfxPlayer.ShopBuy, "탐험", null, null);
            Add("보상 획득", "전투 카드 보상 수령", SfxPlayer.RewardGain, "탐험", null, null);
            Add("대장간 합성", "장비 합성 완료", SfxPlayer.ForgeCraft, "탐험", null, null);
            Add("열차 정비", "차량 건설·강화·파츠·내구도 수리", SfxPlayer.TrainRepair, "탐험", null, null);
            Add("장비 장착", "캐릭터 장비 장착·해제", SfxPlayer.EquipItem, "탐험", null, null);

            // 공통 UI
            Add("UI 클릭", "모든 버튼·토글", SfxPlayer.UiClick, "UI", null, null);
            Add("UI 오류·불가", "골드 부족·합성/장착 실패", SfxPlayer.UiError, "UI", null, null);
            Add("화면 전환", "페이드(씬 이동·화면 바뀜)", SfxPlayer.Transition, "UI", () => SceneFader.Transition(null), "제자리 페이드");

            // 배경음: 파일 이름은 BgmPlayer의 장면별 곡 이름과 같아야 합니다.
            Add("메인 메뉴", "메인 메뉴 화면", BgmFolder + "03_Last_Departure", BgmCategory, null, null);
            Add("탐험", "지도·이벤트 화면", BgmFolder + "01_Rails_In_Fog", BgmCategory, null, null);
            Add("일반 전투", "일반 전투 화면", BgmFolder + "02_Iron_Pulse", BgmCategory, null, null);
            Add("마을", "마을 화면", BgmFolder + "04_Carriage_Lights", BgmCategory, null, null);
            Add("보스 전투", "보스 전투 화면", BgmFolder + "05_The_Last_Grade", BgmCategory, null, null);

            LoadFeedback();
            RebuildFilter();
        }

        private void Add(string text, string where, string path, string category, Action situation, string situationLabel)
        {
            var entry = new Entry
            {
                Label = text,
                Where = where,
                Path = path,
                Category = category,
                Situation = situation,
                SituationLabel = situationLabel
            };
            ReloadEntryCandidates(entry);
            entries.Add(entry);
        }

        private static void ReloadEntryCandidates(Entry entry)
        {
            entry.Candidates = Resources.LoadAll<AudioClip>(CandidateFolder + entry.Key);
            Array.Sort(entry.Candidates, (a, b) => string.CompareOrdinal(a.name, b.name));
            RefreshAppliedBgmCandidate(entry);
        }

        private static void RefreshAppliedBgmCandidate(Entry entry)
        {
            entry.AppliedBgmCandidateName = null;
            if (!entry.IsBgm || entry.Candidates == null || entry.Candidates.Length == 0) return;
#if UNITY_EDITOR
            AudioClip baseClip = Resources.Load<AudioClip>(entry.Path);
            if (baseClip == null) return;
            string currentPath = UnityEditor.AssetDatabase.GetAssetPath(baseClip);
            if (string.IsNullOrEmpty(currentPath) || !File.Exists(currentPath)) return;
            for (int i = 0; i < entry.Candidates.Length; i++)
            {
                AudioClip cand = entry.Candidates[i];
                if (cand == null) continue;
                string candPath = UnityEditor.AssetDatabase.GetAssetPath(cand);
                if (!string.IsNullOrEmpty(candPath) && File.Exists(candPath) && SameFile(currentPath, candPath))
                {
                    entry.AppliedBgmCandidateName = cand.name;
                    return;
                }
            }
#endif
        }

        private void ReloadAllCandidates()
        {
            SaveFeedbackIfDirty();
            foreach (Entry entry in entries) ReloadEntryCandidates(entry);
            BgmPlayer.ReloadTracks();
            LoadFeedback();
            RebuildFilter();
            message = "후보 목록·BGM·피드백을 다시 불러왔습니다.";
        }

        private SoundFeedbackItem GetFeedback(string key)
        {
            if (!feedbackByKey.TryGetValue(key, out SoundFeedbackItem item))
            {
                item = new SoundFeedbackItem { key = key, verdict = "미정", note = "" };
                feedbackByKey[key] = item;
            }
            if (item.ratings == null) item.ratings = new List<CandidateRating>();
            if (string.IsNullOrEmpty(item.verdict)) item.verdict = "미정";
            if (item.note == null) item.note = "";
            return item;
        }

        private int GetCandidateRating(SoundFeedbackItem fb, string candidateName)
        {
            for (int i = 0; i < fb.ratings.Count; i++)
                if (fb.ratings[i].candidateName == candidateName) return fb.ratings[i].rating;
            return 0;
        }

        private void ToggleCandidateRating(SoundFeedbackItem fb, string candidateName, int value)
        {
            for (int i = 0; i < fb.ratings.Count; i++)
            {
                if (fb.ratings[i].candidateName != candidateName) continue;
                if (fb.ratings[i].rating == value) fb.ratings.RemoveAt(i);
                else fb.ratings[i].rating = value;
                MarkFeedbackDirty();
                return;
            }
            fb.ratings.Add(new CandidateRating { candidateName = candidateName, rating = value });
            MarkFeedbackDirty();
        }

        private void MarkFeedbackDirty()
        {
            feedbackDirty = true;
            lastEditTime = Time.unscaledTime;
        }

        private void RebuildFilter()
        {
            Entry previous = GetSelectedEntry();
            filtered.Clear();
            string q = string.IsNullOrWhiteSpace(searchQuery) ? null : searchQuery.Trim();

            foreach (Entry entry in entries)
            {
                if (!MatchesFilter(entry, currentFilter)) continue;

                if (q != null
                    && entry.Label.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0
                    && entry.Key.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0
                    && entry.Where.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                filtered.Add(entry);
            }

            if (filtered.Count == 0)
            {
                selectedIndex = -1;
            }
            else if (previous != null)
            {
                int idx = filtered.IndexOf(previous);
                selectedIndex = idx >= 0 ? idx : Mathf.Clamp(selectedIndex, 0, filtered.Count - 1);
            }
            else
            {
                selectedIndex = Mathf.Clamp(selectedIndex, 0, filtered.Count - 1);
            }
        }

        private bool MatchesFilter(Entry entry, FilterTab tab)
        {
            return tab switch
            {
                FilterTab.Battle => entry.Category == "전투",
                FilterTab.World => entry.Category == "탐험",
                FilterTab.Ui => entry.Category == "UI",
                FilterTab.Bgm => entry.IsBgm,
                FilterTab.HasCandidates => entry.Candidates != null && entry.Candidates.Length > 0,
                FilterTab.NeedsRegen => GetFeedback(entry.Key).verdict == "재생성",
                FilterTab.Muted => SoundLibrary.IsMuted(entry.Path),
                _ => true
            };
        }

        private Entry GetSelectedEntry()
        {
            if (selectedIndex < 0 || selectedIndex >= filtered.Count) return null;
            return filtered[selectedIndex];
        }

        private void Update()
        {
            if (Input.GetKeyDown(ToggleKey))
            {
                open = !open;
                if (!open)
                {
                    SaveFeedbackIfDirty();
                    BgmPlayer.StopPreview();
                }
            }

            if (feedbackDirty && Time.unscaledTime - lastEditTime >= 1.2f)
                SaveFeedbackIfDirty();
        }

        private void OnGUI()
        {
            if (!open) return;
            EnsureStyles();
            HandleShortcuts();

            GUI.depth = -1000;
            float width = Mathf.Min(1140f, Screen.width - 28f);
            float height = Mathf.Min(800f, Screen.height - 28f);
            Rect area = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            GUI.DrawTexture(area, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, PanelColor, 0f, 0f);

            GUILayout.BeginArea(new Rect(area.x + 14f, area.y + 10f, area.width - 28f, area.height - 20f));
            DrawTopBar();
            DrawDivider();

            GUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));
            DrawLeftList(Mathf.Clamp(width * 0.31f, 270f, 345f));
            GUILayout.Space(10f);
            DrawRightDetail();
            GUILayout.EndHorizontal();

            DrawDivider();
            DrawBottomBar();
            GUILayout.EndArea();
        }

        private bool IsTextInputFocused()
        {
            string focused = GUI.GetNameOfFocusedControl();
            return focused == SearchControlName || focused == NoteControlName;
        }

        private void HandleShortcuts()
        {
            Event e = Event.current;
            if (e == null || e.type != EventType.KeyDown) return;
            if (IsTextInputFocused())
            {
                if (e.keyCode == KeyCode.Escape)
                {
                    GUI.FocusControl(null);
                    SaveFeedbackIfDirty();
                    e.Use();
                }
                return;
            }

            if (e.keyCode == KeyCode.UpArrow && filtered.Count > 0)
            {
                SaveFeedbackIfDirty();
                selectedIndex = (selectedIndex - 1 + filtered.Count) % filtered.Count;
                e.Use();
                return;
            }
            if (e.keyCode == KeyCode.DownArrow && filtered.Count > 0)
            {
                SaveFeedbackIfDirty();
                selectedIndex = (selectedIndex + 1) % filtered.Count;
                e.Use();
                return;
            }

            Entry entry = GetSelectedEntry();
            if (entry == null) return;

            if (e.keyCode == KeyCode.Alpha0 || e.keyCode == KeyCode.Space)
            {
                PlayEntryCurrentOrBase(entry);
                e.Use();
                return;
            }

            if (e.keyCode >= KeyCode.Alpha1 && e.keyCode <= KeyCode.Alpha9)
            {
                int idx = e.keyCode - KeyCode.Alpha1;
                if (entry.Candidates != null && idx < entry.Candidates.Length)
                {
                    PlayPreview(entry, entry.Candidates[idx]);
                    message = $"[단축키 {idx + 1}] {entry.Candidates[idx].name} 재생";
                    e.Use();
                }
            }
        }

        private void DrawTopBar()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("사운드 테스트룸  [F9 닫기]", headerStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label("↑↓ 이동 · Space 현재음 · 1~9 후보 · Esc 입력해제", mutedSmallStyle);
            GUILayout.Space(8f);
            if (GUILayout.Button("피드백 저장", feedbackDirty ? goodButtonStyle : buttonStyle, GUILayout.Width(92f)))
            {
                SaveFeedbackNow();
                message = "피드백 저장 완료: Assets/Resources/SoundCandidates/_feedback.md";
            }
            if (GUILayout.Button("새로고침", buttonStyle, GUILayout.Width(76f))) ReloadAllCandidates();
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            GUILayout.BeginHorizontal();
            DrawFilterButton("전체", FilterTab.All, entries.Count);
            DrawFilterButton("전투", FilterTab.Battle, CountByFilter(FilterTab.Battle));
            DrawFilterButton("탐험", FilterTab.World, CountByFilter(FilterTab.World));
            DrawFilterButton("UI", FilterTab.Ui, CountByFilter(FilterTab.Ui));
            DrawFilterButton("BGM", FilterTab.Bgm, CountByFilter(FilterTab.Bgm));
            DrawFilterButton("후보", FilterTab.HasCandidates, CountByFilter(FilterTab.HasCandidates));
            DrawFilterButton("재생성", FilterTab.NeedsRegen, CountByFilter(FilterTab.NeedsRegen));
            DrawFilterButton("꺼짐", FilterTab.Muted, CountByFilter(FilterTab.Muted));

            GUILayout.Space(10f);
            GUILayout.Label("검색:", smallStyle, GUILayout.Width(36f));
            GUI.SetNextControlName(SearchControlName);
            string nextSearch = GUILayout.TextField(searchQuery, searchStyle, GUILayout.Width(140f));
            if (nextSearch != searchQuery)
            {
                searchQuery = nextSearch;
                RebuildFilter();
            }
            if (!string.IsNullOrEmpty(searchQuery) && GUILayout.Button("×", buttonStyle, GUILayout.Width(24f)))
            {
                searchQuery = "";
                GUI.FocusControl(null);
                RebuildFilter();
            }
            GUILayout.FlexibleSpace();
            GUILayout.Label(BattleManager.Active != null ? "● 전투 중" : "○ 전투 밖", smallStyle);
            GUILayout.EndHorizontal();
        }

        private void DrawFilterButton(string title, FilterTab tab, int count)
        {
            bool active = currentFilter == tab;
            string text = $"{title}({count})";
            GUIStyle style = active ? selectedRowButtonStyle : buttonStyle;
            if (GUILayout.Button(text, style, GUILayout.Height(25f)))
            {
                if (currentFilter != tab)
                {
                    currentFilter = tab;
                    RebuildFilter();
                }
            }
        }

        private int CountByFilter(FilterTab tab)
        {
            int count = 0;
            foreach (Entry e in entries)
                if (MatchesFilter(e, tab)) count++;
            return count;
        }

        private void DrawLeftList(float listWidth)
        {
            GUILayout.BeginVertical(GUILayout.Width(listWidth), GUILayout.ExpandHeight(true));
            listScroll = GUILayout.BeginScrollView(listScroll);
            if (filtered.Count == 0)
            {
                GUILayout.Label("조건에 맞는 사운드가 없습니다.", mutedSmallStyle);
            }
            else
            {
                for (int i = 0; i < filtered.Count; i++)
                {
                    Entry entry = filtered[i];
                    bool isSelected = i == selectedIndex;
                    bool muted = SoundLibrary.IsMuted(entry.Path);
                    SoundFeedbackItem fb = GetFeedback(entry.Key);
                    int candCount = entry.Candidates != null ? entry.Candidates.Length : 0;

                    string prefix = muted ? "[끔] "
                        : fb.verdict == "합격" ? "[합] "
                        : fb.verdict == "재생성" ? "[재] "
                        : fb.verdict == "기존유지" ? "[유] "
                        : fb.verdict == "보류" ? "[보] "
                        : "• ";
                    string noteMark = !string.IsNullOrWhiteSpace(fb.note) ? " *" : "";
                    string suffix = candCount > 0 ? $" ({candCount})" : "";
                    string rowText = $"{prefix}{entry.Label} [{entry.Key}]{suffix}{noteMark}";

                    GUIStyle style = isSelected ? selectedRowButtonStyle : rowButtonStyle;
                    Color prevColor = GUI.contentColor;
                    if (muted) GUI.contentColor = new Color(0.65f, 0.55f, 0.55f, 1f);
                    else if (fb.verdict == "합격") GUI.contentColor = new Color(0.62f, 0.95f, 0.70f, 1f);
                    else if (fb.verdict == "재생성") GUI.contentColor = new Color(1.0f, 0.78f, 0.50f, 1f);

                    if (GUILayout.Button(rowText, style, GUILayout.Height(27f)))
                    {
                        SaveFeedbackIfDirty();
                        selectedIndex = i;
                        GUI.FocusControl(null);
                    }
                    GUI.contentColor = prevColor;
                }
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        private void DrawRightDetail()
        {
            GUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            Entry entry = GetSelectedEntry();
            if (entry == null)
            {
                GUILayout.Label("왼쪽 목록에서 사운드를 선택하세요.", smallStyle);
                GUILayout.EndVertical();
                return;
            }

            AudioClip baseClip = Resources.Load<AudioClip>(entry.Path);
            AudioClip chosen = SoundLibrary.GetOverride(entry.Path);
            bool muted = SoundLibrary.IsMuted(entry.Path);
            SoundFeedbackItem fb = GetFeedback(entry.Key);
            string stateText;
            if (muted) stateText = "꺼짐";
            else if (entry.IsBgm)
            {
                stateText = !string.IsNullOrEmpty(entry.AppliedBgmCandidateName)
                    ? $"적용됨: {entry.AppliedBgmCandidateName} ({(baseClip != null ? baseClip.length : 0f):0.00}s)"
                    : baseClip != null ? $"기본 ({baseClip.length:0.00}s)" : "없음";
            }
            else
            {
                stateText = chosen != null ? $"임시/적용: {chosen.name}" : baseClip != null ? $"기본 ({baseClip.length:0.00}s)" : "없음";
            }

            GUILayout.Label($"{entry.Label}   ({entry.Key})", subHeaderStyle);
            GUILayout.Label($"사용처: {entry.Where}   |   현재: {stateText}", mutedSmallStyle);
            GUILayout.Space(5f);

            GUILayout.BeginHorizontal();
            GUI.enabled = baseClip != null;
            if (GUILayout.Button("▶ 기본 파일", buttonStyle, GUILayout.Width(96f), GUILayout.Height(26f)))
                PlayPreview(entry, baseClip);
            GUI.enabled = true;

            if (entry.IsBgm)
            {
                if (GUILayout.Button("■ 미리듣기 끝", buttonStyle, GUILayout.Width(110f), GUILayout.Height(26f)))
                    BgmPlayer.StopPreview();
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                DrawBgmTransport();
            }
            else
            {
                if (GUILayout.Button("▶ 현재 소리", buttonStyle, GUILayout.Width(96f), GUILayout.Height(26f)))
                    PlayEntryCurrentOrBase(entry);

                GUI.enabled = entry.Situation != null && BattleManager.Active != null;
                if (GUILayout.Button(entry.SituationLabel ?? "상황 없음", buttonStyle, GUILayout.Height(26f)))
                    RunSituation(entry);
                GUI.enabled = true;

                if (chosen != null && GUILayout.Button("기본 복원", buttonStyle, GUILayout.Width(80f), GUILayout.Height(26f)))
                {
                    SoundLibrary.SetOverride(entry.Path, null);
                    message = $"{entry.Label}: 기본 파일로 복원했습니다.";
                }

                if (GUILayout.Button(muted ? "소리 켜기" : "소리 끄기", buttonStyle, GUILayout.Width(80f), GUILayout.Height(26f)))
                {
                    SoundLibrary.SetMuted(entry.Path, !muted);
                    if (currentFilter == FilterTab.Muted) RebuildFilter();
                }
                GUILayout.EndHorizontal();

                GUILayout.Space(4f);
                GUILayout.BeginHorizontal();
                GUILayout.Label($"미리듣기 피치: {previewPitch:0.00}x", mutedSmallStyle, GUILayout.Width(122f));
                previewPitch = GUILayout.HorizontalSlider(previewPitch, 0.65f, 1.35f, GUILayout.Width(130f));
                if (GUILayout.Button("0.75x", Mathf.Abs(previewPitch - 0.75f) < 0.02f ? selectedRowButtonStyle : buttonStyle, GUILayout.Width(48f), GUILayout.Height(22f))) previewPitch = 0.75f;
                if (GUILayout.Button("0.85x", Mathf.Abs(previewPitch - 0.85f) < 0.02f ? selectedRowButtonStyle : buttonStyle, GUILayout.Width(48f), GUILayout.Height(22f))) previewPitch = 0.85f;
                if (GUILayout.Button("1.00x", Mathf.Abs(previewPitch - 1.00f) < 0.02f ? selectedRowButtonStyle : buttonStyle, GUILayout.Width(48f), GUILayout.Height(22f))) previewPitch = 1.00f;
                if (GUILayout.Button("1.15x", Mathf.Abs(previewPitch - 1.15f) < 0.02f ? selectedRowButtonStyle : buttonStyle, GUILayout.Width(48f), GUILayout.Height(22f))) previewPitch = 1.15f;
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(8f);
            int count = entry.Candidates != null ? entry.Candidates.Length : 0;
            GUILayout.Label(entry.IsBgm
                ? $"후보 목록 ({count}개) — ▶=반복 재생 / '확정'=게임에 쓰는 곡으로 교체 / 좋음·별로=후보 평가"
                : $"후보 목록 ({count}개) — '시험'=임시 교체 / '확정'=실제 파일 교체 / 좋음·별로=후보 평가", mutedSmallStyle);
            GUILayout.Space(3f);

            detailScroll = GUILayout.BeginScrollView(detailScroll, GUILayout.ExpandHeight(true));
            if (count == 0)
            {
                GUILayout.Label($"Assets/Resources/SoundCandidates/{entry.Key}/ 폴더에 후보 wav/mp3를 넣으세요.", mutedSmallStyle);
            }
            else
            {
                for (int i = 0; i < count; i++)
                {
                    AudioClip candidate = entry.Candidates[i];
                    bool isAppliedBgm = entry.IsBgm && string.Equals(candidate.name, entry.AppliedBgmCandidateName, StringComparison.Ordinal);
                    bool isPlayingBgm = entry.IsBgm && candidate == BgmPlayer.PlayingClip;
                    bool isChosen = entry.IsBgm ? (isAppliedBgm || isPlayingBgm) : candidate == chosen;
                    int rating = GetCandidateRating(fb, candidate.name);

                    GUILayout.BeginHorizontal(isChosen ? selectedRowButtonStyle : GUIStyle.none);

                    string keyHint = i < 9 ? $"[{i + 1}] " : "    ";
                    string mark = entry.IsBgm
                        ? (isAppliedBgm ? "★ " : isPlayingBgm ? "♪ " : "○ ")
                        : (isChosen ? "★ " : "○ ");
                    string appliedTag = isAppliedBgm ? " [적용됨]" : "";
                    GUILayout.Label($"{keyHint}{mark}{candidate.name}{appliedTag} ({candidate.length:0.00}s)", smallStyle, GUILayout.ExpandWidth(true));

                    if (GUILayout.Button("▶", buttonStyle, GUILayout.Width(34f), GUILayout.Height(25f)))
                        PlayPreview(entry, candidate);

                    if (GUILayout.Button("좋음", rating == 1 ? goodButtonStyle : buttonStyle, GUILayout.Width(44f), GUILayout.Height(25f)))
                        ToggleCandidateRating(fb, candidate.name, 1);

                    if (GUILayout.Button("별로", rating == -1 ? warnButtonStyle : buttonStyle, GUILayout.Width(44f), GUILayout.Height(25f)))
                        ToggleCandidateRating(fb, candidate.name, -1);

                    GUI.enabled = !isChosen;
                    if (!entry.IsBgm && GUILayout.Button("시험", buttonStyle, GUILayout.Width(54f), GUILayout.Height(25f)))
                        PreviewOverride(entry, candidate);
                    GUI.enabled = !isAppliedBgm;

                    if (GUILayout.Button(isAppliedBgm ? "적용됨" : "확정", isAppliedBgm ? goodButtonStyle : buttonStyle, GUILayout.Width(54f), GUILayout.Height(25f)))
                        ApplyPermanent(entry, candidate);
                    GUI.enabled = true;

                    GUILayout.EndHorizontal();
                    GUILayout.Space(2f);
                }
            }
            GUILayout.EndScrollView();

            DrawDivider();
            DrawFeedbackPanel(entry, fb);
            GUILayout.EndVertical();
        }

        private void DrawFeedbackPanel(Entry entry, SoundFeedbackItem fb)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("판정:", smallStyle, GUILayout.Width(38f));
            foreach (string v in VerdictValues)
            {
                bool active = fb.verdict == v;
                GUIStyle style = !active ? buttonStyle
                    : v == "합격" ? goodButtonStyle
                    : v == "재생성" ? warnButtonStyle
                    : selectedRowButtonStyle;

                if (GUILayout.Button(v, style, GUILayout.Height(24f)))
                {
                    fb.verdict = v;
                    MarkFeedbackDirty();
                    if (currentFilter == FilterTab.NeedsRegen) RebuildFilter();
                }
            }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("요약 복사", buttonStyle, GUILayout.Width(76f), GUILayout.Height(24f)))
            {
                SaveFeedbackIfDirty();
                GUIUtility.systemCopyBuffer = BuildFeedbackMarkdown();
                message = "전체 피드백 요약을 클립보드에 복사했습니다. (파일에도 자동 저장됨)";
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            DrawQuickTagRows(fb);

            GUILayout.Space(4f);
            GUILayout.Label("피드백 메모 (자동 저장 → _feedback.md):", mutedSmallStyle);
            GUI.SetNextControlName(NoteControlName);
            string nextNote = GUILayout.TextArea(fb.note, noteStyle, GUILayout.Height(58f));
            if (nextNote != fb.note)
            {
                fb.note = nextNote;
                MarkFeedbackDirty();
            }
        }

        private void DrawQuickTagRows(SoundFeedbackItem fb)
        {
            const int perRow = 6;
            for (int start = 0; start < QuickTags.Length; start += perRow)
            {
                GUILayout.BeginHorizontal();
                int end = Mathf.Min(start + perRow, QuickTags.Length);
                for (int i = start; i < end; i++)
                {
                    string tag = QuickTags[i];
                    if (GUILayout.Button("+" + tag, buttonStyle, GUILayout.Height(22f)))
                    {
                        fb.note = string.IsNullOrWhiteSpace(fb.note)
                            ? tag
                            : fb.note.TrimEnd() + ", " + tag;
                        if (fb.verdict == "미정") fb.verdict = "재생성";
                        MarkFeedbackDirty();
                    }
                }
                GUILayout.EndHorizontal();
            }
        }

        private void DrawBottomBar()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("묶음:", smallStyle, GUILayout.Width(38f));
            if (GUILayout.Button("▶ 굴림→투입×3→완료", buttonStyle, GUILayout.Width(150f), GUILayout.Height(25f)))
                StartSequence(PlayDiceBundle());
            if (GUILayout.Button("▶ 스윙(중)→피격", buttonStyle, GUILayout.Width(120f), GUILayout.Height(25f)))
                StartSequence(PlayAttackBundle());

            GUILayout.Space(12f);
            string[] tracks = BgmPlayer.TrackNames;
            if (tracks.Length > 0)
            {
                int idx = BgmPlayer.CurrentIndex;
                GUILayout.Label("BGM:", smallStyle, GUILayout.Width(36f));
                if (GUILayout.Button(BgmPlayer.AutoSwitch ? "자동" : "수동", BgmPlayer.AutoSwitch ? goodButtonStyle : buttonStyle, GUILayout.Width(42f), GUILayout.Height(25f)))
                    BgmPlayer.AutoSwitch = !BgmPlayer.AutoSwitch;
                if (GUILayout.Button("◀", buttonStyle, GUILayout.Width(26f), GUILayout.Height(25f)))
                    BgmPlayer.Select((idx - 1 + tracks.Length) % tracks.Length);
                GUILayout.Label(tracks[idx], smallStyle, GUILayout.Width(130f));
                if (GUILayout.Button("▶", buttonStyle, GUILayout.Width(26f), GUILayout.Height(25f)))
                    BgmPlayer.Select((idx + 1) % tracks.Length);
            }
            else
            {
                GUILayout.Label("BGM 없음 (Resources/Sound/BGM/)", mutedSmallStyle);
            }

            GUILayout.FlexibleSpace();
            GUILayout.Label(feedbackDirty ? "● 저장 대기..." : "● 자동 저장됨", mutedSmallStyle);
            GUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(message))
            {
                GUILayout.Space(3f);
                GUILayout.Label(message, smallStyle);
            }
        }

        private static string GetFeedbackDir()
        {
            return Path.Combine(Application.dataPath, "Resources", "SoundCandidates");
        }

        private void LoadFeedback()
        {
            feedbackByKey.Clear();
#if UNITY_EDITOR
            string jsonPath = Path.Combine(GetFeedbackDir(), FeedbackJsonFile);
            if (!File.Exists(jsonPath)) return;
            try
            {
                string raw = File.ReadAllText(jsonPath, Encoding.UTF8);
                FeedbackStore store = JsonUtility.FromJson<FeedbackStore>(raw);
                if (store?.items == null) return;
                foreach (SoundFeedbackItem item in store.items)
                {
                    if (item == null || string.IsNullOrEmpty(item.key)) continue;
                    feedbackByKey[item.key] = item;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SoundTestRoom] 피드백 불러오기 실패: {e.Message}");
            }
#endif
        }

        private void SaveFeedbackIfDirty()
        {
            if (!feedbackDirty) return;
            SaveFeedbackNow();
        }

        private void SaveFeedbackNow()
        {
            feedbackDirty = false;
#if UNITY_EDITOR
            try
            {
                string dir = GetFeedbackDir();
                Directory.CreateDirectory(dir);

                var store = new FeedbackStore
                {
                    updatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    items = new List<SoundFeedbackItem>()
                };
                foreach (Entry entry in entries)
                {
                    if (feedbackByKey.TryGetValue(entry.Key, out SoundFeedbackItem item))
                        store.items.Add(item);
                }

                string json = JsonUtility.ToJson(store, true);
                File.WriteAllText(Path.Combine(dir, FeedbackJsonFile), json, Encoding.UTF8);
                File.WriteAllText(Path.Combine(dir, FeedbackMarkdownFile), BuildFeedbackMarkdown(), Encoding.UTF8);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SoundTestRoom] 피드백 저장 실패: {e.Message}");
            }
#endif
        }

        private string BuildFeedbackMarkdown()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# TheLastArk 사운드 피드백 기록");
            sb.AppendLine();
            sb.AppendLine($"마지막 저장: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine();
            sb.AppendLine("| 키 | 이름 | 판정 | 좋음 후보 | 별로 후보 | 메모 |");
            sb.AppendLine("|---|---|---|---|---|---|");

            foreach (Entry entry in entries)
            {
                SoundFeedbackItem fb = GetFeedback(entry.Key);
                bool hasRatings = fb.ratings != null && fb.ratings.Count > 0;
                bool hasNote = !string.IsNullOrWhiteSpace(fb.note);
                if (fb.verdict == "미정" && !hasRatings && !hasNote) continue;

                var likes = new List<string>();
                var dislikes = new List<string>();
                if (fb.ratings != null)
                {
                    foreach (CandidateRating r in fb.ratings)
                    {
                        if (r.rating > 0) likes.Add(r.candidateName);
                        else if (r.rating < 0) dislikes.Add(r.candidateName);
                    }
                }

                string cleanNote = (fb.note ?? "").Replace("\r\n", " / ").Replace("\n", " / ").Replace("|", "/").Trim();
                sb.AppendLine($"| `{entry.Key}` | {entry.Label} | **{fb.verdict}** | {string.Join(", ", likes)} | {string.Join(", ", dislikes)} | {cleanNote} |");
            }
            return sb.ToString();
        }

        private void PlayEntryCurrentOrBase(Entry entry)
        {
            AudioClip clip = SoundLibrary.Load(entry.Path) ?? Resources.Load<AudioClip>(entry.Path);
            if (clip != null) PlayPreview(entry, clip);
        }

        private void PlayPreview(Entry entry, AudioClip clip)
        {
            if (entry.IsBgm) BgmPlayer.Preview(clip);
            else SfxPlayer.PlayClip(clip, previewPitch);
        }

        private void DrawBgmTransport()
        {
            GUILayout.Space(4f);
            AudioClip playing = BgmPlayer.PlayingClip;
            GUILayout.BeginHorizontal();
            if (playing == null)
            {
                GUILayout.Label("재생 중인 배경음 없음", mutedSmallStyle);
            }
            else
            {
                float time = BgmPlayer.PlayingTime;
                GUILayout.Label($"♪ {playing.name}   {FormatTime(time)} / {FormatTime(playing.length)}", smallStyle, GUILayout.Width(300f));
                float next = GUILayout.HorizontalSlider(time, 0f, playing.length, GUILayout.ExpandWidth(true));
                if (Mathf.Abs(next - time) > 0.25f) BgmPlayer.PlayingTime = next;
                if (GUILayout.Button("반복 이음새 듣기", buttonStyle, GUILayout.Width(118f), GUILayout.Height(24f)))
                    BgmPlayer.PlayingTime = playing.length - BgmLoopCheckSeconds;
            }
            GUILayout.EndHorizontal();
            if (BgmPlayer.Volume <= 0f)
                GUILayout.Label("배경음 음량이 0입니다. 설정에서 전체 음량·배경음 음량을 올리세요.", smallStyle);
        }

        private static string FormatTime(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";

        private void StartSequence(IEnumerator routine)
        {
            if (sequenceRoutine != null) StopCoroutine(sequenceRoutine);
            sequenceRoutine = StartCoroutine(routine);
        }

        private IEnumerator PlayDiceBundle()
        {
            string b = BattleSound.ResourceFolder;
            message = "묶음 재생: 굴림 → 투입×3 → 충전 완료";
            SfxPlayer.Play(b + "dice_roll");
            yield return new WaitForSecondsRealtime(0.65f);
            for (int i = 0; i < 3; i++)
            {
                SfxPlayer.Play(b + "dice_place");
                yield return new WaitForSecondsRealtime(0.24f);
            }
            yield return new WaitForSecondsRealtime(0.08f);
            SfxPlayer.Play(b + "complete");
            sequenceRoutine = null;
        }

        private IEnumerator PlayAttackBundle()
        {
            string b = BattleSound.ResourceFolder;
            message = "묶음 재생: 휘두름(중) → 피격";
            SfxPlayer.Play(b + "swing_medium");
            yield return new WaitForSecondsRealtime(0.22f);
            SfxPlayer.Play(b + "hit");
            sequenceRoutine = null;
        }

        private void PreviewOverride(Entry entry, AudioClip candidate)
        {
            SoundLibrary.SetOverride(entry.Path, candidate);
            SfxPlayer.PlayClip(candidate);
            message = $"{entry.Label}: '{candidate.name}' 임시 적용(파일 미변경).";
        }

        private void ApplyPermanent(Entry entry, AudioClip candidate)
        {
            if (!entry.IsBgm) SoundLibrary.SetOverride(entry.Path, candidate);
#if UNITY_EDITOR
            try
            {
                if (entry.IsBgm) ReplaceBgmAsset(entry, candidate);
                else ReplaceProjectFile(entry, candidate);
                SoundFeedbackItem fb = GetFeedback(entry.Key);
                fb.verdict = "합격";
                MarkFeedbackDirty();
                SaveFeedbackNow();
                message = $"{entry.Label}: '{candidate.name}' 파일 교체 확정 + 합격 기록 완료!";
            }
            catch (Exception e)
            {
                message = entry.IsBgm
                    ? $"{entry.Label}: 곡 교체 실패 ({e.Message})."
                    : $"{entry.Label}: 파일 교체 실패 ({e.Message}). 이번 실행에서만 임시 적용됐습니다.";
                Debug.LogException(e);
            }
#else
            message = entry.IsBgm
                ? $"{entry.Label}: 배경음 확정은 유니티 에디터에서만 됩니다."
                : $"{entry.Label}: '{candidate.name}' (빌드에서는 이번 실행에서만 적용)";
#endif
        }

#if UNITY_EDITOR
        // 배경음은 .meta(GUID 및 스트리밍 임포트 설정)를 유지하기 위해 같은 확장자면 파일 내용만 덮어씁니다.
        private static void ReplaceBgmAsset(Entry entry, AudioClip candidate)
        {
            string source = UnityEditor.AssetDatabase.GetAssetPath(candidate);
            string target = "Assets/Resources/" + entry.Path + Path.GetExtension(source);
            BgmPlayer.StopForReload();

            var current = Resources.Load<AudioClip>(entry.Path);
            string currentPath = current != null ? UnityEditor.AssetDatabase.GetAssetPath(current) : null;
            if (current != null && !string.IsNullOrEmpty(currentPath))
            {
                bool keptAsCandidate = false;
                foreach (AudioClip other in entry.Candidates)
                {
                    if (other == null) continue;
                    string otherPath = UnityEditor.AssetDatabase.GetAssetPath(other);
                    if (!string.IsNullOrEmpty(otherPath) && File.Exists(otherPath) && File.Exists(currentPath))
                        keptAsCandidate |= SameFile(currentPath, otherPath);
                }

                if (!keptAsCandidate)
                {
                    string backup = UnityEditor.AssetDatabase.GenerateUniqueAssetPath(
                        "Assets/Resources/" + CandidateFolder + entry.Key + "/" + OriginalPrefix + entry.Key + Path.GetExtension(currentPath));
                    if (!UnityEditor.AssetDatabase.CopyAsset(currentPath, backup))
                        throw new IOException("기존 곡 백업 실패: " + backup);
                }

                current.UnloadAudioData();
            }

            bool sameTarget = !string.IsNullOrEmpty(currentPath)
                && string.Equals(currentPath, target, StringComparison.OrdinalIgnoreCase);

            if (sameTarget)
            {
                File.Copy(source, target, true);
                UnityEditor.AssetDatabase.ImportAsset(
                    target,
                    UnityEditor.ImportAssetOptions.ForceUpdate | UnityEditor.ImportAssetOptions.ForceSynchronousImport);
            }
            else
            {
                if (!string.IsNullOrEmpty(currentPath) && !UnityEditor.AssetDatabase.DeleteAsset(currentPath))
                    throw new IOException("기존 곡을 지우지 못함: " + currentPath);

                string targetDir = Path.GetDirectoryName(target);
                if (!string.IsNullOrEmpty(targetDir)) Directory.CreateDirectory(targetDir);
                if (!UnityEditor.AssetDatabase.CopyAsset(source, target))
                    throw new IOException("곡 복사 실패: " + target);
            }

            ReloadEntryCandidates(entry);
            BgmPlayer.ReloadTracks(false);

            AudioClip updated = Resources.Load<AudioClip>(entry.Path);
            if (updated != null)
            {
                if (updated.loadState == AudioDataLoadState.Unloaded) updated.LoadAudioData();
                BgmPlayer.Preview(updated);
            }
        }

        private static bool SameFile(string a, string b)
        {
            if (new FileInfo(a).Length != new FileInfo(b).Length) return false;
            using (var md5 = System.Security.Cryptography.MD5.Create())
            using (FileStream first = File.OpenRead(a))
            using (FileStream second = File.OpenRead(b))
                return BitConverter.ToString(md5.ComputeHash(first)) == BitConverter.ToString(md5.ComputeHash(second));
        }

        private static void ReplaceProjectFile(Entry entry, AudioClip candidate)
        {
            string resources = Path.Combine(Application.dataPath, "Resources");
            string candidateDir = Path.Combine(resources, "SoundCandidates", entry.Key);
            string source = FindAudioFile(candidateDir, candidate.name);
            if (source == null) throw new FileNotFoundException("후보 파일 없음: " + candidate.name);

            string baseDir = Path.GetDirectoryName(Path.Combine(resources, entry.Path));
            Directory.CreateDirectory(baseDir);
            string current = FindAudioFile(baseDir, entry.Key);
            if (current != null)
            {
                string backup = Path.Combine(candidateDir, OriginalPrefix + entry.Key + Path.GetExtension(current));
                if (FindAudioFile(candidateDir, OriginalPrefix + entry.Key) == null)
                {
                    File.Move(current, backup);
                    if (File.Exists(current + ".meta")) File.Move(current + ".meta", backup + ".meta");
                }
                else
                {
                    File.Delete(current);
                    if (File.Exists(current + ".meta")) File.Delete(current + ".meta");
                }
            }
            File.Copy(source, Path.Combine(baseDir, entry.Key + Path.GetExtension(source)), true);
        }

        private static string FindAudioFile(string directory, string name)
        {
            foreach (string extension in AudioExtensions)
            {
                string path = Path.Combine(directory, name + extension);
                if (File.Exists(path)) return path;
            }
            return null;
        }
#endif

        private void RunSituation(Entry entry)
        {
            try
            {
                entry.Situation();
                message = $"{entry.Label}: {entry.SituationLabel}";
            }
            catch (Exception e)
            {
                message = $"{entry.Label}: 실행 실패 ({e.Message})";
                Debug.LogException(e);
            }
        }

        private static BattleCharacter FirstAlive(List<BattleCharacter> party)
        {
            if (party == null) return null;
            foreach (BattleCharacter character in party)
                if (character != null && character.status != null && character.status.currentHp > 0f && character.gameObject.activeInHierarchy)
                    return character;
            return null;
        }

        private static BattleCharacter FirstAlly() => FirstAlive(BattleManager.Active?.playerParty);
        private static BattleCharacter FirstEnemy() => FirstAlive(BattleManager.Active?.enemyParty);

        private static void HitEnemy(float amount)
        {
            BattleCharacter enemy = FirstEnemy();
            if (enemy == null) return;
            enemy.ReceiveDamageDetailed(amount, FirstAlly(), DamageType.True, false);
            if (enemy.status.currentHp <= 0f) BattleManager.Active.DebugCheckBattleEnd();
        }

        private static void Swing(string id)
        {
            BattleSound.Play(id);
            HitEnemy(TestAmount);
        }

        private static void Panic()
        {
            BattleCharacter ally = FirstAlly();
            if (ally != null) BattleManager.Active.DebugApplyPanic(ally, PanicType.Hallucination);
        }

        private static void KillAlly()
        {
            BattleCharacter ally = FirstAlly();
            if (ally == null) return;
            ally.ReceiveDamageDetailed(LethalAmount, FirstEnemy(), DamageType.True, false);
            BattleManager.Active.DebugCheckBattleEnd();
        }

        private void DrawDivider()
        {
            GUILayout.Space(5f);
            Rect r = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
            GUI.DrawTexture(r, dividerTex);
            GUILayout.Space(5f);
        }

        private static Texture2D MakeColorTex(Color c)
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.SetPixel(0, 0, c);
            tex.Apply();
            return tex;
        }

        private void EnsureStyles()
        {
            if (labelStyle != null) return;
            selectedBgTex = MakeColorTex(SelectedRowColor);
            subPanelBgTex = MakeColorTex(SubPanelColor);
            activeTagTex = MakeColorTex(ActiveTagColor);
            warnTagTex = MakeColorTex(WarnTagColor);
            dividerTex = MakeColorTex(DividerColor);

            Font font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 15);
            Color primaryText = new Color(0.94f, 0.96f, 0.98f, 1f);
            Color mutedText = new Color(0.72f, 0.77f, 0.82f, 1f);

            labelStyle = new GUIStyle(GUI.skin.label) { font = font, fontSize = 15, fontStyle = FontStyle.Bold };
            labelStyle.normal.textColor = primaryText;

            smallStyle = new GUIStyle(GUI.skin.label) { font = font, fontSize = 13, wordWrap = true, alignment = TextAnchor.MiddleLeft };
            smallStyle.normal.textColor = primaryText;

            mutedSmallStyle = new GUIStyle(smallStyle);
            mutedSmallStyle.normal.textColor = mutedText;

            buttonStyle = new GUIStyle(GUI.skin.button) { font = font, fontSize = 13 };
            headerStyle = new GUIStyle(labelStyle) { fontSize = 18 };
            subHeaderStyle = new GUIStyle(labelStyle) { fontSize = 16 };
            searchStyle = new GUIStyle(GUI.skin.textField) { font = font, fontSize = 13 };
            noteStyle = new GUIStyle(GUI.skin.textArea) { font = font, fontSize = 13, wordWrap = true };

            rowButtonStyle = new GUIStyle(GUI.skin.button)
            {
                font = font,
                fontSize = 13,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(8, 8, 2, 2)
            };
            rowButtonStyle.normal.background = subPanelBgTex;
            rowButtonStyle.normal.textColor = primaryText;
            rowButtonStyle.hover.background = selectedBgTex;
            rowButtonStyle.hover.textColor = Color.white;
            rowButtonStyle.active.background = selectedBgTex;
            rowButtonStyle.active.textColor = Color.white;

            selectedRowButtonStyle = new GUIStyle(rowButtonStyle);
            selectedRowButtonStyle.normal.background = selectedBgTex;
            selectedRowButtonStyle.normal.textColor = Color.white;
            selectedRowButtonStyle.fontStyle = FontStyle.Bold;

            goodButtonStyle = new GUIStyle(buttonStyle);
            goodButtonStyle.normal.background = activeTagTex;
            goodButtonStyle.normal.textColor = Color.white;
            goodButtonStyle.hover.background = activeTagTex;
            goodButtonStyle.hover.textColor = Color.white;

            warnButtonStyle = new GUIStyle(buttonStyle);
            warnButtonStyle.normal.background = warnTagTex;
            warnButtonStyle.normal.textColor = Color.white;
            warnButtonStyle.hover.background = warnTagTex;
            warnButtonStyle.hover.textColor = Color.white;
        }

        private void OnDisable() => SaveFeedbackIfDirty();
        private void OnApplicationQuit() => SaveFeedbackIfDirty();

        private void OnDestroy()
        {
            SaveFeedbackIfDirty();
            if (selectedBgTex != null) Destroy(selectedBgTex);
            if (subPanelBgTex != null) Destroy(subPanelBgTex);
            if (activeTagTex != null) Destroy(activeTagTex);
            if (warnTagTex != null) Destroy(warnTagTex);
            if (dividerTex != null) Destroy(dividerTex);
            if (instance == this) instance = null;
        }
    }
}
#endif
