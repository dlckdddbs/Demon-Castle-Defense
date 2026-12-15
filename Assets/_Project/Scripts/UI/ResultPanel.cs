using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DemonCastle
{
    // 결과 화면 (기획서 11.1).
    // 12/15: 스테이지 이름, 다음 스테이지 안내(승리) / 다시 도전 요령(패배)을 넣고, 상자를 거의 불투명하게 (뒤 맵이 비쳐서 글이 안 읽혔다)
    public class ResultPanel : MonoBehaviour
    {
        public TMP_Text titleText;
        public TMP_Text detailText;
        public Button lobbyButton;
        public Button retryButton;

        const int LastStage = 5;   // 스테이지 5개 (StageCatalogBuilder)
        bool shown;

        public void Show(bool cleared, StageManager stage)
        {
            if (shown) return;
            shown = true;
            gameObject.SetActive(true);
            Style();

            StageData data = stage.Stage;
            titleText.text = cleared ? "방어 성공!" : "마왕성 함락...";
            titleText.color = cleared ? new Color(1f, 0.82f, 0.4f) : new Color(1f, 0.52f, 0.45f);
            string name = string.IsNullOrEmpty(data.displayName) ? "" : " : " + data.displayName;
            string next = cleared
                ? (data.stageNumber < LastStage ? "<color=#9BE7A0>스테이지 " + (data.stageNumber + 1) + "에 도전할 수 있다</color>"
                                                : "<color=#FFD166>모든 스테이지를 지켜 냈다!</color>")
                : "<color=#B8AFC4>덱을 바꾸거나 타워를 강화해서 다시 도전하자</color>";
            detailText.text = "<color=#C9B8E8>스테이지 " + data.stageNumber + name + "</color>\n"
                            + "웨이브 " + stage.WaveIndex + "/" + stage.WaveCount + "   |   남은 성 체력 " + stage.CastleHp + "/" + data.castleHp + "\n"
                            + "처치 " + stage.Kills + "   |   성 도착 " + stage.Leaks + "\n"   // Jua 글꼴에 "·"가 없어 "|"로
                            + LootSummary(cleared, stage) + "\n"
                            + "<size=85%>" + next + "</size>";

            lobbyButton.onClick.AddListener(stage.GoToLobby);
            retryButton.onClick.AddListener(stage.Retry);
        }

        // 12/16 점검 "결과 창에 보상 요약이 없다": 창고에 남는 장비 (이기면 남은 것 전부, 지면 가지고 들어온 것만)
        static string LootSummary(bool cleared, StageManager stage)
        {
            var gained = new List<string>();
            int lost = 0;
            foreach (EquipmentData e in stage.Stage.loot)
            {
                if (e == null) continue;
                int carried = stage.GetCarriedIn(e), now = stage.GetEquipmentCount(e);
                int kept = EquipmentRules.KeepAfterRun(carried, now, cleared);
                if (kept > carried) gained.Add(e.displayName + " +" + (kept - carried));
                if (!cleared && now > carried) lost += now - carried;
            }
            if (gained.Count > 0) return "<color=#FFD166>얻은 장비</color>  " + string.Join("  ", gained);
            if (lost > 0) return "<color=#FF9E8C>이번 판에 주운 장비 " + lost + "개는 잃었다</color>";
            return "<color=#B8AFC4>얻은 장비 없음</color>";
        }

        // 씬을 다시 짓지 않고 여기서 모양을 맞춘다 (Game 씬은 SkeletonBuilder가 지은 것)
        void Style()
        {
            Image dim = GetComponent<Image>();
            if (dim) dim.color = new Color(0f, 0f, 0f, 0.8f);   // Linear 색 공간: 0.8이 눈으로는 절반쯤 어둡게
            UIKit.MakeOpaque(transform);
            // 12/15 밤: 로비로 돌아가면 타이틀이 아니라 스테이지 지도가 열린다
            var lobbyLabel = lobbyButton != null ? lobbyButton.GetComponentInChildren<TMP_Text>() : null;
            if (lobbyLabel) lobbyLabel.text = "지도로";
            Transform box = transform.Find("Box");
            if (box) ((RectTransform)box).sizeDelta = new Vector2(620f, 420f);   // 12/16 보상 줄 한 줄 더
            var rt = detailText.rectTransform;
            rt.sizeDelta = new Vector2(560f, 220f);
            rt.anchoredPosition = new Vector2(0f, 6f);
            detailText.enableAutoSizing = true;
            detailText.fontSizeMin = 16f;
            detailText.fontSizeMax = 25f;
            detailText.lineSpacing = 6f;
        }
    }
}