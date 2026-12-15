using UnityEngine;
using UnityEngine.InputSystem;

namespace DemonCastle
{
    // 빈 슬롯의 건설 메뉴, 타워 설명, 설치된 타워의 강화 분기를 연결한다.
    public class BuildController : MonoBehaviour
    {
        public WorldClickInput input;
        public BuildMenuView menu;
        public TowerActionsView towerActions;
        public Sprite rangeFillSprite;
        public Sprite rangeRingSprite;
        public Color rangeFillColor = new Color(1f, 0.95f, 0.6f, 0.12f);
        public Color rangeRingColor = new Color(1f, 0.95f, 0.6f, 0.75f);

        StageManager stage;
        BuildSlot current;
        Transform rangeIndicator;

        void Start()
        {
            stage = StageManager.Instance;
            input.SelectionChanged += OnSelectionChanged;
            menu.OptionChosen += OnOptionChosen;
            menu.OptionHovered += OnOptionHovered;
            stage.Changed += OnStageChanged;
            if (towerActions)
            {
                towerActions.UpgradeChosen += OnUpgradeChosen;
                towerActions.ModChosen += OnModChosen;
                towerActions.SellChosen += OnSellChosen;
                towerActions.SacrificeChosen += OnSacrificeChosen;
                towerActions.Hide();
            }
            CreateRangeIndicator();
            menu.Hide();
        }

        void OnDestroy()
        {
            if (input) input.SelectionChanged -= OnSelectionChanged;
            if (menu) { menu.OptionChosen -= OnOptionChosen; menu.OptionHovered -= OnOptionHovered; }
            if (stage) stage.Changed -= OnStageChanged;
            if (towerActions) { towerActions.UpgradeChosen -= OnUpgradeChosen; towerActions.ModChosen -= OnModChosen; towerActions.SellChosen -= OnSellChosen; towerActions.SacrificeChosen -= OnSacrificeChosen; }
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) CloseSelection();
        }

        void CloseSelection() => input.Select(null);

        void OnSelectionChanged(BuildSlot slot)
        {
            current = slot;
            HideRange();
            if (towerActions) towerActions.Hide();
            if (slot == null || stage.IsOver || stage.State == StageState.ReviveOffer) { menu.Hide(); return; }

            if (slot.IsEmpty)
            {
                menu.Show(slot.transform.position, stage.BuildOptions, stage.Gold);
            }
            else
            {
                menu.Hide();
                ShowSelectedTower();
            }
        }

        void OnOptionHovered(TowerData data)
        {
            if (current == null || !current.IsEmpty) return;
            if (data == null)
            {
                if (towerActions) towerActions.HideTooltip();
                HideRange();
                return;
            }
            if (towerActions) towerActions.ShowBuildTooltip(data, menu.ring);
            ShowRange(current.transform.position, data.range);
        }

        void OnOptionChosen(TowerData data)
        {
            if (current == null || !current.IsEmpty || data.prefab == null) return;
            if (!stage.TryBuild(current, data))
            {
                menu.ShakeOption(data);   // 골드 부족
                return;
            }
            CloseSelection();
        }

        void OnUpgradeChosen(TowerUpgradePath path)
        {
            if (current == null || current.Tower == null) return;
            // Lv3에서는 같은 두 버튼이 진화 A(왼쪽)·B(오른쪽)
            if (current.Tower.CanEvolveNow) stage.TryEvolve(current.Tower, path == TowerUpgradePath.Gold ? 0 : 1);
            else stage.TryUpgrade(current.Tower, path);
        }

        void OnSacrificeChosen()
        {
            if (current == null || current.Tower == null) return;
            if (stage.TrySacrifice(current.Tower)) CloseSelection();
        }

        void OnSellChosen()
        {
            if (current == null || current.Tower == null) return;
            if (stage.TrySell(current.Tower)) CloseSelection();
        }

        // Lv3 세 번째 갈래 C: 봉인돼 있으면 먼저 봉인 해제(장비 10), 풀려 있으면 장비 개조(장비 3)
        void OnModChosen()
        {
            if (current == null || current.Tower == null) return;
            TowerData data = current.Tower.Data;
            if (!stage.IsModUnlocked(data)) stage.TryUnlockMod(data);
            else stage.TryEquipMod(current.Tower);
        }

        void OnStageChanged()
        {
            if (stage.IsOver || stage.State == StageState.ReviveOffer) { CloseSelection(); return; }
            if (menu.IsOpen) menu.Refresh(stage.Gold);
            if (current != null && !current.IsEmpty) ShowSelectedTower();
        }

        void ShowSelectedTower()
        {
            ShowRange(current.transform.position, current.Tower.Range);
            if (towerActions) towerActions.ShowUpgrades(current.Tower, stage, input.cam);
        }

        void CreateRangeIndicator()
        {
            rangeIndicator = new GameObject("RangeIndicator").transform;
            // 12/16 점검: 256px 점선 그림을 사거리만큼(지름 수백 px) 늘려서 가장자리가 계단처럼 깨졌다
            //   → 실행 중에 512px 부드러운 원을 만든다 (곧은 선 + 바깥 어두운 테두리, 안쪽은 가장자리로 갈수록 조금 진하게)
            AddRenderer("Fill", RangeSprite(false), rangeFillColor, -5);
            AddRenderer("Ring", RangeSprite(true), rangeRingColor, -4);
            rangeIndicator.gameObject.SetActive(false);
        }

        static Sprite rangeRingRuntime, rangeFillRuntime;

        // 지름 1칸 스프라이트 (ShowRange가 사거리 x2로 키운다). ring = 테두리, 아니면 안쪽 채움
        static Sprite RangeSprite(bool ring)
        {
            if (ring && rangeRingRuntime != null) return rangeRingRuntime;
            if (!ring && rangeFillRuntime != null) return rangeFillRuntime;
            const int N = 512;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = ring ? "RangeRing512" : "RangeFill512" };
            var px = new Color32[N * N];
            float c = (N - 1) * 0.5f, R = N * 0.5f - 4f;   // 선 가운데 반지름 (바깥 어두운 테두리가 들어갈 자리를 남김)
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    if (ring)
                    {
                        float d = Mathf.Abs(r - R);
                        float core = Mathf.Clamp01(1.9f - d);            // 밝은 선 약 3px
                        float edge = Mathf.Clamp01(3.2f - d) * 0.5f;     // 양옆 어두운 테두리 (풀밭·흙길 어디서나 보이게)
                        float a = Mathf.Max(core, edge);
                        byte v = (byte)Mathf.RoundToInt(Mathf.Lerp(70f, 255f, a > 0f ? core / a : 0f));
                        px[y * N + x] = new Color32(v, v, v, (byte)Mathf.RoundToInt(a * 255f));
                    }
                    else
                    {
                        float inside = Mathf.Clamp01(R - r + 0.5f);
                        float k = r / R;
                        float a = inside * (0.45f + 0.55f * k * k);   // 가운데 옅고 가장자리 쪽 진하게
                        px[y * N + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                    }
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            Sprite s = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
            if (ring) rangeRingRuntime = s; else rangeFillRuntime = s;
            return s;
        }

        void AddRenderer(string name, Sprite sprite, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(rangeIndicator, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
        }

        void ShowRange(Vector3 position, float range)
        {
            rangeIndicator.position = position;
            rangeIndicator.localScale = Vector3.one * range * 2f;   // 스프라이트 지름 1칸 기준
            rangeIndicator.gameObject.SetActive(true);
        }

        void HideRange() => rangeIndicator.gameObject.SetActive(false);
    }
}
