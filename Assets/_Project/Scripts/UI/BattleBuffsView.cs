using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

namespace DemonCastle
{
    // 전투 화면 위쪽 막대 아래: 켜진 덱 시너지 (기획서 v2.3 9장)와 데려온 마왕 간부 (8장).
    //   시너지: 덱으로 켤 수 있는 것만 보이고, 두 타워가 다 지어지면 밝게 (켜짐)
    //   간부  : 아직 안 세웠으면 "빈 자리를 눌러 세우기" 안내
    public class BattleBuffsView : MonoBehaviour
    {
        public TMP_Text text;
        public GameObject box;   // 글 뒤 어두운 판 (보일 것이 없으면 통째로 숨긴다)

        StageManager stage;
        float timer;

        void Start()
        {
            stage = StageManager.Instance;
            if (stage != null) stage.Changed += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (stage != null) stage.Changed -= Refresh;
        }

        // 타워를 짓고 파는 일은 Changed로 오지만, 간부 상태 등은 가끔 다시 본다
        void Update()
        {
            timer -= Time.unscaledDeltaTime;
            if (timer > 0f) return;
            timer = 0.5f;
            Refresh();
        }

        void Refresh()
        {
            if (text == null || stage == null || stage.Towers == null) return;
            var sb = new StringBuilder();
            List<Buffs.SynergyInfo> possible = Buffs.PossibleWith(stage.Towers);
            if (possible.Count > 0)
            {
                sb.Append("시너지 ");
                for (int i = 0; i < possible.Count; i++)
                {
                    bool on = Buffs.IsOn(possible[i].id);
                    if (i > 0) sb.Append("  ");
                    sb.Append(on ? "<color=#FFD166>" : "<color=#8F86A0>").Append(possible[i].name).Append(on ? " 켜짐" : "").Append("</color>");
                }
            }
            if (stage.General != null)
            {
                if (sb.Length > 0) sb.Append("\n");
                sb.Append("간부 ").Append(stage.General.displayName);
                if (stage.PlacedGeneral == null)
                    sb.Append(stage.CanPlaceGeneral ? " <color=#C9B8E8>(빈 자리를 눌러 세우기)</color>" : " <color=#8F86A0>(준비 시간에 세운다)</color>");
            }
            text.text = sb.ToString();
            (box != null ? box : text.gameObject).SetActive(sb.Length > 0);
        }
    }
}
